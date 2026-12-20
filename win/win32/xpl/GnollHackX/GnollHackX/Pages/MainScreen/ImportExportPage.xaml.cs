using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO.Compression;
using System.IO;
using static System.Net.WebRequestMethods;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;
using GnollHackX.Pages.Game;
using GnollHackX.Controls;
using static Xamarin.Essentials.AppleSignInAuthenticator;

namespace GnollHackX.Pages.MainScreen
#endif
{
	public partial class ImportExportPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
	{
		public ImportExportPage ()
		{
			InitializeComponent ();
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
                lblHeader.TextColor = GHColors.White;
            }
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
            });
        }

        private async void btnExportSavedGames_Clicked(object sender, EventArgs e)
        {
            try
            {
                await RunFileOperationAsync(ExportSavedGamesAsync);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task ExportSavedGamesAsync()
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);
            string archive_file = "";
            try
            {
                archive_file = await Task.Run(() => AppUtils.CreateSavedGamesZipArchive());
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Archive Creation Failure", "GnollHack failed to create a saved games archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            try
            {
                if (archive_file != "")
                    await AppUtils.ShareFile(this, archive_file, "GnollHack Saved Games");
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Share File Failure", "GnollHack failed to share a saved games archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            ImportExportGrid.IsEnabled = true;
        }

        private async void btnImportSavedGames_Clicked(object sender, EventArgs e)
        {
            try
            {
                await RunFileOperationAsync(ImportSavedGamesAsync);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task ImportSavedGamesAsync()
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);
            try
            {
                FileResult file = await FilePicker.PickAsync();

                if (file != null)
                {
                    using (Stream s = await AppUtils.OpenPickedFileAsync(file))
                    {
                        if (s != null)
                        {
                            string gnhpath = GHApp.GHPath;
                            if (file.FileName.EndsWith(GHConstants.SavedGameSharedZipFileNameSuffix, StringComparison.OrdinalIgnoreCase))
                            {
                                string savedirpath = Path.Combine(gnhpath, GHConstants.SaveDirectory);
                                AppUtils.CheckCreateDirectory(savedirpath);

                                string tempdirpath = Path.Combine(gnhpath, GHConstants.SaveDirectory, GHConstants.UnzipTempSubDirectory);
                                if (Directory.Exists(tempdirpath))
                                    Directory.Delete(tempdirpath, true);
                                AppUtils.CheckCreateDirectory(tempdirpath);

                                string temp2dirpath = Path.Combine(gnhpath, GHConstants.SaveDirectory, GHConstants.UnzipZipSubDirectory);
                                if (Directory.Exists(temp2dirpath))
                                    Directory.Delete(temp2dirpath, true);
                                AppUtils.CheckCreateDirectory(temp2dirpath);

                                string ziptargetfilename = file.FileName;
                                string fulltargetpath = Path.Combine(tempdirpath, ziptargetfilename);
                                string fulltargetpath2 = Path.Combine(savedirpath, ziptargetfilename);
                                if (System.IO.File.Exists(fulltargetpath2))
                                    System.IO.File.Delete(fulltargetpath2);

                                await Task.Run(() =>
                                {
                                    using (Stream t = System.IO.File.Open(fulltargetpath, FileMode.Create))
                                    {
                                        s.CopyTo(t);
                                    }
                                    using (ZipArchive ziparch = ZipFile.OpenRead(fulltargetpath))
                                    {
                                        ziparch.ExtractToDirectory(temp2dirpath);
                                    }
                                });
                                int nextracted = 0;
                                string[] extractedfiles = Directory.GetFiles(temp2dirpath);
                                if (extractedfiles != null)
                                {
                                    foreach (string filestr in extractedfiles)
                                    {
                                        if (System.IO.File.Exists(filestr))
                                        {
                                            string out_str = "";
                                            if (GHApp.GnollHackService.ValidateSaveFile(filestr, out out_str))
                                            {
                                                FileInfo fileInfo = new FileInfo(filestr);
                                                string finalname = Path.Combine(savedirpath, fileInfo.Name + ".i");
                                                if (System.IO.File.Exists(finalname))
                                                    System.IO.File.Delete(finalname);
                                                System.IO.File.Move(filestr, finalname);
                                                nextracted++;
                                                if (!string.IsNullOrWhiteSpace(out_str))
                                                    GHApp.MaybeWriteGHLog("ValidateSaveFile Message: " + out_str);
                                            }
                                            else
                                            {
                                                await ShowMessagePopupAsync("Invalid Save Game in Zip", "Saved game \'" + filestr + "\' is invalid: " + out_str, "OK");
                                            }
                                        }
                                    }
                                }
                                Directory.Delete(tempdirpath, true);
                                Directory.Delete(temp2dirpath, true);
                                if (extractedfiles.Length == 0)
                                    await ShowMessagePopupAsync("No Files in Zip", "There are no files in \'" + ziptargetfilename + "\'.", "OK");
                                else if (nextracted > 0)
                                    await ShowMessagePopupAsync("Games Saved from Zip", "Saved games from \'" + ziptargetfilename + "\' have been saved to the save directory as non-scoring imported saved games.", "OK");
                                else
                                    await ShowMessagePopupAsync("No Games Saved in Zip", "No saved games from \'" + ziptargetfilename + "\' were saved to the save directory.", "OK");
                            }
                            else
                            {
                                string out_str = "";
                                if (GHApp.GnollHackService.ValidateSaveFile(file.FullPath, out out_str))
                                {
                                    string targetfilename = file.FileName + ".i";
                                    string savedirpath = Path.Combine(gnhpath, GHConstants.SaveDirectory);
                                    AppUtils.CheckCreateDirectory(savedirpath);

                                    string fulltargetpath = Path.Combine(savedirpath, targetfilename);
                                    if (System.IO.File.Exists(fulltargetpath))
                                        System.IO.File.Delete(fulltargetpath);
                                    await Task.Run(() =>
                                    {
                                        using (Stream t = System.IO.File.Open(fulltargetpath, FileMode.Create))
                                        {
                                            s.CopyTo(t);
                                        }
                                    });
                                    await ShowMessagePopupAsync("Game Saved", "Saved game \'" + file.FileName + "\' has been saved to the save directory as a non-scoring imported saved game.", "OK");
                                    if (!string.IsNullOrWhiteSpace(out_str) && GHApp.DebugLogMessages)
                                        await ShowMessagePopupAsync("ValidateSaveFile Message", out_str, "OK");
                                }
                                else
                                {
                                    await ShowMessagePopupAsync("Invalid Saved Game", "Saved game \'" + file.FullPath + "\' is invalid: " + out_str, "OK");
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Error", "An error occurred while trying to import a saved game: " + ex.Message, "OK");
            }
            ImportExportGrid.IsEnabled = true;
        }

        private async void btnExportReplays_Clicked(object sender, EventArgs e)
        {
            try
            {
                await RunFileOperationAsync(ExportReplaysAsync);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task ExportReplaysAsync()
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);
            string archive_file = "";
            try
            {
                archive_file = await Task.Run(() => AppUtils.CreateReplayZipArchive());
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Archive Creation Failure", "GnollHack failed to create a replay archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            try
            {
                if (archive_file != "")
                    await AppUtils.ShareFile(this, archive_file, "GnollHack Replays");
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Share File Failure", "GnollHack failed to share a replay archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            ImportExportGrid.IsEnabled = true;

        }

        private async void btnImportReplays_Clicked(object sender, EventArgs e)
        {
            try
            {
                await RunFileOperationAsync(ImportReplaysAsync);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task ImportReplaysAsync()
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);
            try
            {
                FileResult file = await FilePicker.PickAsync();

                if (file != null)
                {
                    using (Stream s = await AppUtils.OpenPickedFileAsync(file))
                    {
                        if (s != null)
                        {
                            string gnhpath = GHApp.GHPath;
                            if (file.FileName.EndsWith(GHConstants.ReplaySharedZipFileNameSuffix, StringComparison.OrdinalIgnoreCase))
                            {
                                string savedirpath = Path.Combine(gnhpath, GHConstants.ReplayDirectory);
                                AppUtils.CheckCreateDirectory(savedirpath);

                                string tempdirpath = Path.Combine(gnhpath, GHConstants.ReplayDirectory, GHConstants.UnzipTempSubDirectory);
                                if (Directory.Exists(tempdirpath))
                                    Directory.Delete(tempdirpath, true);
                                AppUtils.CheckCreateDirectory(tempdirpath);

                                string temp2dirpath = Path.Combine(gnhpath, GHConstants.ReplayDirectory, GHConstants.UnzipZipSubDirectory);
                                if (Directory.Exists(temp2dirpath))
                                    Directory.Delete(temp2dirpath, true);
                                AppUtils.CheckCreateDirectory(temp2dirpath);

                                string ziptargetfilename = file.FileName;
                                string fulltargetpath = Path.Combine(tempdirpath, ziptargetfilename);
                                string fulltargetpath2 = Path.Combine(savedirpath, ziptargetfilename);
                                if (System.IO.File.Exists(fulltargetpath2))
                                    System.IO.File.Delete(fulltargetpath2);

                                await Task.Run(() =>
                                {
                                    using (Stream t = System.IO.File.Open(fulltargetpath, FileMode.Create))
                                    {
                                        s.CopyTo(t);
                                    }
                                    using (ZipArchive ziparch = ZipFile.OpenRead(fulltargetpath))
                                    {
                                        ziparch.ExtractToDirectory(temp2dirpath);
                                    }
                                });
                                int nextracted = 0;
                                int ntotalfiles = 0;
                                int ninvalid = 0;
                                string[] extractedfiles = Directory.GetFiles(temp2dirpath);
                                if (extractedfiles != null)
                                {
                                    foreach (string filestr in extractedfiles)
                                    {
                                        if (System.IO.File.Exists(filestr))
                                        {
                                            FileInfo fileInfo = new FileInfo(filestr);
                                            if (fileInfo != null && fileInfo.Name != null && fileInfo.Name.StartsWith(GHConstants.ReplayFileNamePrefix))
                                            {
                                                if (GHApp.ValidateReplayFile(filestr, out string out_str))
                                                {
                                                    string finalname = Path.Combine(savedirpath, fileInfo.Name);
                                                    if (System.IO.File.Exists(finalname))
                                                        System.IO.File.Delete(finalname);
                                                    System.IO.File.Move(filestr, finalname);
                                                    nextracted++;
                                                    ntotalfiles++;

                                                    bool isGZip = fileInfo.Name.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileInfo.Name.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                                                    bool isNormalZip = fileInfo.Name.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileInfo.Name.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                                                    bool isZip = isGZip || isNormalZip;
                                                    string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                                                    int len = fileInfo.Name.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                                    if (len > 0)
                                                    {
                                                        string middleStr = fileInfo.Name.Substring(GHConstants.ReplayFileNamePrefix.Length, len);
                                                        foreach (string contstr in extractedfiles)
                                                        {
                                                            if (System.IO.File.Exists(contstr))
                                                            {
                                                                FileInfo contFileInfo = new FileInfo(contstr);
                                                                if (contFileInfo != null && contFileInfo.Name != null && contFileInfo.Name.StartsWith(GHConstants.ReplayContinuationFileNamePrefix))
                                                                {
                                                                    int contLen = contFileInfo.Name.Length - GHConstants.ReplayContinuationFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                                                                    if (contLen >= len && contFileInfo.Name.Substring(GHConstants.ReplayContinuationFileNamePrefix.Length, len) == middleStr)
                                                                    {
                                                                        string contfinalname = Path.Combine(savedirpath, contFileInfo.Name);
                                                                        if (System.IO.File.Exists(contfinalname))
                                                                            System.IO.File.Delete(contfinalname);
                                                                        System.IO.File.Move(contstr, contfinalname);
                                                                        ntotalfiles++;
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                                else
                                                {
                                                    GHApp.MaybeWriteGHLog(out_str);
                                                    ninvalid++;
                                                }
                                            }
                                        }
                                    }
                                }
                                Directory.Delete(tempdirpath, true);
                                Directory.Delete(temp2dirpath, true);
                                if (extractedfiles.Length == 0)
                                    await ShowMessagePopupAsync("No Files in Zip", "There are no files in \'" + ziptargetfilename + "\'.", "OK");
                                else if (nextracted > 0)
                                    await ShowMessagePopupAsync("Replays Saved from Zip", nextracted + " replay " + (nextracted == 1 ? "" : "s") + " (" + ntotalfiles + " file" + (ntotalfiles == 1 ? "" : "s") + ") from \'" + ziptargetfilename + "\' have been saved to the replay directory." + (ninvalid > 0 ? " (" + ninvalid + " were invalid.)" : ""), "OK");
                                else
                                    await ShowMessagePopupAsync("No Replays Saved from Zip", "No replays from \'" + ziptargetfilename + "\' were saved to the replay directory." + (ninvalid > 0 ? " (" + ninvalid + " were invalid.)" : ""), "OK");
                            }
                            else
                            {
                                await ShowMessagePopupAsync("Shared Zip File Not Recognized", file.FileName + " is not recognized as a shared replay zip file. Its file name must end with " + GHConstants.ReplaySharedZipFileNameSuffix + ".", "OK");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Error", "An error occurred while trying to import a replay: " + ex.Message, "OK");
            }
            ImportExportGrid.IsEnabled = true;
        }

        private async void btnExportDumplogs_Clicked(object sender, EventArgs e)
        {
            try
            {
                await RunFileOperationAsync(ExportDumplogsAsync);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task ExportDumplogsAsync()
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);
            string archive_file = "";
            try
            {
                archive_file = await Task.Run(() => AppUtils.CreateDumplogZipArchive());
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Archive Creation Failure", "GnollHack failed to create a dumplog archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            try
            {
                if (archive_file != "")
                    await AppUtils.ShareFile(this, archive_file, "GnollHack Dumplogs");
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Share File Failure", "GnollHack failed to share a dumplog archive: " + ex.Message, "OK");
                ImportExportGrid.IsEnabled = true;
                return;
            }
            ImportExportGrid.IsEnabled = true;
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
            ImportExportGrid.IsEnabled = false;
            _backPressed = true;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            await GHApp.PopModalPageAsync();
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
                        else if (ImportExportGrid.IsEnabled && !_fileOperationInProgress)
                            await ClosePageAsync(true);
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


        // Set while an export or import runs; its zip work happens off the UI thread, so back and Escape must wait
        private bool _fileOperationInProgress = false;

        private async Task RunFileOperationAsync(Func<Task> operation)
        {
            if (_fileOperationInProgress)
                return;
            _fileOperationInProgress = true;
            try
            {
                await operation();
            }
            finally
            {
                _fileOperationInProgress = false;
            }
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed && !_fileOperationInProgress)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            ImportExportGrid.IsEnabled = !_fileOperationInProgress;
            _gamepadNavigator.Attach();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
        }
        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}


        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;

                lblHeader.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
            }
        }

        private async void btnDeleteSavedGames_Clicked(object sender, EventArgs e)
        {
            try
            {
                ImportExportGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Saved Games?", "Are you sure to delete all saved games?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearSavedGames();
                    btnDeleteSavedGames.Text = "Done";
                    btnDeleteSavedGames.TextColor = GHColors.Red;
                }
                ImportExportGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async void btnDeleteReplays_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteReplays_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteReplays_ClickedAsync(object sender, EventArgs e)
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            bool didDelete = false;
            bool wasSuccess = true;

            string directory1 = Path.Combine(GHApp.GHPath, GHConstants.ReplayDirectory);
            string directory2 = Path.Combine(GHApp.GHPath, GHConstants.ReplayDownloadFromCloudDirectory);
            int nofiles1 = 0;
            int nofiles_main = 0;
            int nofiles_cont = 0;
            //int nofiles_shared = 0;
            int nofiles_other = 0;
            if (Directory.Exists(directory1))
            {
                string[] files1 = Directory.GetFiles(directory1);
                if (files1 != null)
                {
                    nofiles1 = files1.Length;
                    foreach (string file in files1)
                    {
                        if (!string.IsNullOrWhiteSpace(file))
                        {
                            FileInfo fileInfo = new FileInfo(file);
                            if (fileInfo != null && !string.IsNullOrWhiteSpace(fileInfo.Name))
                            {
                                if (fileInfo.Name.StartsWith(GHConstants.ReplayFileNamePrefix))
                                    nofiles_main++;
                                else if (fileInfo.Name.StartsWith(GHConstants.ReplayContinuationFileNamePrefix))
                                    nofiles_cont++;
                                //else if (fileInfo.Name.StartsWith(GHConstants.ReplaySharedZipFileNamePrefix))
                                //    nofiles_shared++;
                                else
                                    nofiles_other++;
                            }
                        }
                    }
                }
            }

            if (nofiles1 == 0)
            {
                await ShowMessagePopupAsync("No Local Replays to Delete", "There are no files in the " + GHConstants.ReplayDirectory + " directory.", "OK");
            }
            else
            {
                bool answer = await ShowMessagePopupAsync("Delete All Local Replays?", "Are you sure to delete all files ("
                    + nofiles1 + ": " + nofiles_main + " main, " + nofiles_cont + " continuation, "/* + nofiles_shared + " shared, "*/ + nofiles_other + " other) in the "
                    + GHConstants.ReplayDirectory + " directory?", "Yes", "No");
                if (answer)
                {
                    try
                    {
                        string datadir = Path.Combine(GHApp.GHPath, GHConstants.ReplayDirectory);
                        if (Directory.Exists(datadir))
                            Directory.Delete(datadir, true);
                        didDelete = true;
                    }
                    catch (Exception ex)
                    {
                        wasSuccess = false;
                        await ShowMessagePopupAsync("Deletion Failed", "GnollHack failed to delete the files in " + GHConstants.ReplayDirectory + ": " + ex.Message, "OK");
                    }
                }
            }

            if(Directory.Exists(directory2))
            {
                bool answer = await ShowMessagePopupAsync("Delete All Downloaded Replays?", "Are you sure to delete all downloaded replays in the "
                    + GHConstants.ReplayDownloadFromCloudDirectory + " directory?", "Yes", "No");
                if (answer)
                {
                    try
                    {
                        string datadir = Path.Combine(GHApp.GHPath, GHConstants.ReplayDownloadFromCloudDirectory);
                        if (Directory.Exists(datadir))
                            Directory.Delete(datadir, true);
                        didDelete = true;
                    }
                    catch (Exception ex)
                    {
                        wasSuccess = false;
                        await ShowMessagePopupAsync("Deletion Failed", "GnollHack failed to delete the files in " + GHConstants.ReplayDownloadFromCloudDirectory + ": " + ex.Message, "OK");
                    }
                }
            }

            if (didDelete && wasSuccess)
            {
                btnDeleteReplays.Text = "Done";
                btnDeleteReplays.TextColor = GHColors.Red;
            }
            else if (!wasSuccess)
            {
                btnDeleteReplays.Text = "Failed";
                btnDeleteReplays.TextColor = GHColors.Red;
            }
            ImportExportGrid.IsEnabled = true;
        }

        private async void btnDeleteDumplogs_Clicked(object sender, EventArgs e)
        {
            try
            {
                ImportExportGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Dumplogs?", "Are you sure to delete all dumplogs?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearDumplogs();
                    btnDeleteDumplogs.Text = "Done";
                    btnDeleteDumplogs.TextColor = GHColors.Red;
                }
                ImportExportGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async void btnDeleteSnapshots_Clicked(object sender, EventArgs e)
        {
            try
            {
                ImportExportGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Snapshots?", "Are you sure to delete all snapshots?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearSnapshots();
                    btnDeleteSnapshots.Text = "Done";
                    btnDeleteSnapshots.TextColor = GHColors.Red;
                }
                ImportExportGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async void btnClearPendingTasks_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnClearPendingTasks_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task btnClearPendingTasks_ClickedAsync(object sender, EventArgs e)
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string directory1 = Path.Combine(GHApp.GHPath, GHConstants.ForumPostQueueDirectory);
            string directory2 = Path.Combine(GHApp.GHPath, GHConstants.XlogPostQueueDirectory);
            string directory3 = Path.Combine(GHApp.GHPath, GHConstants.BonesPostQueueDirectory);
            string directory4 = Path.Combine(GHApp.GHPath, GHConstants.ReplayPostQueueDirectory);
            string directory5 = Path.Combine(GHApp.GHPath, GHConstants.GeneralTaskQueueDirectory);
            int nofiles1 = 0;
            int nofiles2 = 0;
            int nofiles3 = 0;
            int nofiles4 = 0;
            int nofiles5 = 0;
            if (Directory.Exists(directory1))
            {
                string[] files1 = Directory.GetFiles(directory1);
                if (files1 != null)
                {
                    nofiles1 = files1.Length;
                }
            }
            if (Directory.Exists(directory2))
            {
                string[] files2 = Directory.GetFiles(directory2);
                if (files2 != null)
                {
                    nofiles2 = files2.Length;
                }
            }
            if (Directory.Exists(directory3))
            {
                string[] files3 = Directory.GetFiles(directory3);
                if (files3 != null)
                {
                    nofiles3 = files3.Length;
                }
            }
            if (Directory.Exists(directory4))
            {
                string[] files4 = Directory.GetFiles(directory4);
                if (files4 != null)
                {
                    nofiles4 = files4.Length;
                }
            }
            if (Directory.Exists(directory5))
            {
                string[] files5 = Directory.GetFiles(directory5);
                if (files5 != null)
                {
                    nofiles5 = files5.Length;
                }
            }
            int totalfiles = nofiles1 + nofiles2 + nofiles3 + nofiles4 + nofiles5;

            bool answer = await ShowMessagePopupAsync("Clear Pending Tasks?", "Are you sure to delete all pending tasks on disk (" + totalfiles + " file" + (totalfiles == 1 ? "" : "s") + ")?", "Yes", "No");
            if (answer)
            {
                try
                {
                    if (Directory.Exists(directory1))
                        Directory.Delete(directory1, true);

                    if (Directory.Exists(directory2))
                        Directory.Delete(directory2, true);

                    if (Directory.Exists(directory3))
                        Directory.Delete(directory3, true);

                    if (Directory.Exists(directory4))
                        Directory.Delete(directory4, true);

                    if (Directory.Exists(directory5))
                        Directory.Delete(directory5, true);

                    btnClearPendingTasks.Text = "Done";
                    btnClearPendingTasks.TextColor = GHColors.Red;
                }
                catch
                {
                    btnClearPendingTasks.Text = "Failed";
                    btnClearPendingTasks.TextColor = GHColors.Red;
                }                
            }
            ImportExportGrid.IsEnabled = true;
        }

        private async void btnConvertSavedGames_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnConvertSavedGames_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ImportExportGrid.IsEnabled = true;
            }
        }

        private async Task btnConvertSavedGames_ClickedAsync(object sender, EventArgs e)
        {
            ImportExportGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            int conversionsFound = 0;
            int conversionsRequested = 0;
            int conversionsDone = 0;
            string saveDir = Path.Combine(GHApp.GHPath, GHConstants.SaveDirectory);
            if (Directory.Exists(saveDir))
            {
                string[] files = Directory.GetFiles(saveDir);
                if(files != null && files.Length > 0)
                {
                    foreach (string file in files)
                    {
                        FileInfo fileInfo = new FileInfo(file);
                        if (!fileInfo.Exists)
                            continue;
                        if(fileInfo.Extension != ".bup")
                            continue;
                        
                        string fileNameWithoutExtension = fileInfo.Name.Substring(0, fileInfo.Name.Length - fileInfo.Extension?.Length ?? 0);
                        /* file is an existing backup file */
                        bool importedFound = false;
                        bool errorFound = false;
                        bool saveFound = false;
                        foreach(string file2 in files)
                        {
                            FileInfo fileInfo2 = new FileInfo(file2);
                            if (!fileInfo2.Exists) 
                                continue;
                            if (fileInfo2.Extension == ".bup")
                                continue;

                            string fileName2WithoutExtension = fileInfo2.Name.Substring(0, fileInfo2.Name.Length - fileInfo2.Extension?.Length ?? 0);
                            if (fileName2WithoutExtension != fileNameWithoutExtension)
                                continue;

                            if (fileInfo2.Extension == ".i")
                                importedFound = true;
                            else if (fileInfo2.Extension == ".e")
                                errorFound = true;
                            else if (string.IsNullOrEmpty(fileInfo2.Extension))
                                saveFound = true;
                        }

                        if (importedFound || saveFound)
                            continue;
                        else
                        {
                            conversionsFound++;
                            bool answer = await ShowMessagePopupAsync("Convert Backup into Imported?", "A backup for saved game \'" + fileNameWithoutExtension + "' has been found. Convert it into a non-scoring imported saved game?" 
                                + (errorFound ? " This will delete the existing error save file." : ""), "Yes", "No");
                            if(answer)
                            {
                                conversionsRequested++;
                                bool conversionSuccessful = false;
                                try
                                {
                                    string backuppath = fileInfo.FullName;
                                    string savepath = Path.Combine(saveDir, fileNameWithoutExtension) + ".i";
                                    if(System.IO.File.Exists(savepath))
                                    {
                                        /* Should not happen */
                                        System.IO.File.Delete(savepath);
                                    }
                                    System.IO.File.Move(backuppath, savepath);
                                    conversionsDone++;
                                    conversionSuccessful = true;
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine(ex.Message);
                                }

                                if(conversionSuccessful)
                                {
                                    try
                                    {
                                        if (errorFound)
                                        {
                                            string errorpath = Path.Combine(saveDir, fileNameWithoutExtension + ".e");
                                            if (System.IO.File.Exists(errorpath))
                                                System.IO.File.Delete(errorpath);
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine(ex.Message);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            if(conversionsFound == 0)
            {
                await ShowMessagePopupAsync("No Convertible Backups", "No backup saved games that are convertible to imported saved games were found.", "OK");
            }
            else
            {
                if(conversionsRequested > 0)
                {
                    if(conversionsDone == 0)
                    {
                        if(conversionsRequested == 1)
                            await ShowMessagePopupAsync("No Backups Converted", "The requested backup saved game was not converted to an imported saved game.", "OK");
                        else
                            await ShowMessagePopupAsync("No Backups Converted", "None of the requested " + conversionsRequested + " backup saved games were converted to imported saved games.", "OK");
                    }
                    else
                        await ShowMessagePopupAsync("Backups Converted", (conversionsDone == conversionsRequested ? "The requested " :  conversionsDone + " of the requested ") + conversionsRequested + " backup saved game" + (conversionsRequested == 1 ? " was" : "s were") + " converted to " + (conversionsRequested == 1 ? "an imported saved game" : "imported saved games") + ".", "OK");
                }
            }
            ImportExportGrid.IsEnabled = true;
        }

        /* Gamepad focus: the buttons in layout order, Close last; B closes the page as Escape does */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButtons(ImportExportGrid);
            main.ScrollView = ImportExportScrollView;
            main.SetInitialFocus(btnExportSavedGames);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };
            main.FocusInitial();
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            return _gamepadNavigator.HandleButton(e);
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
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }
}


