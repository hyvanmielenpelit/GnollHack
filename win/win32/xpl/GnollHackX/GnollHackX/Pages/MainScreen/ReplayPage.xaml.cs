using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using GnollHackX.Controls;
using GnollHackX.Pages.Game;
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class ReplayPage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage, IMessagePopupPage, IGHGamepadPopupPage
    {
        MainPage _mainPage = null;
        string _subDirectoryLocal = null;
        string _subDirectoryDownload = null;
        string _subDirectoryServer = null;

        /* The page's event handlers can each trigger a refresh, so serialize them */
        private readonly SemaphoreSlim _refreshSemaphore = new SemaphoreSlim(1, 1);

        public bool IsMultiSelect { get { return ReplayCollectionView.SelectionMode == SelectionMode.Multiple; } }
        public bool IsLocal { get { return FolderPicker.SelectedIndex == 0; } }
        public bool IsCloud { get { return FolderPicker.SelectedIndex == 1; } }
        public bool IsDownload { get { return FolderPicker.SelectedIndex == 2; } }

        public ReplayPage(MainPage mainPage)
		{
			InitializeComponent();
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);
            if (GHApp.DarkMode)
            {
                HeaderLabel.TextColor = GHColors.White;
                RecordingsLabel.TextColor = GHColors.White;
                EmptyLabel.TextColor = GHColors.White;
                FolderPicker.TextColor = GHColors.White;
                FolderPicker.TitleColor = GHColors.White;
                FolderPicker.BackgroundColor = GHColors.PickerDarkModeBkgColor;
                PopupFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
                UploadDownloadFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
            }

            _mainPage = mainPage;
            MoreButton.IsEnabled = false;
            SelectButton.IsEnabled = false;
            FolderPicker.SelectedIndex = 0;

            Appearing += ReplayPage_Appearing;
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(ReplayCollectionView, GHScaledParts.Margin);
                scaler.Keep(HeaderLabel, GHScaledParts.Margin);
                scaler.Keep(BottomLayout, GHScaledParts.Margin);
                /* Set by SetSelectButtonFontSize */
                scaler.Keep(SelectButton, GHScaledParts.Font);
                /* The rows' font sizes come from GHRecordedGameFile.FontScale */
                scaler.Follow(ReplayCollectionView, GHScaledParts.All & ~GHScaledParts.Font);
                scaler.RequireFitWidth(ButtonPairWidth);
            });
            GHRecordedGameFile.FontScale = AppliedScreenScale;
            SetSelectButtonFontSize(15.0);
        }

        /* Two 120 DIP buttons 6 apart in ReplayPage.xaml */
        private const double ButtonPairWidth = 246.0;

        private double _selectButtonFontSize = 15.0;

        /* Sets the Select button's font size at 100%, scaled by the applied Screen Scale */
        private void SetSelectButtonFontSize(double size)
        {
            _selectButtonFontSize = size;
            SelectButton.FontSize = size * AppliedScreenScale;
        }

        protected override void OnScreenScaleApplied(double scale)
        {
            base.OnScreenScaleApplied(scale);
            GHRecordedGameFile.FontScale = scale;
            IEnumerable items = ReplayCollectionView.ItemsSource;
            if (items != null)
            {
                foreach (object item in items)
                {
                    GHRecordedGameFile rgf = item as GHRecordedGameFile;
                    if (rgf != null)
                        rgf.NotifyFontScaleChanged();
                }
            }
            SetSelectButtonFontSize(_selectButtonFontSize);
        }

        private async void ReplayPage_Appearing(object sender, EventArgs e)
        {
            try
            {
                await UpdateRecordings();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task UpdateRecordings()
        {
            await UpdateLocalOrServerRecordings(IsCloud);
        }

        private async Task UpdateLocalOrServerRecordings(bool isServer)
        {
            if (isServer)
            {
                await UpdateServerRecordings();
            }
            else
            {
                await UpdateLocalRecordings();
            }
            UpdateGamepadFocusAfterLoad();
        }

        private async Task UpdateLocalRecordings()
        {
            await _refreshSemaphore.WaitAsync();
            try
            {
                ReplayCollectionView.SelectedItem = null;
                ReplayCollectionView.SelectedItems.Clear();
                ReplayCollectionView.ItemsSource = null;
                MoreButton.IsEnabled = false;
                SelectButton.IsEnabled = false;
                MoreButton.TextColor = GHColors.Gray;
                SelectButton.TextColor = GHColors.Gray;

                string dirPath = Path.Combine(GHApp.GHPath, IsDownload ? GHConstants.ReplayDownloadFromCloudDirectory : GHConstants.ReplayDirectory);
                if(IsDownload && !string.IsNullOrWhiteSpace(_subDirectoryDownload))
                {
                    dirPath = Path.Combine(dirPath, _subDirectoryDownload);
                }
                else if (IsLocal && !string.IsNullOrWhiteSpace(_subDirectoryLocal))
                {
                    dirPath = Path.Combine(dirPath, _subDirectoryLocal);
                }
            
                ObservableCollection<GHRecordedGameFile> gHRecordedGameFiles = new ObservableCollection<GHRecordedGameFile>();

                try
                {
                    await Task.Run(() =>
                    {
                        int i = 0;
                        long totalBytes = 0L;
                    if (Directory.Exists(dirPath))
                    {
                        if (!string.IsNullOrWhiteSpace(IsDownload ? _subDirectoryDownload : _subDirectoryLocal))
                        {
                            gHRecordedGameFiles.Add(new GHRecordedGameFile(0, null, "(Back)", "", true, 0, 1, DateTime.Now, DateTime.Now));
                        }

                        string[] directories = Directory.GetDirectories(dirPath);
                        if(directories != null && directories.Length > 0)
                        {
                            Array.Sort(directories);
                            foreach(string dir in directories)
                            {
                                DirectoryInfo di = new DirectoryInfo(dir);
                                gHRecordedGameFiles.Add(new GHRecordedGameFile(i, dir, di.Name, di.Extension, true, 0, 1, di.CreationTime, di.LastWriteTime));
                            }
                        }

                        string[] files = Directory.GetFiles(dirPath);
                        if (files != null && files.Length > 0)
                        {
                            Array.Sort(files, new FileDateComparer());
                            foreach (string file in files)
                            {
                                if (file != null && File.Exists(file))
                                {
                                    FileInfo fi = new FileInfo(file);
                                    if (fi != null && !string.IsNullOrWhiteSpace(fi.Name))
                                    {
                                        bool isGZip = fi.Name.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fi.Name.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                                        bool isNormalZip = fi.Name.Length > GHConstants.ReplayZipFileNameSuffix.Length && fi.Name.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                                        bool isZip = isGZip || isNormalZip;
                                        if (fi.Name.StartsWith(GHConstants.ReplayFileNamePrefix))
                                        {
                                            long contLen = 0L;
                                            int noOfContFiles = 0;
                                            if (!isZip)
                                            {
                                                string zipFile = file + (GHApp.UseGZipForReplays ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix);
                                                if (File.Exists(zipFile)) /* Ensure that a corresponding zip exists before deletion; then we know the unzipped file is a result of a crash during replay */
                                                {
                                                    try
                                                    {
                                                        GHApp.DeleteReplay(file);
                                                    }
                                                    catch (Exception ex)
                                                    {
                                                        Debug.WriteLine(ex);
                                                    }
                                                }
                                                else
                                                {
                                                    try
                                                    {
                                                        /* Zip it */
                                                        if (GHApp.UseGZipForReplays)
                                                        {
                                                            using (FileStream originalFileStream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                                                            {
                                                                using (FileStream compressedFileStream = File.Create(zipFile))
                                                                {
                                                                    using (var compressor = new GZipStream(compressedFileStream, CompressionMode.Compress))
                                                                    {
                                                                        originalFileStream.CopyTo(compressor);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                        else
                                                        {
                                                            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
                                                            {
                                                                archive.CreateEntryFromFile(file, Path.GetFileName(file));
                                                            }
                                                        }

                                                        if (File.Exists(file) && File.Exists(zipFile))
                                                            File.Delete(file);

                                                        if(File.Exists(zipFile))
                                                        {
                                                            i++;
                                                            FileInfo zipFI = new FileInfo(zipFile);
                                                            gHRecordedGameFiles.Add(new GHRecordedGameFile(i, Path.Combine(dirPath, zipFile), zipFI.Name, zipFI.Extension, false, zipFI.Length + 0, 1, zipFI.CreationTime, zipFI.LastWriteTime));
                                                            totalBytes += zipFI.Length + 0;
                                                        }
                                                    }
                                                    catch (Exception ex)
                                                    {
                                                        Debug.WriteLine(ex);
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                i++;
                                                string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                                                int middleLen = fi.Name.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                                if (middleLen > 0)
                                                {
                                                    string middleStr = fi.Name.Substring(GHConstants.ReplayFileNamePrefix.Length, middleLen);
                                                    foreach (string contFile in files)
                                                    {
                                                        if (contFile != null && File.Exists(contFile))
                                                        {
                                                            FileInfo contFI = new FileInfo(contFile);
                                                            if (!string.IsNullOrWhiteSpace(contFI.Name) && contFI.Name.StartsWith(GHConstants.ReplayContinuationFileNamePrefix + middleStr))
                                                            {
                                                                if (contFile.EndsWith(usedZipSuffix))
                                                                {
                                                                    noOfContFiles++;
                                                                    contLen += contFI.Length;
                                                                }
                                                                else
                                                                {
                                                                    if (File.Exists(contFile + usedZipSuffix)) /* Ensure that a corresponding zip exists before deletion; then we know the unzipped file is a result of a crash during replay */
                                                                    {
                                                                        try
                                                                        {
                                                                            File.Delete(contFile);
                                                                        }
                                                                        catch (Exception ex)
                                                                        {
                                                                            Debug.WriteLine(ex);
                                                                        }
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                                gHRecordedGameFiles.Add(new GHRecordedGameFile(i, Path.Combine(dirPath, file), fi.Name, fi.Extension, false, fi.Length + contLen, 1 + noOfContFiles, fi.CreationTime, fi.LastWriteTime));
                                                totalBytes += fi.Length + contLen;
                                            }
                                        }
                                        else if (fi.Name.StartsWith(GHConstants.ReplayContinuationFileNamePrefix))
                                        {
                                            if(!isZip)
                                            {
                                                /* Check that is not dangling unzipped file from crash during game being recorded */
                                                int extraRemoved = 0;
                                                for(int j = fi.Name.Length - GHConstants.ReplayFileNameSuffix.Length - 1; j >= 0; j--)
                                                {
                                                    char c = fi.Name[j];
                                                    if (c >= '0' && c <= '9')
                                                    {
                                                        if(j == 0)
                                                        {
                                                            extraRemoved = 0; /* Error */
                                                            break;
                                                        }
                                                        else
                                                            extraRemoved++;
                                                    }
                                                    else if (c == GHConstants.ReplayFileContinuationNumberDivisor[0])
                                                    {
                                                        extraRemoved++;
                                                        break;
                                                    }
                                                    else
                                                    {
                                                        extraRemoved = 0; /* Error */
                                                        break;
                                                    }
                                                }
                                                int noOfDigits = 0;
                                                for (int j = fi.Name.Length - extraRemoved - GHConstants.ReplayFileNameSuffix.Length - 1; j >= 0; j--)
                                                {
                                                    char c = fi.Name[j];
                                                    if (c >= '0' && c <= '9')
                                                    {
                                                        if (j == 0)
                                                        {
                                                            noOfDigits = 0; /* Error */
                                                            break;
                                                        }
                                                        else
                                                            noOfDigits++;
                                                    }
                                                    else if (c == GHConstants.ReplayFileNameMiddleDivisor[0])
                                                    {
                                                        /* Done successfully */
                                                        break;
                                                    }
                                                    else
                                                    {
                                                        noOfDigits = 0; /* Error */
                                                        break;
                                                    }
                                                }
                                                bool mainFileFound = false;
                                                string mainFileName = null;
                                                string mainZipSuffix = null;
                                                int middleStart = fi.Name.Length - noOfDigits - extraRemoved - GHConstants.ReplayFileNameSuffix.Length;
                                                int middleLen = noOfDigits;
                                                if (middleStart > 0 && middleLen > 0)
                                                {
                                                    string middleStr = fi.Name.Substring(middleStart, middleLen);
                                                    string searchBase = GHConstants.ReplayFileNameMiddleDivisor + middleStr + GHConstants.ReplayFileNameSuffix;
                                                    string[] searchSuffixes = GHApp.UseGZipForReplays
                                                        ? new string[] { GHConstants.ReplayGZipFileNameSuffix, GHConstants.ReplayZipFileNameSuffix }
                                                        : new string[] { GHConstants.ReplayZipFileNameSuffix, GHConstants.ReplayGZipFileNameSuffix };
                                                    foreach (string searchSuffix in searchSuffixes)
                                                    {
                                                        string searchString = searchBase + searchSuffix;
                                                        foreach (string mainFile in files)
                                                        {
                                                            if (mainFile != null && File.Exists(mainFile) && mainFile.EndsWith(searchString))
                                                            {
                                                                FileInfo mainFI = new FileInfo(mainFile);
                                                                if (mainFI != null && mainFI.Name != null && mainFI.Name.StartsWith(GHConstants.ReplayFileNamePrefix))
                                                                {
                                                                    mainFileFound = true;
                                                                    mainFileName = mainFile;
                                                                    mainZipSuffix = searchSuffix;
                                                                    break;
                                                                }
                                                            }
                                                        }
                                                        if (mainFileFound)
                                                            break;
                                                    }
                                                }
                                                if (mainFileFound && mainFileName != null && mainZipSuffix != null)
                                                {
                                                    FileInfo mainFI = new FileInfo(mainFileName);
                                                    int mainMiddleLen = mainFI.Name.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - mainZipSuffix.Length;
                                                    int numberStart = fi.Name.Length - extraRemoved - GHConstants.ReplayFileNameSuffix.Length;
                                                    if (mainMiddleLen > 0 && numberStart > 0)
                                                    {
                                                        try
                                                        {
                                                            string mainMiddleStr = mainFI.Name.Substring(GHConstants.ReplayFileNamePrefix.Length, mainMiddleLen);
                                                            string numberStr = fi.Name.Substring(numberStart, extraRemoved + GHConstants.ReplayFileNameSuffix.Length);
                                                            string newFileName = GHConstants.ReplayContinuationFileNamePrefix + mainMiddleStr + numberStr;
                                                            string newFile = Path.Combine(dirPath, newFileName);
                                                            string zipFile = newFile + mainZipSuffix;

                                                            if(newFile != file)
                                                            {
                                                                if (File.Exists(newFile))
                                                                    File.Delete(newFile);

                                                                File.Move(file, newFile);
                                                            }

                                                            /* Zip it */
                                                            if (mainZipSuffix == GHConstants.ReplayGZipFileNameSuffix)
                                                            {
                                                                using (FileStream originalFileStream = File.Open(newFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                                                                {
                                                                    using (FileStream compressedFileStream = File.Create(zipFile))
                                                                    {
                                                                        using (var compressor = new GZipStream(compressedFileStream, CompressionMode.Compress))
                                                                        {
                                                                            originalFileStream.CopyTo(compressor);
                                                                        }
                                                                    }
                                                                }
                                                            }
                                                            else
                                                            {
                                                                using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
                                                                {
                                                                    archive.CreateEntryFromFile(newFile, Path.GetFileName(newFile));
                                                                }
                                                            }

                                                            if (File.Exists(newFile) && File.Exists(zipFile))
                                                                File.Delete(newFile);
                                                        }
                                                        catch (Exception ex)
                                                        {
                                                            Debug.WriteLine(ex);
                                                        }
                                                    }
                                                }
                                                else
                                                {
                                                    /* Delete it */
                                                    try
                                                    {
                                                        File.Delete(file);
                                                    }
                                                    catch (Exception ex)
                                                    {
                                                        Debug.WriteLine(ex);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        }
                    });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }

                ReplayCollectionView.ItemsSource = gHRecordedGameFiles;
                UpdateRecordingsLabel();
            }
            finally
            {
                _refreshSemaphore.Release();
            }
        }

        private void UpdateRecordingsLabel()
        {
            if(IsMultiSelect)
            {
                int i = 0;
                long totalBytes = 0;
                bool showEmptyLabel = true;
                if (ReplayCollectionView.ItemsSource != null)
                {
                    if (ReplayCollectionView.ItemsSource is ObservableCollection<GHRecordedGameFile>)
                    {
                        ObservableCollection<GHRecordedGameFile> fileCollection = (ObservableCollection<GHRecordedGameFile>)ReplayCollectionView.ItemsSource;
                        showEmptyLabel = fileCollection.Count == 0;
                    }
                }
                if (ReplayCollectionView.SelectedItems != null)
                {
                    foreach (object Obj in ReplayCollectionView.SelectedItems)
                    {
                        if(Obj is GHRecordedGameFile)
                        {
                            GHRecordedGameFile file = (GHRecordedGameFile)Obj;
                            if(!file.IsFolder)
                            {
                                i++;
                                totalBytes += file.FileSize;
                            }
                        }
                    }
                }
                RecordingsLabel.Text = i.ToString() + " replay" + (i == 1 ? "" : "s") + " selected, " + (totalBytes < 1024 * 1024 ? string.Format("{0} kB", totalBytes / 1024) : string.Format("{0:0.0} MB", (double)totalBytes / (1024 * 1024)));
                EmptyLabel.IsVisible = showEmptyLabel;
            }
            else
            {
                int i = 0;
                long totalBytes = 0;
                bool showEmptyLabel = true;
                if(ReplayCollectionView.ItemsSource != null)
                {
                    if(ReplayCollectionView.ItemsSource is ObservableCollection<GHRecordedGameFile>)
                    {
                        ObservableCollection<GHRecordedGameFile> fileCollection = (ObservableCollection<GHRecordedGameFile>)ReplayCollectionView.ItemsSource;
                        showEmptyLabel = fileCollection.Count == 0;
                        foreach(GHRecordedGameFile file in fileCollection)
                        {
                            if(!file.IsFolder)
                            {
                                i++;
                                totalBytes += file.FileSize;
                            }
                        }
                    }
                }
                RecordingsLabel.Text = i.ToString() + " replay" + (i == 1 ? "" : "s") + ", " + (totalBytes < 1024 * 1024 ? string.Format("{0} kB", totalBytes / 1024) : string.Format("{0:0.0} MB", (double)totalBytes / (1024 * 1024)));
                EmptyLabel.IsVisible = showEmptyLabel && i == 0;
            }
        }

        private async void ShareButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ShareButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                CloudLoadingGrid.IsVisible = false;
                PopupCancelButton.IsEnabled = true;
                ShareButton.IsEnabled = true;
            }
        }

        private async Task ShareButton_ClickedAsync(object sender, EventArgs e)
        {
            ShareButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if(IsMultiSelect && ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count != 1)
            {
                int noEntries = ReplayCollectionView.SelectedItems.Count;
                int noFolders = 0;
                int noFiles = 0;
                List<GHRecordedGameFile> selectedFiles = new List<GHRecordedGameFile>();
                foreach (object item in ReplayCollectionView.SelectedItems)
                {
                    GHRecordedGameFile gHRecordedGameFile = item as GHRecordedGameFile;
                    if (gHRecordedGameFile != null)
                    {
                        selectedFiles.Add(gHRecordedGameFile);
                        if (gHRecordedGameFile.IsFolder)
                            noFolders++;
                        else
                            noFiles++;
                    }
                }

                if (noEntries > 0)
                {
                    try
                    {
                        /* Create zip of all relevant files */
                        string targetpath = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                        if (!Directory.Exists(targetpath))
                            AppUtils.CheckCreateDirectory(targetpath);

                        string zipFile = Path.Combine(targetpath, GHConstants.ReplaySharedZipFileNamePrefix + "archive-of-" + noEntries + "-replays" + GHConstants.ReplaySharedZipFileNameSuffix);
                        if (File.Exists(zipFile))
                            File.Delete(zipFile);

                        SetCreatingShareArchive(true);
                        try
                        {
                            await Task.Run(() => CreateMultiReplayShareArchive(zipFile, selectedFiles));
                        }
                        finally
                        {
                            SetCreatingShareArchive(false);
                        }
                        await Share.RequestAsync(new ShareFileRequest
                        {
                            Title = "Sharing " + noEntries + " Replay" + (noEntries != 1 ? "s" : ""),
                            File = new ShareFile(zipFile)
                        });
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Share File Failure", "GnollHack failed to share " + noEntries + " selected item" + (noEntries != 1 ? "s" : "") + ": " + ex.Message, "OK");
                    }
                }
            }
            else
            {
                GHRecordedGameFile recfile = null;
                string filePath = null;
                if(IsMultiSelect)
                {
                    if (ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count == 1)
                    {
                        if (ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItems[0]);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }
                else
                {
                    if (ReplayCollectionView.SelectedItem != null)
                    {
                        if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItem);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }

                if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                {
                    try
                    {
                        /* Create zip of all relevant files */
                        string targetpath = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                        if (!Directory.Exists(targetpath))
                            AppUtils.CheckCreateDirectory(targetpath);

                        if (recfile.IsFolder)
                        {
                            if (Directory.Exists(filePath))
                            {
                                DirectoryInfo di = new DirectoryInfo(filePath);
                                string dirName = di?.Name;
                                if (!string.IsNullOrEmpty(dirName))
                                {
                                    string zipFile = Path.Combine(targetpath, GHConstants.ReplaySharedZipFileNamePrefix + "archive-of-replays-in-" + dirName + GHConstants.ReplaySharedZipFileNameSuffix);
                                    if (File.Exists(zipFile))
                                        File.Delete(zipFile);

                                    SetCreatingShareArchive(true);
                                    try
                                    {
                                        await Task.Run(() => CreateFolderShareArchive(zipFile, filePath, dirName));
                                    }
                                    finally
                                    {
                                        SetCreatingShareArchive(false);
                                    }
                                    await Share.RequestAsync(new ShareFileRequest
                                    {
                                        Title = "Sharing " + dirName,
                                        File = new ShareFile(zipFile)
                                    });
                                }
                            }
                        }
                        else
                        {
                            FileInfo fi = new FileInfo(filePath);
                            string fileName = fi.Name;
                            string dir = fi.DirectoryName;
                            if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix) && Directory.Exists(dir))
                            {
                                bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                                bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                                bool isZip = isGZip || isNormalZip;
                                string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                                int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                if (subLen > 0)
                                {
                                    string subString = fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                    string zipFile = Path.Combine(targetpath, GHConstants.ReplaySharedZipFileNamePrefix + subString + GHConstants.ReplaySharedZipFileNameSuffix);
                                    if (File.Exists(zipFile))
                                        File.Delete(zipFile);

                                    SetCreatingShareArchive(true);
                                    try
                                    {
                                        await Task.Run(() => CreateReplayShareArchive(zipFile, filePath, dir, subString, isZip, usedZipSuffix));
                                    }
                                    finally
                                    {
                                        SetCreatingShareArchive(false);
                                    }
                                    await Share.RequestAsync(new ShareFileRequest
                                    {
                                        Title = "Sharing " + recfile.FileName,
                                        File = new ShareFile(zipFile)
                                    });
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Share File Failure", "GnollHack failed to share " + filePath + ": " + ex.Message, "OK");
                    }
                }
            }

            ShareButton.IsEnabled = true;
            PopupCancelButton_Clicked(sender, e);
        }

        private static void CreateMultiReplayShareArchive(string zipFile, List<GHRecordedGameFile> recFiles)
        {
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                foreach (GHRecordedGameFile recfile in recFiles)
                {
                    string filePath = recfile.FilePath;
                    if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                    {
                        if (recfile.IsFolder)
                        {
                            if (Directory.Exists(filePath))
                            {
                                string[] files = Directory.GetFiles(filePath);
                                DirectoryInfo di = new DirectoryInfo(filePath);
                                string dirName = di?.Name;
                                if (files != null && !string.IsNullOrEmpty(dirName))
                                {
                                    foreach (string file in files)
                                    {
                                        if (!string.IsNullOrWhiteSpace(file))
                                        {
                                            FileInfo fi = new FileInfo(file);
                                            if (fi != null && !string.IsNullOrWhiteSpace(fi.Name))
                                            {
                                                archive.CreateEntryFromFile(file, Path.Combine(dirName, Path.GetFileName(file)));
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (!string.IsNullOrWhiteSpace(filePath) && recfile != null && File.Exists(filePath))
                            {
                                FileInfo fi = new FileInfo(filePath);
                                string fileName = fi.Name;
                                string dir = fi.DirectoryName;
                                if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix) && Directory.Exists(dir))
                                {
                                    archive.CreateEntryFromFile(filePath, Path.GetFileName(filePath));

                                    bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                                    bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                                    bool isZip = isGZip || isNormalZip;
                                    string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                                    int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                    if (subLen > 0)
                                    {
                                        string subString = fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                        string[] files = Directory.GetFiles(dir);
                                        if (files != null)
                                        {
                                            foreach (string file in files)
                                            {
                                                if (!string.IsNullOrWhiteSpace(file))
                                                {
                                                    string contStart = GHConstants.ReplayContinuationFileNamePrefix + subString;
                                                    FileInfo contFI = new FileInfo(file);
                                                    if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                                                    {
                                                        if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                                        {
                                                            archive.CreateEntryFromFile(file, Path.GetFileName(file));
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void CreateFolderShareArchive(string zipFile, string filePath, string dirName)
        {
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                if (Directory.Exists(filePath))
                {
                    string[] files = Directory.GetFiles(filePath);
                    if (files != null && !string.IsNullOrEmpty(dirName))
                    {
                        foreach (string file in files)
                        {
                            if (!string.IsNullOrWhiteSpace(file))
                            {
                                FileInfo fi = new FileInfo(file);
                                if (fi != null && !string.IsNullOrWhiteSpace(fi.Name))
                                {
                                    archive.CreateEntryFromFile(file, Path.Combine(dirName, Path.GetFileName(file)));
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void CreateReplayShareArchive(string zipFile, string filePath, string dir, string subString, bool isZip, string usedZipSuffix)
        {
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(filePath, Path.GetFileName(filePath));
                string[] files = Directory.GetFiles(dir);
                if (files != null)
                {
                    foreach (string file in files)
                    {
                        if (!string.IsNullOrWhiteSpace(file))
                        {
                            string contStart = GHConstants.ReplayContinuationFileNamePrefix + subString;
                            FileInfo contFI = new FileInfo(file);
                            if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                            {
                                if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                {
                                    archive.CreateEntryFromFile(file, Path.GetFileName(file));
                                }
                            }
                        }
                    }
                }
            }
        }

        private async void SelectButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await SelectButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UploadDownloadGrid.IsVisible = false;
                UploadButton.IsEnabled = true;
                SelectButton.IsEnabled = true;
            }
        }

        private async Task SelectButton_ClickedAsync(object sender, EventArgs e)
        {
            GHRecordedGameFile rgf = null;
            if (!IsMultiSelect && ReplayCollectionView.SelectedItem != null)
            {
                if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                    rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItem;
            }

            if (IsMultiSelect && ReplayCollectionView.SelectedItems.Count == 1)
            {
                if (ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                    rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItems[0];
            }

            if (rgf != null && rgf.IsFolder)
            {
                if(IsCloud)
                    _subDirectoryServer = rgf.FilePath;
                else if(IsDownload)
                    _subDirectoryDownload = string.IsNullOrWhiteSpace(rgf.FilePath) ? null : rgf.FileName + rgf.Extension;
                else if (IsLocal)
                    _subDirectoryLocal = string.IsNullOrWhiteSpace(rgf.FilePath) ? null : rgf.FileName + rgf.Extension;
                await UpdateRecordings();
                return;
            }

            if (IsCloud)
            {
                /* Download */
                await DoDownload();
                return;
            }

            /* Play or Open */
            SelectButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string filePath = null;
            if (rgf != null)
                filePath = rgf.FilePath;

            if (filePath != null)
            {
                string outstr;
                if(GHApp.ValidateReplayFile(filePath, out outstr))
                {
                    if (!await GHApp.WaitForGameEngineThreadToEndAsync(GHConstants.GameStartEngineWaitTimeoutMs))
                    {
                        GHApp.ReportRefusedGameStart("StartReplay");
                        await AppUtils.DisplayMessageBox(this, "Game Still Running",
                            "Your previous game is still running in the background, so a new game cannot start. Please wait a moment and try again. If this keeps happening, close GnollHack and start it again.",
                            "OK");
                    }
                    else
                    {
                        var gamePage = new GamePage(_mainPage);
                        if (await GHApp.TryPushModalPageAsync(gamePage))
                        {
                            await gamePage.StartReplay(filePath, -1);
                        }
                        else
                        {
                            await AppUtils.DisplayMessageBox(this, "Replay Failed", "The game screen could not be opened.", "OK");
                        }
                    }
                }
                else
                {
                    FileInfo fi = new FileInfo(filePath);
                    bool ans = await AppUtils.DisplayMessageBox(this, "Replay Invalid", "Replay " + fi.Name + " is invalid: " + outstr + ". Delete it?", "Yes", "No");
                    if(ans)
                    {
                        try
                        {
                            GHApp.DeleteReplay(filePath);
                            await UpdateRecordings();
                        }
                        catch (Exception ex)
                        {
                            await AppUtils.DisplayMessageBox(this, "Deletion Failed", "GnollHack failed to delete game recording " + filePath + ": " + ex.Message, "OK");
                        }
                    }
                }
            }
            SelectButton.IsEnabled = true;
        }

        private async void CloseButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ClosePageAsync(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task ClosePageAsync(bool playClickedSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            await GHApp.PopModalPageAsync();
        }

        private bool _creatingShareArchive = false;

        private void SetCreatingShareArchive(bool isCreating)
        {
            _creatingShareArchive = isCreating;
            PopupCancelButton.IsEnabled = !isCreating;
            CloudLoadingLabel.Text = isCreating ? "Creating archive..." : "Done creating archive.";
            CloudLoadingGrid.IsVisible = isCreating;
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
            {
                MessagePopup.ClosePopup();
                return false;
            }
            if (!_backPressed && !_creatingShareArchive)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            _gamepadNavigator.Attach();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
        }

        /* Gamepad focus: the replay list, whose Up/Down move the selected row and A runs Play (or Open or
           Download), the folder picker, More, Play, Multiple and Close; B closes the page. In multiple selection
           the list is skipped, as the list cannot show a cursor apart from the selection. Overlays: the
           upload/download progress (Cancel), the action popup (B is Cancel); the archive wait swallows input. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();
        private bool _gamepadListLoaded = false;

        private void InitializeGamepadNavigation()
        {
            _gamepadNavigator.IsBusy = () => CloudLoadingGrid.IsVisible;

            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddCollectionView(ReplayCollectionView, GetGamepadListItems, (item) =>
            {
                if (!IsMultiSelect && SelectButton.IsEnabled)
                    SelectButton.PerformClick();
            });
            main.AddPicker(FolderPicker, null);
            main.AddButton(MoreButton);
            main.AddButton(SelectButton);
            main.AddButton(MultiButton);
            main.AddButton(CloseButton);
            main.HorizontalMoves = true;
            main.SetInitialFocus(ReplayCollectionView, CloseButton);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };

            GHGamepadPageNavigator.Layer layer = _gamepadNavigator.AddOverlay(() => UploadDownloadGrid.IsVisible);
            layer.AddButton(UploadDownloadCancelButton);
            layer.Back = () =>
            {
                if (UploadDownloadCancelButton.IsEnabled)
                    UploadDownloadCancelButton_Clicked(UploadDownloadCancelButton, EventArgs.Empty);
                return true;
            };

            layer = _gamepadNavigator.AddOverlay(() => PopupGrid.IsVisible);
            layer.AddButton(UploadButton);
            layer.AddButton(ShareButton);
            layer.AddButton(DeleteButton);
            layer.AddButton(PopupCancelButton);
            layer.Back = () =>
            {
                if (PopupCancelButton.IsEnabled)
                    PopupCancelButton_Clicked(PopupCancelButton, EventArgs.Empty);
                return true;
            };
        }

        /* The list's items in single selection; none in multiple selection, which makes the list unavailable */
        private System.Collections.IList GetGamepadListItems()
        {
            if (IsMultiSelect)
                return null;
            return ReplayCollectionView.ItemsSource as System.Collections.IList;
        }

        /* After the list is filled: the first time, the gamepad focus goes to the list; later, the list gets a
           selected row again if it has the focus */
        private void UpdateGamepadFocusAfterLoad()
        {
            try
            {
                if (!_gamepadListLoaded)
                {
                    _gamepadListLoaded = true;
                    _gamepadNavigator.Main.FocusInitial();
                }
                else
                {
                    EnsureGamepadListSelection();
                }
                _gamepadNavigator.RefreshVisuals();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        /* The list shows the gamepad focus only as its selection: selects the first row when the list has the
           focus without a selected row */
        private void EnsureGamepadListSelection()
        {
            if (!GHGamepadService.IsActive)
                return;
            if (!ReferenceEquals(_gamepadNavigator.Main.Focus.FocusedView, ReplayCollectionView)
                || !GHGamepadPageNavigator.IsViewAvailable(ReplayCollectionView))
                return;
            System.Collections.IList items = GetGamepadListItems();
            if (items == null || items.Count == 0)
                return;
            object selected = ReplayCollectionView.SelectedItem;
            if (selected != null && items.Contains(selected))
                return;
            ReplayCollectionView.SelectedItem = items[0];
            try
            {
                ReplayCollectionView.ScrollTo(0, -1, ScrollToPosition.MakeVisible, false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            bool handled = _gamepadNavigator.HandleButton(e);
            EnsureGamepadListSelection();
            return handled;
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false
#else
            Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false
#endif
            ) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);

        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;
                ReplayCollectionView.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
                HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                BottomLayout.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);

                /* 500 is the four buttons in one row at 100% */
                if(width > height && width - BottomLayout.Margin.Left - BottomLayout.Margin.Right >= 500 * AppliedScreenScale)
                {
                    ButtonMainStack.Orientation = StackOrientation.Horizontal;
                }
                else
                {
                    ButtonMainStack.Orientation = StackOrientation.Vertical;
                }
            }
        }

        private void MainListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            /* More Menu Buttons */
            UploadButton.IsEnabled = !IsCloud && !IsDownload;
            UploadButton.TextColor = UploadButton.IsEnabled ? GHColors.White : GHColors.Gray;
            ShareButton.IsEnabled = !IsCloud;
            ShareButton.TextColor = ShareButton.IsEnabled ? GHColors.White : GHColors.Gray;
            DeleteButton.IsEnabled = !IsCloud;
            DeleteButton.TextColor = DeleteButton.IsEnabled ? GHColors.Red : GHColors.Gray;

            /* Other Buttons */
            if (IsCloud)
            {
                MoreButton.IsEnabled = false;
                MoreButton.TextColor = GHColors.Gray;
                if (ReplayCollectionView.SelectionMode == SelectionMode.Single)
                {
                    if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                    {
                        if (ReplayCollectionView.SelectedItem != null)
                        {
                            SelectButton.IsEnabled = true;
                            GHRecordedGameFile rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItem;
                            if (rgf.IsFolder)
                            {
                                SelectButton.TextColor = GHColors.LightBlue;
                                SelectButton.Text = "Open";
                                SetSelectButtonFontSize(15.0);
                            }
                            else
                            {
                                SelectButton.TextColor = GHColors.Yellow;
                                SelectButton.Text = "Download";
                                SetSelectButtonFontSize(13.0);
                            }
                        }
                        else
                        {
                            SelectButton.IsEnabled = false;
                            SelectButton.TextColor = GHColors.Gray;
                            SelectButton.Text = "Download";
                            SetSelectButtonFontSize(13.0);
                        }
                    }
                    else
                    {
                        SelectButton.IsEnabled = false;
                        SelectButton.TextColor = GHColors.Gray;
                        SelectButton.Text = "Download";
                        SetSelectButtonFontSize(13.0);
                    }
                }
                else if (ReplayCollectionView.SelectionMode == SelectionMode.Multiple)
                {
                    if (ReplayCollectionView.SelectedItems.Count == 1 && ReplayCollectionView.SelectedItems[0] != null && ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                    {
                        SelectButton.IsEnabled = true;
                        GHRecordedGameFile rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItems[0];
                        if (rgf.IsFolder)
                        {
                            SelectButton.TextColor = GHColors.LightBlue;
                            SelectButton.Text = "Open";
                            SetSelectButtonFontSize(15.0);
                        }
                        else
                        {
                            SelectButton.TextColor = GHColors.Yellow;
                            SelectButton.Text = "Download";
                            SetSelectButtonFontSize(13.0);
                        }
                    }
                    else
                    {

                        SelectButton.Text = "Download";
                        SetSelectButtonFontSize(13.0);
                        if (ReplayCollectionView.SelectedItems.Count > 0)
                        {
                            SelectButton.IsEnabled = true;
                            SelectButton.TextColor = GHColors.Yellow;
                        }
                        else
                        {
                            SelectButton.IsEnabled = false;
                            SelectButton.TextColor = GHColors.Gray;
                        }
                    }
                    UpdateRecordingsLabel();
                }
            }
            else
            {
                SetSelectButtonFontSize(15.0);
                if (ReplayCollectionView.SelectionMode == SelectionMode.Single)
                {
                    if (ReplayCollectionView.SelectedItem != null)
                    {
                        MoreButton.IsEnabled = true;
                        SelectButton.IsEnabled = true;
                        MoreButton.TextColor = GHColors.White;
                        if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                        {
                            GHRecordedGameFile rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItem;
                            if (rgf.IsFolder)
                            {
                                SelectButton.TextColor = GHColors.LightBlue;
                                SelectButton.Text = "Open";
                            }
                            else
                            {
                                SelectButton.TextColor = GHColors.BrighterGreen;
                                SelectButton.Text = "Play";
                            }
                        }
                        else
                        {
                            SelectButton.TextColor = GHColors.White;
                        }
                    }
                    else
                    {
                        SelectButton.Text = "Play";
                        MoreButton.IsEnabled = false;
                        SelectButton.IsEnabled = false;
                        MoreButton.TextColor = GHColors.Gray;
                        SelectButton.TextColor = GHColors.Gray;
                    }
                }
                else if (ReplayCollectionView.SelectionMode == SelectionMode.Multiple)
                {
                    if(ReplayCollectionView.SelectedItems.Count == 1 && ReplayCollectionView.SelectedItems[0] != null && ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                    {
                        MoreButton.IsEnabled = true;
                        SelectButton.IsEnabled = true;
                        MoreButton.TextColor = GHColors.White;
                        GHRecordedGameFile rgf = (GHRecordedGameFile)ReplayCollectionView.SelectedItems[0];
                        if (rgf.IsFolder)
                        {
                            SelectButton.TextColor = GHColors.LightBlue;
                            SelectButton.Text = "Open";
                        }
                        else
                        {
                            SelectButton.TextColor = GHColors.BrighterGreen;
                            SelectButton.Text = "Play";
                        }
                    }
                    else
                    {
                        SelectButton.Text = "Play";
                        if (ReplayCollectionView.SelectedItems.Count > 0)
                        {
                            MoreButton.IsEnabled = true;
                            SelectButton.IsEnabled = false;
                            MoreButton.TextColor = GHColors.White;
                            SelectButton.TextColor = GHColors.Gray;
                        }
                        else
                        {
                            MoreButton.IsEnabled = false;
                            SelectButton.IsEnabled = false;
                            MoreButton.TextColor = GHColors.Gray;
                            SelectButton.TextColor = GHColors.Gray;
                        }
                    }
                    UpdateRecordingsLabel();
                }
            }
        }

        private async void DeleteButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await DeleteButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeleteButton.IsEnabled = true;
            }
        }

        private async Task DeleteButton_ClickedAsync(object sender, EventArgs e)
        {
            DeleteButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if(IsMultiSelect)
            {
                if (ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count > 0)
                {
                    int noErrors = 0;
                    int noEntries = ReplayCollectionView.SelectedItems.Count;
                    int noFiles = 0;
                    int noFolders = 0;
                    foreach(object item in ReplayCollectionView.SelectedItems)
                    {
                        GHRecordedGameFile gHRecordedGameFile = item as GHRecordedGameFile;
                        if (gHRecordedGameFile != null)
                        {
                            if(gHRecordedGameFile.IsFolder)
                                noFolders++;
                            else
                                noFiles++;
                        }
                    }
                    bool areAllFiles = noFiles == noEntries;
                    bool areAllFolders = noFolders == noEntries;

                    string qText;
                    if (noEntries == 1 && ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                        qText = "Are you sure to delete the " + (areAllFolders ? "folder" : "replay") + " " + ((GHRecordedGameFile)ReplayCollectionView.SelectedItems[0]).FileName + "?";
                    else
                        qText = "Are you sure to delete the " + noEntries + " selected " + 
                            (areAllFolders ? "folder" + (noEntries != 1 ? "s" : "") : 
                               areAllFiles ? "replay" + (noEntries != 1 ? "s" : "") : 
                               "replay" + (noFiles != 1 ? "s" : "") + " and folder" + (noFolders != 1 ? "s" : "")) + 
                            "?";
                    if (await AppUtils.DisplayMessageBox(this, "Confirm Deletion", qText, "Yes", "No"))
                    {
                        foreach (object selItem in ReplayCollectionView.SelectedItems)
                        {
                            GHRecordedGameFile recfile = null;
                            string filePath = null;
                            if (selItem != null)
                            {
                                if (selItem is GHRecordedGameFile)
                                    recfile = ((GHRecordedGameFile)selItem);
                                if (recfile != null)
                                    filePath = recfile.FilePath;
                            }
                            if (filePath != null && recfile != null)
                            {
                                try
                                {
                                    if(recfile.IsFolder)
                                        Directory.Delete(filePath, true);
                                    else
                                        GHApp.DeleteReplay(filePath);
                                }
                                catch (Exception ex)
                                {
                                    GHApp.MaybeWriteGHLog("An error occurred while trying to delete " + recfile.FileName + ": " + ex.Message);
                                    noErrors++;
                                }
                            }
                        }
                        if (noErrors > 0)
                        {
                            await AppUtils.DisplayMessageBox(this, "Deletion Failed",
                                noErrors + " error" + (noErrors != 1 ? "s" : "") + " occurred when trying to delete " + noEntries + " replay" + (noEntries != 1 ? "s" : "") + "."
                                + (GHApp.DebugLogMessages ? " See App Log for details." : ""),
                                "OK");
                        }
                        await UpdateRecordings();
                    }
                }
            }
            else
            {
                GHRecordedGameFile recfile = null;
                string filePath = null;

                if (ReplayCollectionView.SelectedItem != null)
                {
                    if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                        recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItem);
                    if (recfile != null)
                        filePath = recfile.FilePath;
                }

                if (filePath != null && recfile != null)
                {
                    if (await AppUtils.DisplayMessageBox(this, "Confirm Deletion", "Are you sure to delete the " + 
                        (recfile.IsFolder ? "folder" : "game recording") + " " + recfile.FileName + "?", "Yes", "No"))
                    {
                        try
                        {
                            if (recfile.IsFolder)
                                Directory.Delete(filePath, true);
                            else
                                GHApp.DeleteReplay(filePath);
                            await UpdateRecordings();
                        }
                        catch (Exception ex)
                        {
                            await AppUtils.DisplayMessageBox(this, "Deletion Failed", "GnollHack failed to delete game recording " + filePath + ": " + ex.Message, "OK");
                        }
                    }
                }
            }

            DeleteButton.IsEnabled = true;
            PopupCancelButton_Clicked(sender, e);
        }

        private void MultiButton_Clicked(object sender, EventArgs e)
        {
            ReplayCollectionView.SelectedItem = null;
            ReplayCollectionView.SelectedItems.Clear();
            if (IsMultiSelect)
            {
                ReplayCollectionView.SelectionMode = SelectionMode.Single;
                MultiButton.Text = "Multiple";
                bkgView.BorderStyle = BorderStyles.Simple;
            }
            else
            {
                ReplayCollectionView.SelectionMode = SelectionMode.Multiple;
                MultiButton.Text = "Single";
                bkgView.BorderStyle = BorderStyles.SimpleAlternative;
            }
            UpdateRecordingsLabel();
        }

        private async Task UpdateServerRecordings()
        {
            RecordingsLabel.Text = "(Loading...)";
            EmptyLabel.IsVisible = false;
            ReplayCollectionView.SelectedItem = null;
            ReplayCollectionView.SelectedItems.Clear();
            ReplayCollectionView.ItemsSource = null;
            MoreButton.IsEnabled = false;
            SelectButton.IsEnabled = false;
            MoreButton.TextColor = GHColors.Gray;
            SelectButton.TextColor = GHColors.Gray;

            List<GHRecordedGameFile> gHRecordedGameFiles = new List<GHRecordedGameFile>();
            List<ContinuationFile> contFiles = new List<ContinuationFile>();            
            int i = 0;

            try
            {
                if(!string.IsNullOrWhiteSpace(_subDirectoryServer))
                {
                    GHRecordedGameFile rgfBack = new GHRecordedGameFile(0, null, "(Back)", "", true, 0, 1, DateTime.Now, DateTime.Now);
                    gHRecordedGameFiles.Add(rgfBack);
                    ObservableCollection<GHRecordedGameFile> ocBack = new ObservableCollection<GHRecordedGameFile>
                    {
                        rgfBack
                    };
                    ReplayCollectionView.ItemsSource = ocBack; /* In the case internet hangs up, so at least "Back" shows up */
                }

                if(!GHApp.HasInternetAccess)
                {
                    RecordingsLabel.Text = "No internet access";
                    return;
                }

                if (!GHApp.IsCloudStorageAvailable(GHCloudArea.Replay))
                {
                    RecordingsLabel.Text = "Cloud replays are temporarily unavailable.";
                    return;
                }

                IGHCloudContainer container = GHApp.GetCloudContainer(GHCloudArea.Replay);

                try
                {
                    // A hierarchical listing may return both virtual directories and blobs.
                    List<GHCloudItem> cloudItems = await container.ListAsync(_subDirectoryServer ?? "", true, CancellationToken.None);
                    if (cloudItems != null)
                    {
                        foreach (GHCloudItem cloudItem in cloudItems)
                        {
                            if (cloudItem == null)
                                continue;

                            if (cloudItem.IsPrefix)
                            {
                                // Write out the prefix of the virtual directory.
                                Debug.WriteLine(i + ": Virtual directory prefix: " + cloudItem.Name);
                                gHRecordedGameFiles.Add(new GHRecordedGameFile(i, cloudItem.Name, cloudItem.Name, "", true, 0, 1, DateTime.Now, DateTime.Now));
                            }
                            else if (cloudItem.Name != null)
                            {
                                Debug.WriteLine(i + ": Item name without prefix: " + cloudItem.Name);
                                if(!string.IsNullOrWhiteSpace(cloudItem.Name))
                                {
                                    string nameWithoutPrefix;
                                    if(string.IsNullOrWhiteSpace(_subDirectoryServer))
                                    {
                                        nameWithoutPrefix = cloudItem.Name;
                                    }
                                    else
                                    {
                                        if (cloudItem.Name.Length > _subDirectoryServer.Length && cloudItem.Name.StartsWith(_subDirectoryServer))
                                            nameWithoutPrefix = cloudItem.Name.Substring(_subDirectoryServer.Length);
                                        else
                                            nameWithoutPrefix = cloudItem.Name;
                                    }

                                    if(nameWithoutPrefix.StartsWith(GHConstants.ReplayFileNamePrefix))
                                    {
                                        i++;
                                        gHRecordedGameFiles.Add(new GHRecordedGameFile(i, cloudItem.Name, cloudItem.Name, "", false,
                                            cloudItem.Length, 1,
                                              (cloudItem.CreatedOn ?? DateTimeOffset.Now).DateTime,
                                              (cloudItem.LastModified ?? DateTimeOffset.Now).DateTime));
                                    }
                                    else if (nameWithoutPrefix.StartsWith(GHConstants.ReplayContinuationFileNamePrefix))
                                    {
                                        if(!string.IsNullOrWhiteSpace(cloudItem.Name))
                                            contFiles.Add(new ContinuationFile(cloudItem.Name, cloudItem.Length));
                                    }
                                }
                            }
                            else
                            {
                                Debug.WriteLine(i + ": Item name is null");
                                //i++;
                                //gHRecordedGameFiles.Add(new GHRecordedGameFile(i, "?", "?", "", false, 0, 1, DateTime.Now, DateTime.Now));

                            }
                        }
                    }

                    string prefix = !string.IsNullOrWhiteSpace(_subDirectoryServer) ? _subDirectoryServer : "";
                    foreach (ContinuationFile contFile in contFiles)
                    {
                        string contFileName = contFile.FileName;
                        if (string.IsNullOrWhiteSpace(contFileName))
                            continue;

                        int zipSuffixLen = contFileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix) ? GHConstants.ReplayGZipFileNameSuffix.Length
                            : contFileName.EndsWith(GHConstants.ReplayZipFileNameSuffix) ? GHConstants.ReplayZipFileNameSuffix.Length : 0;
                        int extraRemoved = 0;
                        for (int j = contFileName.Length - GHConstants.ReplayFileNameSuffix.Length - zipSuffixLen - 1; j >= 0; j--)
                        {
                            char c = contFileName[j];
                            if (c >= '0' && c <= '9')
                            {
                                if (j == 0)
                                {
                                    extraRemoved = 0; /* Error */
                                    break;
                                }
                                else
                                    extraRemoved++;
                            }
                            else if (c == GHConstants.ReplayFileContinuationNumberDivisor[0])
                            {
                                extraRemoved++;
                                break;
                            }
                            else
                            {
                                extraRemoved = 0; /* Error */
                                break;
                            }
                        }
                        if (contFileName.Length > prefix.Length + GHConstants.ReplayContinuationFileNamePrefix.Length + GHConstants.ReplayFileNameSuffix.Length + zipSuffixLen + extraRemoved)
                        {
                            string middlePart = contFileName.Substring(
                                prefix.Length + GHConstants.ReplayContinuationFileNamePrefix.Length,
                                contFileName.Length - prefix.Length - GHConstants.ReplayContinuationFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - zipSuffixLen - extraRemoved);

                            foreach (GHRecordedGameFile rgf in gHRecordedGameFiles)
                            {
                                if(rgf != null && rgf.FilePath != null)
                                {
                                    if (rgf.FilePath.StartsWith(prefix + GHConstants.ReplayFileNamePrefix + middlePart + GHConstants.ReplayFileNameSuffix))
                                    {
                                        rgf.ContinuationFiles.Add(new ContinuationFile(contFileName, contFile.FileSize));
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.WriteLine(e.Message);
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
            }

            gHRecordedGameFiles.Sort(new RecordedGameFileComparer());
            ObservableCollection<GHRecordedGameFile> oc = new ObservableCollection<GHRecordedGameFile>();
            int idx = 0;
            foreach(GHRecordedGameFile rgf in gHRecordedGameFiles)
            {
                if(!rgf.IsFolder)
                {
                    string nameWithoutPrefix;
                    string nameext = rgf.FileName + rgf.Extension;
                    if (string.IsNullOrWhiteSpace(_subDirectoryServer) || nameext.Length <= _subDirectoryServer.Length || !nameext.StartsWith(_subDirectoryServer))
                        nameWithoutPrefix = rgf.FileName + rgf.Extension;
                    else
                        nameWithoutPrefix = nameext.Substring(_subDirectoryServer.Length);
                    string basePath = Path.Combine(GHApp.GHPath, GHConstants.ReplayDownloadFromCloudDirectory);
                    string filePath;
                    if (!string.IsNullOrWhiteSpace(_subDirectoryServer) && _subDirectoryServer.Length > 0)
                        filePath = Path.Combine(basePath, _subDirectoryServer[_subDirectoryServer.Length - 1] == GHConstants.AzureBlobStorageDelimiter[0] ? _subDirectoryServer.Substring(0, _subDirectoryServer.Length - 1) : _subDirectoryServer, nameWithoutPrefix);
                    else
                        filePath = Path.Combine(basePath, nameWithoutPrefix);

                    if (File.Exists(filePath))
                        rgf.Downloaded = true;

                    string username = GHApp.XlogUserName;
                    if(!string.IsNullOrWhiteSpace(_subDirectoryServer) && !string.IsNullOrWhiteSpace(username) && GHApp.XlogUserNameVerified)
                    {
                        string usedDirName;
                        if (_subDirectoryServer.Length > 1 && _subDirectoryServer[_subDirectoryServer.Length - 1] == GHConstants.AzureBlobStorageDelimiter[0])
                            usedDirName = _subDirectoryServer.Substring(0, _subDirectoryServer.Length - 1);
                        else
                            usedDirName = _subDirectoryServer;

                        if(usedDirName == username)
                        {
                            string basePathLocal = Path.Combine(GHApp.GHPath, GHConstants.ReplayDirectory);
                            string filePathLocal = Path.Combine(basePathLocal, nameWithoutPrefix);
                            if (File.Exists(filePathLocal))
                                rgf.Uploaded = true;
                        }
                    }

                    /* Sort indices in the right order */
                    idx++;
                    rgf.Index = idx;
                }
                oc.Add(rgf);
            }

            ReplayCollectionView.SelectedItem = null;
            ReplayCollectionView.SelectedItems.Clear();
            ReplayCollectionView.ItemsSource = null;
            ReplayCollectionView.ItemsSource = oc;
            UpdateRecordingsLabel();
        }

        //private readonly object _uploadDownloadLock = new object();
        private int _uploadDownloadCancelled = 0;
        public bool UploadDownloadCancelled { get { return Interlocked.CompareExchange(ref _uploadDownloadCancelled, 0, 0) != 0; } set { Interlocked.Exchange(ref _uploadDownloadCancelled, value ? 1 : 0); } }
        private CancellationTokenSource _uploadDownloadCts = null;

        private async void UploadButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await UploadButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UploadDownloadGrid.IsVisible = false;
                UploadButton.IsEnabled = true;
            }
        }

        private async Task UploadButton_ClickedAsync(object sender, EventArgs e)
        {
            UploadButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if (!GHApp.HasInternetAccess)
            {
                await AppUtils.DisplayMessageBox(this, "No Internet Connection", "Uploading replays requires an internet connection.", "OK");
                UploadButton.IsEnabled = true;
                PopupCancelButton_Clicked(sender, e);
                return;
            }

            if (!GHApp.CanUploadReplays)
            {
                await AppUtils.DisplayMessageBox(this, "GnollHack Account Needed", "Uploading replays needs a GnollHack account under Settings > Server Posting.", "OK");
                UploadButton.IsEnabled = true;
                PopupCancelButton_Clicked(sender, e);
                return;
            }

            UploadDownloadTitleLabel.Text = "Uploading...";
            UploadDownloadFileLabel.Text = "Initializing...";
            UploadDownloadStatusLabel.Text = "Please wait...";
            UploadDownloadGrid.IsVisible = true;
            UploadDownloadCancelled = false;
            if(_uploadDownloadCts == null)
                _uploadDownloadCts = new CancellationTokenSource();

            if (IsMultiSelect && ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count != 1)
            {
                int noFiles = ReplayCollectionView.SelectedItems.Count;
                if (noFiles > 0)
                {
                    try
                    {
                        IGHCloudContainer container = GHApp.GetCloudContainer(GHCloudArea.Replay);
                        List<string> uploadNames = new List<string>();
                        int fileIdx = 0;
                        int noValidFiles = 0;
                        foreach (object selItem in ReplayCollectionView.SelectedItems)
                        {

                            GHRecordedGameFile recfile = null;
                            string filePath = null;
                            if (selItem != null)
                            {
                                if (selItem is GHRecordedGameFile)
                                    recfile = ((GHRecordedGameFile)selItem);
                                if (recfile != null)
                                    filePath = recfile.FilePath;
                            }

                            if (recfile != null && recfile.IsFolder)
                                continue;

                            if (!string.IsNullOrWhiteSpace(filePath) && recfile != null && File.Exists(filePath))
                            {
                                FileInfo fi = new FileInfo(filePath);
                                string fileName = fi.Name;
                                string dir = fi.DirectoryName;
                                if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix) && Directory.Exists(dir))
                                {
                                    noValidFiles++;
                                    AddLocalReplayUploadNames(fileName, dir, uploadNames);
                                }
                            }
                        }

                        Dictionary<string, BlobClient> grants = uploadNames.Count > 0
                            ? await container.GetBlobsAsync(uploadNames, GHCloudAccess.Write, _uploadDownloadCts.Token)
                            : new Dictionary<string, BlobClient>();

                        foreach (object selItem in ReplayCollectionView.SelectedItems)
                        {
                            if (UploadDownloadCancelled)
                                break;

                            GHRecordedGameFile recfile = null;
                            string filePath = null;
                            if (selItem != null)
                            {
                                if (selItem is GHRecordedGameFile)
                                    recfile = ((GHRecordedGameFile)selItem);
                                if (recfile != null)
                                    filePath = recfile.FilePath;
                            }

                            if (recfile != null && recfile.IsFolder)
                                continue;

                            if (!string.IsNullOrWhiteSpace(filePath) && recfile != null && File.Exists(filePath))
                            {
                                FileInfo fi = new FileInfo(filePath);
                                string fileName = fi.Name;
                                string dir = fi.DirectoryName;
                                if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix) && Directory.Exists(dir))
                                {
                                    fileIdx++;
                                    UploadDownloadFileLabel.Text = fileName;
                                    UploadDownloadStatusLabel.Text = "Main replay file " + fileIdx + " of " + noValidFiles;
                                    GHApp.MaybeWriteGHLog("UploadButton_Clicked: UploadFromFileAsync, " + fileName + ", " + UploadDownloadStatusLabel.Text);
                                    await GHApp.UploadFromFileAsync(container, GetCloudGrant(grants, fileName), fileName, filePath, _uploadDownloadCts.Token);
                                    recfile.Uploaded = true;
                                    if (UploadDownloadCancelled)
                                        break;

                                    bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                                    bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                                    bool isZip = isGZip || isNormalZip;
                                    string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                                    int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                    if (subLen > 0)
                                    {
                                        string subString = fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                        string contStart = GHConstants.ReplayContinuationFileNamePrefix + subString;
                                        string[] files = Directory.GetFiles(dir);
                                        if (files != null)
                                        {
                                            int subFileIdx = 0;
                                            int noSubFiles = 0;
                                            foreach (string file in files)
                                            {
                                                if (!string.IsNullOrWhiteSpace(file))
                                                {
                                                    FileInfo contFI = new FileInfo(file);
                                                    if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                                                    {
                                                        if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                                        {
                                                            noSubFiles++;
                                                        }
                                                    }
                                                }
                                            }
                                            foreach (string file in files)
                                            {
                                                if (UploadDownloadCancelled)
                                                    break;

                                                if (!string.IsNullOrWhiteSpace(file))
                                                {
                                                    FileInfo contFI = new FileInfo(file);
                                                    if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                                                    {
                                                        if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                                        {
                                                            subFileIdx++;
                                                            UploadDownloadFileLabel.Text = contFI.Name;
                                                            UploadDownloadStatusLabel.Text = "Continuation " + subFileIdx + " of " + noSubFiles + " for file " + fileIdx + " of " + noValidFiles;
                                                            GHApp.MaybeWriteGHLog("UploadButton_Clicked: UploadFromFileAsync, cont, " + contFI.Name + ", " + UploadDownloadStatusLabel.Text);
                                                            await GHApp.UploadFromFileAsync(container, GetCloudGrant(grants, contFI.Name), contFI.Name, file, _uploadDownloadCts.Token);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Upload File Failure", "GnollHack failed to upload " + noFiles + " replay" + (noFiles != 1 ? "s" : "") + ": " + GetCloudErrorText(ex), "OK");
                    }
                }
            }
            else
            {
                GHRecordedGameFile recfile = null;
                string filePath = null;
                if (IsMultiSelect)
                {
                    if (ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count == 1)
                    {
                        if (ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItems[0]);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }
                else
                {
                    if (ReplayCollectionView.SelectedItem != null)
                    {
                        if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItem);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }

                if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(filePath);
                        string fileName = fi.Name;
                        string dir = fi.DirectoryName;
                        if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix) && Directory.Exists(dir))
                        {
                            bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                            bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                            bool isZip = isGZip || isNormalZip;
                            string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                            int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                            if (subLen > 0)
                            {
                                IGHCloudContainer container = GHApp.GetCloudContainer(GHCloudArea.Replay);
                                List<string> uploadNames = new List<string>();
                                AddLocalReplayUploadNames(fileName, dir, uploadNames);
                                Dictionary<string, BlobClient> grants = await container.GetBlobsAsync(uploadNames, GHCloudAccess.Write, _uploadDownloadCts.Token);

                                UploadDownloadFileLabel.Text = fileName;
                                UploadDownloadStatusLabel.Text = "Main replay file";
                                await GHApp.UploadFromFileAsync(container, GetCloudGrant(grants, fileName), fileName, filePath, _uploadDownloadCts.Token);

                                string[] files = Directory.GetFiles(dir);
                                if (files != null)
                                {
                                    string subString = fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                    string contStart = GHConstants.ReplayContinuationFileNamePrefix + subString;
                                    int subFileIdx = 0;
                                    int noSubFiles = 0;
                                    foreach (string file in files)
                                    {
                                        if (!string.IsNullOrWhiteSpace(file))
                                        {
                                            FileInfo contFI = new FileInfo(file);
                                            if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                                            {
                                                if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                                {
                                                    noSubFiles++;
                                                }
                                            }
                                        }
                                    }
                                    foreach (string file in files)
                                    {
                                        if (UploadDownloadCancelled)
                                            break;

                                        if (!string.IsNullOrWhiteSpace(file))
                                        {
                                            FileInfo contFI = new FileInfo(file);
                                            if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                                            {
                                                if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file))
                                                {
                                                    subFileIdx++;
                                                    UploadDownloadFileLabel.Text = contFI.Name;
                                                    UploadDownloadStatusLabel.Text = "Continuation " + subFileIdx + " of " + noSubFiles;
                                                    await GHApp.UploadFromFileAsync(container, GetCloudGrant(grants, contFI.Name), contFI.Name, file, _uploadDownloadCts.Token);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Upload File Failure", "GnollHack failed to upload " + filePath + ": " + GetCloudErrorText(ex), "OK");
                    }
                }
            }

            if (_uploadDownloadCts != null)
            {
                _uploadDownloadCts.Dispose();
                _uploadDownloadCts = null;
            }
            UploadDownloadFileLabel.Text = "Done.";
            UploadDownloadStatusLabel.Text = "";
            UploadDownloadGrid.IsVisible = false;
            UploadButton.IsEnabled = true;
            PopupCancelButton_Clicked(sender, e);
        }

        private async void DownloadButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await DoDownload();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UploadDownloadGrid.IsVisible = false;
                UploadButton.IsEnabled = true;
                SelectButton.IsEnabled = true;
            }
        }

        private async Task DoDownload()
        {
            SelectButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if (!GHApp.HasInternetAccess)
            {
                await AppUtils.DisplayMessageBox(this, "No Internet Connection", "Downloading replays requires an internet connection.", "OK");
                SelectButton.IsEnabled = true;
                PopupCancelButton_Clicked(this, EventArgs.Empty);
                return;
            }

            UploadDownloadTitleLabel.Text = "Downloading...";
            UploadDownloadFileLabel.Text = "Initializing...";
            UploadDownloadStatusLabel.Text = "Please wait...";
            UploadDownloadGrid.IsVisible = true;
            UploadDownloadCancelled = false;
            if (_uploadDownloadCts == null)
                _uploadDownloadCts = new CancellationTokenSource();

            string prefix = _subDirectoryServer;

            if (IsMultiSelect && ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count != 1)
            {
                int noFiles = ReplayCollectionView.SelectedItems.Count;
                int fileIdx = 0;
                if (noFiles > 0)
                {
                    try
                    {
                        IGHCloudContainer container = GHApp.GetCloudContainer(GHCloudArea.Replay);
                        List<string> downloadNames = new List<string>();
                        int noValidFiles = 0;
                        foreach (object selItem in ReplayCollectionView.SelectedItems)
                        {
                            GHRecordedGameFile recfile = null;
                            string filePath = null;
                            if (selItem != null)
                            {
                                if (selItem is GHRecordedGameFile)
                                    recfile = ((GHRecordedGameFile)selItem);
                                if (recfile != null)
                                    filePath = recfile.FilePath;
                            }

                            if (recfile != null && recfile.IsFolder)
                                continue;

                            if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                            {
                                string fileName = string.IsNullOrWhiteSpace(prefix) || prefix.Length >= filePath.Length ? filePath : filePath.Substring(prefix.Length);
                                if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix))
                                {
                                    noValidFiles++;
                                    AddCloudReplayDownloadNames(filePath, recfile.ContinuationFiles, downloadNames);
                                }
                            }
                        }

                        Dictionary<string, BlobClient> grants = downloadNames.Count > 0
                            ? await container.GetBlobsAsync(downloadNames, GHCloudAccess.Read, _uploadDownloadCts.Token)
                            : new Dictionary<string, BlobClient>();

                        foreach (object selItem in ReplayCollectionView.SelectedItems)
                        {
                            if (UploadDownloadCancelled)
                                break;

                            GHRecordedGameFile recfile = null;
                            string filePath = null;
                            if (selItem != null)
                            {
                                if (selItem is GHRecordedGameFile)
                                    recfile = ((GHRecordedGameFile)selItem);
                                if (recfile != null)
                                    filePath = recfile.FilePath;
                            }

                            if (recfile != null && recfile.IsFolder)
                                continue;

                            if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                            {
                                string fileName = string.IsNullOrWhiteSpace(prefix) || prefix.Length >= filePath.Length ? filePath : filePath.Substring(prefix.Length);
                                if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix))
                                {
                                    fileIdx++;
                                    UploadDownloadFileLabel.Text = fileName;
                                    UploadDownloadStatusLabel.Text = "Main replay file " + fileIdx + " of " + noValidFiles;
                                    await GHApp.DownloadFileAsync(container, GetCloudGrant(grants, filePath), prefix, filePath, recfile.BaseFileSize, _uploadDownloadCts.Token);
                                    recfile.Downloaded = true;
                                    if (UploadDownloadCancelled)
                                        break;

                                    List<ContinuationFile> files = recfile.ContinuationFiles;
                                    if (files != null)
                                    {
                                        int subFileIdx = 0;
                                        int noOfSubFiles = files.Count;
                                        foreach (ContinuationFile cfile in files)
                                        {
                                            if (UploadDownloadCancelled)
                                                break;

                                            string filename = cfile.FileName;
                                            if (!string.IsNullOrWhiteSpace(filename))
                                            {
                                                subFileIdx++;
                                                string contFileName = string.IsNullOrWhiteSpace(prefix) || prefix.Length >= filename.Length ? filename : filename.Substring(prefix.Length);
                                                UploadDownloadFileLabel.Text = contFileName;
                                                UploadDownloadStatusLabel.Text = "Continuation " + subFileIdx + " of " + noOfSubFiles + " for file " + fileIdx + " of " + noValidFiles;
                                                await GHApp.DownloadFileAsync(container, GetCloudGrant(grants, filename), prefix, filename, cfile.FileSize, _uploadDownloadCts.Token);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Download File Failure", "GnollHack failed to download " + noFiles + " replay" + (noFiles != 1 ? "s" : "") + ": " + GetCloudErrorText(ex), "OK");
                    }
                }
            }
            else
            {
                GHRecordedGameFile recfile = null;
                string filePath = null;
                if (IsMultiSelect)
                {
                    if (ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count == 1)
                    {
                        if (ReplayCollectionView.SelectedItems[0] is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItems[0]);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }
                else
                {
                    if (ReplayCollectionView.SelectedItem != null)
                    {
                        if (ReplayCollectionView.SelectedItem is GHRecordedGameFile)
                            recfile = ((GHRecordedGameFile)ReplayCollectionView.SelectedItem);
                        if (recfile != null)
                            filePath = recfile.FilePath;
                    }
                }

                if (!string.IsNullOrWhiteSpace(filePath) && recfile != null)
                {
                    try
                    {
                        string fileName = string.IsNullOrWhiteSpace(prefix) || prefix.Length >= filePath.Length ? filePath : filePath.Substring(prefix.Length);
                        if (!string.IsNullOrWhiteSpace(fileName) && fileName.StartsWith(GHConstants.ReplayFileNamePrefix))
                        {
                            IGHCloudContainer container = GHApp.GetCloudContainer(GHCloudArea.Replay);
                            List<string> downloadNames = new List<string>();
                            AddCloudReplayDownloadNames(filePath, recfile.ContinuationFiles, downloadNames);
                            Dictionary<string, BlobClient> grants = await container.GetBlobsAsync(downloadNames, GHCloudAccess.Read, _uploadDownloadCts.Token);

                            UploadDownloadFileLabel.Text = fileName;
                            UploadDownloadStatusLabel.Text = "Main replay file";
                            await GHApp.DownloadFileAsync(container, GetCloudGrant(grants, filePath), prefix, filePath, recfile.BaseFileSize, _uploadDownloadCts.Token);
                            List<ContinuationFile> files = recfile.ContinuationFiles;
                            if (files != null)
                            {
                                int subFileIdx = 0;
                                int noOfSubFiles = files.Count;
                                foreach (ContinuationFile cfile in files)
                                {
                                    if (UploadDownloadCancelled)
                                        break;

                                    string filename = cfile.FileName;
                                    if (!string.IsNullOrWhiteSpace(filename))
                                    {
                                        subFileIdx++;
                                        string contFileName = string.IsNullOrWhiteSpace(prefix) || prefix.Length >= filename.Length ? filename : filename.Substring(prefix.Length);
                                        UploadDownloadFileLabel.Text = contFileName;
                                        UploadDownloadStatusLabel.Text = "Continuation " + subFileIdx + " of " + noOfSubFiles;
                                        await GHApp.DownloadFileAsync(container, GetCloudGrant(grants, filename), prefix, filename, cfile.FileSize, _uploadDownloadCts.Token);
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        await AppUtils.DisplayMessageBox(this, "Download File Failure", "GnollHack failed to download " + filePath + ": " + GetCloudErrorText(ex), "OK");
                    }
                }
            }

            if (_uploadDownloadCts != null)
            {
                _uploadDownloadCts.Dispose();
                _uploadDownloadCts = null;
            }
            UploadDownloadFileLabel.Text = "Done.";
            UploadDownloadStatusLabel.Text = "";
            UploadDownloadGrid.IsVisible = false;
            UploadButton.IsEnabled = true;
            PopupCancelButton_Clicked(this, EventArgs.Empty);
            await UpdateRecordings();
        }

        /* Adds the file names of a local main replay file and its continuation files in 'dir', as Write grant keys */
        private static void AddLocalReplayUploadNames(string fileName, string dir, List<string> names)
        {
            if (string.IsNullOrWhiteSpace(fileName) || names == null)
                return;
            if (!names.Contains(fileName))
                names.Add(fileName);

            bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
            bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
            bool isZip = isGZip || isNormalZip;
            string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
            int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
            if (subLen <= 0 || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return;

            string subString = fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
            string contStart = GHConstants.ReplayContinuationFileNamePrefix + subString;
            string[] files = Directory.GetFiles(dir);
            if (files == null)
                return;

            foreach (string file in files)
            {
                if (string.IsNullOrWhiteSpace(file))
                    continue;

                FileInfo contFI = new FileInfo(file);
                if (contFI != null && !string.IsNullOrWhiteSpace(contFI.Name))
                {
                    if (contFI.Name.StartsWith(contStart) && (!isZip || file.EndsWith(usedZipSuffix)) && File.Exists(file) && !names.Contains(contFI.Name))
                        names.Add(contFI.Name);
                }
            }
        }

        /* Adds the full blob names of a cloud main replay file and its continuation files, as Read grant keys */
        private static void AddCloudReplayDownloadNames(string blobName, List<ContinuationFile> continuationFiles, List<string> names)
        {
            if (names == null)
                return;
            if (!string.IsNullOrWhiteSpace(blobName) && !names.Contains(blobName))
                names.Add(blobName);
            if (continuationFiles == null)
                return;

            foreach (ContinuationFile cfile in continuationFiles)
            {
                if (!string.IsNullOrWhiteSpace(cfile.FileName) && !names.Contains(cfile.FileName))
                    names.Add(cfile.FileName);
            }
        }

        /* The grant for 'key', or null, in which case the transfer helper requests its own */
        private static BlobClient GetCloudGrant(Dictionary<string, BlobClient> grants, string key)
        {
            BlobClient granted;
            if (grants != null && key != null && grants.TryGetValue(key, out granted))
                return granted;
            return null;
        }

        /* Text for a failed transfer that never contains a URL: the server's own refusal text, or the storage status and error code */
        private static string GetCloudErrorText(Exception ex)
        {
            if (ex == null)
                return "";
            if (ex is GHCloudRefusedException || ex is GHCloudUnavailableException)
                return ex.Message;
            RequestFailedException rfe = ex as RequestFailedException;
            if (rfe != null)
                return "Cloud storage error " + rfe.Status + (string.IsNullOrWhiteSpace(rfe.ErrorCode) ? "" : " (" + rfe.ErrorCode + ")");
            return ex.Message;
        }

        private void PopupCancelButton_Clicked(object sender, EventArgs e)
        {
            PopupGrid.IsVisible = false;
            MoreButton.IsEnabled = true;
        }

        private void MoreButton_Clicked(object sender, EventArgs e)
        {
            bool hasSelection = IsMultiSelect 
                ? (ReplayCollectionView.SelectedItems != null && ReplayCollectionView.SelectedItems.Count > 0)
                : (ReplayCollectionView.SelectedItem != null);
            if (!hasSelection)
                return;

            MoreButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            /* Hide irrelevant actions based on current tab */
            UploadButton.IsVisible = IsLocal; /* Can only upload from local */
            DeleteButton.IsVisible = !IsCloud; /* Cannot delete from cloud directly */

            PopupGrid.IsVisible = true;
        }

        private void UploadDownloadCancelButton_Clicked(object sender, EventArgs e)
        {
            _uploadDownloadCts.Cancel();
            UploadDownloadCancelled = true;
            UploadDownloadGrid.IsVisible = false;
        }

        private async void ServerSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            try
            {
                await UpdateLocalOrServerRecordings(e.Value);
                UpdateButtons();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async void FolderPicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                await UpdateLocalOrServerRecordings(IsCloud);
                UpdateButtons();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        public void ClosePage()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (MessagePopup.IsPopupOpen)
                        {
                            MessagePopup.ClosePopup();
                        }
                        else if (UploadDownloadGrid.IsVisible)
                        {
                            if (UploadDownloadCancelButton.IsEnabled)
                            {
                                UploadDownloadCancelButton_Clicked(UploadDownloadCancelButton, EventArgs.Empty);
                            }
                        }
                        else if (PopupGrid.IsVisible)
                        {
                            if (PopupCancelButton.IsEnabled)
                            {
                                PopupCancelButton_Clicked(PopupCancelButton, EventArgs.Empty);
                            }
                        }
                        else
                        {
                            if (CloseButton.IsEnabled)
                                await ClosePageAsync(true);
                        }
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }

                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }
    }

    public class FileDateComparer : IComparer<string>
    {
        public int Compare(string s1, string s2)
        {
            try
            {
                if (!File.Exists(s1))
                    return -1;
                if (!File.Exists(s2))
                    return 1;
                FileInfo fileInfo1 = new FileInfo(s1);
                FileInfo fileInfo2 = new FileInfo(s2);
                return -1 * fileInfo1.CreationTime.CompareTo(fileInfo2.CreationTime);
            }
            catch
            { 
                return -1; 
            }
        }
    }
    public class RecordedGameFileComparer : IComparer<GHRecordedGameFile>
    {
        public int Compare(GHRecordedGameFile s1, GHRecordedGameFile s2)
        {
            try
            {
                if(s1 == null && s2 == null)
                    return 0;
                if (s1 == null)
                    return -1;
                if (s2 == null)
                    return 1;

                string comp1str = (string.IsNullOrWhiteSpace(s1.FileName) ? "" : s1.FileName) + (string.IsNullOrWhiteSpace(s1.Extension) ? "" : s1.Extension);
                string comp2str = (string.IsNullOrWhiteSpace(s2.FileName) ? "" : s2.FileName) + (string.IsNullOrWhiteSpace(s2.Extension) ? "" : s2.Extension);
                if (s1.IsFolder && s2.IsFolder)
                {
                    if(s1.FilePath == null && s2.FilePath == null)
                        return 0;
                    if (s1.FilePath == null)
                        return -1;
                    if (s2.FilePath == null)
                        return 1;
                    return string.Compare(comp1str, comp2str);
                }
                if (s1.IsFolder)
                    return -1;
                if (s2.IsFolder)
                    return 1;
                if (s1.FilePath == null && s2.FilePath == null)
                    return 0;
                if (s1.FilePath == null)
                    return -1;
                if (s2.FilePath == null)
                    return 1;
                int res = -1 * DateTime.Compare(s1.LastWriteTime, s2.LastWriteTime);
                if (res != 0)
                    return res;
                else
                    return string.Compare(comp1str, comp2str);
            }
            catch
            {
                return -1;
            }
        }
    }
}
