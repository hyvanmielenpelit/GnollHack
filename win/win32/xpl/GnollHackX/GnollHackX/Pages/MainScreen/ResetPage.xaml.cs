using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GnollHackX.Performance;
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
using GnollHackX.Controls;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class ResetPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        private MainPage _mainPage;
        public ResetPage(MainPage mainPage)
        {
            _mainPage = mainPage;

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
                lblHeader.TextColor = GHColors.White;
            }
#if !DEBUG
            btnDownloadTestFiles.IsVisible = false;
            btnImportTestFiles.IsVisible = false;
#endif
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
            });
        }

        private async void btnDeleteFiles_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteFiles_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteFiles_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete GnollHack Core Files?", "Are you sure to delete GnollHack core files?", "Yes", "No");
            if (answer)
            {
                AppUtils.ClearCoreFiles();
                await GHApp.GnollHackService.InitializeGnollHack();
                btnDeleteFiles.Text = "Done";
                btnDeleteFiles.TextColor = GHColors.Red;
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeleteSavedGames_Clicked(object sender, EventArgs e)
        {
            try
            {
                ResetGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Saved Games?", "Are you sure to delete all saved games?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearSavedGames();
                    btnDeleteSavedGames.Text = "Done";
                    btnDeleteSavedGames.TextColor = GHColors.Red;
                }
                ResetGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async void btnDeleteDumplogs_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteDumplogs_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteDumplogs_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete Top Scores?", "Are you sure to delete all top scores and associated dumplogs?", "Yes", "No");
            if (answer)
            {
                AppUtils.ClearTopScores();
                AppUtils.ClearDumplogs();
                btnDeleteDumplogs.Text = "Done";
                btnDeleteDumplogs.TextColor = GHColors.Red;
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeleteBones_Clicked(object sender, EventArgs e)
        {
            try
            {
                ResetGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Bones Files?", "Are you sure to delete all bones files?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearBones();
                    btnDeleteBones.Text = "Done";
                    btnDeleteBones.TextColor = GHColors.Red;
                }
                ResetGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async void btnDeleteAllMainFiles_Clicked(object sender, EventArgs e)
        {
            try
            {
                ResetGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete All Main Files?", "Are you sure to delete all files in the main directory?", "Yes", "No");
                if (answer)
                {
                    AppUtils.ClearAllFilesInMainDirectory();
                    btnDeleteAllMainFiles.Text = "Done";
                    btnDeleteAllMainFiles.TextColor = GHColors.Red;
                }
                ResetGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async void btnDeleteDownloads_Clicked(object sender, EventArgs e)
        {
            try
            {
                ResetGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                bool answer = await ShowMessagePopupAsync("Delete Downloaded Files?", "Are you sure to delete all downloaded files on restart?", "Yes", "No");
                if (answer)
                {
                    Preferences.Set("ResetExternalFiles", true);
                    btnDeleteDownloads.Text = "Deletion on restart";
                    btnDeleteDownloads.TextColor = GHColors.Red;
                }
                ResetGrid.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async void btnDeletePreferences_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeletePreferences_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeletePreferences_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete App Preferences?", "Are you sure to delete all app preference settings?", "Yes", "No");
            if (answer)
            {
                bool has_resetatstart = Preferences.ContainsKey("ResetAtStart");
                bool resetatstart = Preferences.Get("ResetAtStart", true);
                bool has_resetbanks = Preferences.ContainsKey("ResetExternalFiles");
                bool resetbanks = Preferences.Get("ResetExternalFiles", false);
                bool has_verid = Preferences.ContainsKey("VersionId");
                string verid = Preferences.Get("VersionId", "");
                bool has_vernum = Preferences.ContainsKey("VersionNumber");
                ulong vernum = (ulong)Preferences.Get("VersionNumber", 0L);

                Dictionary<string, string> saveverdict = new Dictionary<string, string>();
                Dictionary<string, DateTime> savetimedict = new Dictionary<string, DateTime>();
                foreach (SecretsFile sf in GHApp.CurrentSettings.files)
                {
                    bool has_vbv = Preferences.ContainsKey("Verify_" + sf.id + "_Version");
                    string vbv = Preferences.Get("Verify_" + sf.id + "_Version", "");
                    if (has_vbv)
                        saveverdict.Add("Verify_" + sf.id + "_Version", vbv);
                    bool has_vblwt = Preferences.ContainsKey("Verify_" + sf.id + "_LastWriteTime");
                    DateTime vblwt = Preferences.Get("Verify_" + sf.id + "_LastWriteTime", DateTime.MinValue);
                    if (has_vblwt)
                        savetimedict.Add("Verify_" + sf.id + "_LastWriteTime", vblwt);
                }

                Preferences.Clear();

                /* Credentials are in the platform secure store rather than in Preferences,
                   so clearing the preferences alone would leave the password behind. */
                GHSecureStore.RemoveAll();
                GHApp.XlogUserName = "";
                GHApp.XlogPassword = "";
                GHApp.CustomCloudStorageConnectionString = "";
                GHApp.OverseerTermsAcceptedVersion = "";
#if DEBUG
                GHApp.LocalOverseerUserName = null;
                GHApp.LocalOverseerPassword = null;
#endif
                GHApp.SetXlogUserNameVerified(false, null, null);

                /* The controller settings are read from the preferences only at startup, and the Settings page
                   saves what it shows, so they are reloaded here, now at their defaults */
                GHApp.LoadGamepadSettings();

                Preferences.Set("FullVersion", GHApp.FullVersionMode);
                if (has_resetatstart)
                    Preferences.Set("ResetAtStart", resetatstart);
                if (has_resetbanks)
                    Preferences.Set("ResetExternalFiles", resetbanks);

                KeyValuePair<string, string>[] arr = saveverdict.ToArray<KeyValuePair<string, string>>();
                foreach (KeyValuePair<string, string> kvp in arr)
                {
                    Preferences.Set(kvp.Key, kvp.Value);

                }
                KeyValuePair<string, DateTime>[] arr2 = savetimedict.ToArray<KeyValuePair<string, DateTime>>();
                foreach (KeyValuePair<string, DateTime> kvp2 in arr2)
                {
                    Preferences.Set(kvp2.Key, kvp2.Value);

                }
                if (has_verid)
                    Preferences.Set("VersionId", verid);
                if (has_vernum)
                    Preferences.Set("VersionNumber", (long)vernum);

                btnDeletePreferences.Text = "Done";
                btnDeletePreferences.TextColor = GHColors.Red;
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeleteUserData_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteUserData_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteUserData_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete All User Data?", "Are you sure to delete all files in the " + GHConstants.UserDataDirectory + " directory?", "Yes", "No");
            if (answer)
            {
                try
                {
                    GHApp.DeleteUserData();
                    GHApp.ClearAchievementsFromMemory();

                    string datadir = Path.Combine(GHApp.GHPath, GHConstants.UserDataDirectory);
                    if (Directory.Exists(datadir))
                        Directory.Delete(datadir, true);

                    btnDeleteUserData.Text = "Done";
                    btnDeleteUserData.TextColor = GHColors.Red;
                }
                catch
                {
                    btnDeleteUserData.Text = "Failed";
                    btnDeleteUserData.TextColor = GHColors.Red;
                }
            }
            ResetGrid.IsEnabled = true;
        }

        private async void Button_Clicked(object sender, EventArgs e)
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
                        else if (ResetGrid.IsEnabled)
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

        private async Task ClosePageAsync(bool playClickedSound)
        {
            ResetGrid.IsEnabled = false;
            _backPressed = true;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            _mainPage?.StartCarouselViewAndEnableButtons();
            await GHApp.PopModalPageAsync();
        }


        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            ResetGrid.IsEnabled = true;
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


        CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();

        private async void btnDownloadTestFiles_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDownloadTestFiles_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDownloadTestFiles_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
#if DEBUG
            string url = "https://download.gnollhack.com/test-files/test-files2.zip";
            string target_path = GHApp.GHPath;
            string target_file = Path.Combine(target_path, "test-files2.zip");
            bool trouble = false;
            bool cancelled = false;
            using (var client = new HttpClientDownloadWithProgress(url, target_file, _cancellationTokenSource))
            {
                client.ProgressChanged += (totalFileSize, totalBytesDownloaded, progressPercentage) => {
                    //Do nothing currently
                };

                try
                {
                    await client.StartDownload();
                }
                catch (OperationCanceledException)
                {
                    /* Download was cancelled */
                    cancelled = true; ;
                }
                catch (Exception ex)
                {
                    if (!_cancellationTokenSource.Token.IsCancellationRequested)
                    {
                        await ShowMessagePopupAsync("Download Error", "A download error occurred: " + ex.Message, "OK");
                        trouble = true;
                    }
                }

                try
                {
                    if (File.Exists(target_file))
                    {
                        if (_cancellationTokenSource.Token.IsCancellationRequested)
                            File.Delete(target_file);
                        else
                            System.IO.Compression.ZipFile.ExtractToDirectory(target_file, target_path);
                    }
                }
                catch (Exception ex)
                {
                    await ShowMessagePopupAsync("File Process Error", "A file processing error occurred: " + ex.Message, "OK");
                    trouble = true;
                }

                if (trouble)
                {
                    btnDownloadTestFiles.Text = "Error";
                    btnDownloadTestFiles.TextColor = GHColors.Red;
                }
                else if (cancelled)
                {
                    btnDownloadTestFiles.Text = "Cancelled";
                    btnDownloadTestFiles.TextColor = GHColors.Red;
                }
                else
                {
                    btnDownloadTestFiles.Text = "Done";
                    btnDownloadTestFiles.TextColor = GHColors.Red;
                }
            }
#else
            await ShowMessagePopupAsync("Command Unavailable", "This command is unavailable in Release mode.", "OK");
#endif
            ResetGrid.IsEnabled = true;
        }

        public async Task<PermissionStatus> CheckAndRequestWritePermission()
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageWrite>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await ShowMessagePopupAsync("Permission Needed", "GnollHack needs the file write permission to create a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageWrite>())
            {
                await ShowMessagePopupAsync("Permission Needed", "GnollHack needs the file write permission to create a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageWrite>();

            return status;
#endif
        }

        public async Task<PermissionStatus> CheckAndRequestReadPermission()
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageRead>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await ShowMessagePopupAsync("Permission Needed", "GnollHack needs the file read permission to work with a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageRead>())
            {
                await ShowMessagePopupAsync("Permission Needed", "GnollHack needs the file read permission to work with a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageRead>();

            return status;
#endif
        }

        private async void btnImportTestFiles_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnImportTestFiles_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnImportTestFiles_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
#if DEBUG
            await CheckAndRequestWritePermission();
            await CheckAndRequestReadPermission();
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
                            if (file.FileName.EndsWith(GHConstants.GenericZipFileNameSuffix, StringComparison.OrdinalIgnoreCase))
                            {
                                string tempdirpath = Path.Combine(gnhpath, GHConstants.TempDirectory);
                                if (Directory.Exists(tempdirpath))
                                    Directory.Delete(tempdirpath, true);
                                AppUtils.CheckCreateDirectory(tempdirpath);

                                string temp2dirpath = Path.Combine(gnhpath, GHConstants.ZipDirectory);
                                if (Directory.Exists(temp2dirpath))
                                    Directory.Delete(temp2dirpath, true);
                                AppUtils.CheckCreateDirectory(temp2dirpath);

                                string ziptargetfilename = file.FileName;
                                string fulltargetpath = Path.Combine(tempdirpath, ziptargetfilename);

                                using (Stream t = System.IO.File.Open(fulltargetpath, FileMode.Create))
                                {
                                    s.CopyTo(t);
                                }
                                using (ZipArchive ziparch = ZipFile.OpenRead(fulltargetpath))
                                {
                                    ziparch.ExtractToDirectory(temp2dirpath);
                                }
                                int nextracted = 0;
                                string[] extractedfiles = Directory.GetFiles(temp2dirpath);
                                if (extractedfiles != null)
                                {
                                    foreach (string filestr in extractedfiles)
                                    {
                                        if (System.IO.File.Exists(filestr))
                                        {
                                            FileInfo fileInfo = new FileInfo(filestr);
                                            string finalname = Path.Combine(gnhpath, fileInfo.Name);
                                            if (System.IO.File.Exists(finalname))
                                                System.IO.File.Delete(finalname);
                                            System.IO.File.Move(filestr, finalname);
                                            nextracted++;
                                        }
                                    }
                                }

                                string[] extracteddirs = Directory.GetDirectories(temp2dirpath);
                                if (extracteddirs != null)
                                {
                                    foreach (string dirstr in extracteddirs)
                                    {
                                        if(System.IO.Directory.Exists(dirstr))
                                        {
                                            DirectoryInfo dirInfo = new DirectoryInfo(dirstr);
                                            string targetdirname = dirInfo.Name;
                                            string targetdirpath = Path.Combine(gnhpath, targetdirname);
                                            if (!Directory.Exists(targetdirpath))
                                                AppUtils.CheckCreateDirectory(targetdirpath);
                                            string sourcedirpath = Path.Combine(temp2dirpath, targetdirname);
                                            if (sourcedirpath == targetdirpath)
                                                continue;

                                            extractedfiles = Directory.GetFiles(sourcedirpath);
                                            foreach (string filestr in extractedfiles)
                                            {
                                                if (System.IO.File.Exists(filestr))
                                                {
                                                    FileInfo fileInfo = new FileInfo(filestr);
                                                    string finalname = Path.Combine(targetdirpath, fileInfo.Name);
                                                    if (System.IO.File.Exists(finalname))
                                                        System.IO.File.Delete(finalname);
                                                    System.IO.File.Move(filestr, finalname);
                                                    nextracted++;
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
                                    await ShowMessagePopupAsync("Files from Zip", nextracted + " file" + (nextracted != 1 ? "s" : "") + " from \'" + ziptargetfilename + "\' have been saved to the GnollHack directory.", "OK");
                                else
                                    await ShowMessagePopupAsync("No Files in Zip", "No files from \'" + ziptargetfilename + "\' were saved to the GnollHack directory.", "OK");
                            }
                            else
                            {
                                string targetfilename = file.FileName;
                                string fulltargetpath = Path.Combine(gnhpath, targetfilename);
                                if (System.IO.File.Exists(fulltargetpath))
                                    System.IO.File.Delete(fulltargetpath);
                                using (Stream t = System.IO.File.Open(fulltargetpath, FileMode.Create))
                                {
                                    s.CopyTo(t);
                                }
                                await ShowMessagePopupAsync("File Saved", "File \'" + file.FileName + "\' has been saved to the GnollHack directory.", "OK");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                await ShowMessagePopupAsync("Error", "An error occurred while trying to import files: " + ex.Message, "OK");
            }
#else
            await ShowMessagePopupAsync("Command Unavailable", "This command is unavailable in Release mode.", "OK");
#endif
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeletePostQueues_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeletePostQueues_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeletePostQueues_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string directory1 = Path.Combine(GHApp.GHPath, GHConstants.ForumPostQueueDirectory);
            string directory2 = Path.Combine(GHApp.GHPath, GHConstants.XlogPostQueueDirectory);
            string directory3 = Path.Combine(GHApp.GHPath, GHConstants.BonesPostQueueDirectory);
            string directory4 = Path.Combine(GHApp.GHPath, GHConstants.ReplayPostQueueDirectory);
            int nofiles1 = 0;
            int nofiles2 = 0;
            int nofiles3 = 0;
            int nofiles4 = 0;
            if (Directory.Exists(directory1))
            {
                string[] files1 = Directory.GetFiles(directory1);
                if( files1 != null )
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

            bool answer = await ShowMessagePopupAsync("Clear All Post Queues?", 
                "Are you sure to delete all files in the " + 
                GHConstants.ForumPostQueueDirectory + " (" + nofiles1 + " file" + (nofiles1 == 1 ? "" : "s" ) + "), " +
                GHConstants.XlogPostQueueDirectory + " (" + nofiles2 + " file" + (nofiles2 == 1 ? "" : "s") + "), " +
                GHConstants.BonesPostQueueDirectory + " (" + nofiles3 +  " file" + (nofiles3 == 1 ? "" : "s" ) + ") and " +
                GHConstants.ReplayPostQueueDirectory + " (" + nofiles4 + " file" + (nofiles4 == 1 ? "" : "s") + ") directories?",
                "Yes", "No");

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

                    btnDeletePostQueues.Text = "Done";
                    btnDeletePostQueues.TextColor = GHColors.Red;
                }
                catch
                {
                    btnDeletePostQueues.Text = "Failed";
                    btnDeletePostQueues.TextColor = GHColors.Red;
                }
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeleteAppLog_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteAppLog_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteAppLog_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete App Log?", "Are you sure to delete all files in the " + GHConstants.AppLogDirectory + " directory?", "Yes", "No");
            if (answer)
            {
                try
                {
                    string datadir = Path.Combine(GHApp.GHPath, GHConstants.AppLogDirectory);
                    if (Directory.Exists(datadir))
                        Directory.Delete(datadir, true);

                    btnDeleteAppLog.Text = "Done";
                    btnDeleteAppLog.TextColor = GHColors.Red;
                }
                catch
                {
                    btnDeleteAppLog.Text = "Failed";
                    btnDeleteAppLog.TextColor = GHColors.Red;
                }
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeletePerformanceData_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeletePerformanceData_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeletePerformanceData_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            if (GHPerformanceSuiteRunner.IsRunning || GHPerformanceDiagnosticRunner.IsRunning
                || GHPerformanceRunRecord.IsWindowOpen || GHPerformanceRunRecord.IsWindowCommandPending)
            {
                await ShowMessagePopupAsync("Performance Measurement Running", "Performance data cannot be deleted while a performance measurement is running.", "OK");
                ResetGrid.IsEnabled = true;
                return;
            }
            bool answer = await ShowMessagePopupAsync("Delete Performance Data?", "Are you sure to delete all performance suites, performance test reports and baselines?", "Yes", "No");
            if (answer)
            {
                string error = await Task.Run(() =>
                {
                    string deleteError;
                    GHPerformanceSuiteStore.DeleteAllPerformanceData(out deleteError);
                    return deleteError;
                });
                if (error == null)
                {
                    btnDeletePerformanceData.Text = "Done";
                }
                else
                {
                    btnDeletePerformanceData.Text = "Failed";
                    System.Diagnostics.Debug.WriteLine(error);
                }
                btnDeletePerformanceData.TextColor = GHColors.Red;
            }
            ResetGrid.IsEnabled = true;
        }

        private async void btnDeleteTransferFiles_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDeleteTransferFiles_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ResetGrid.IsEnabled = true;
            }
        }

        private async Task btnDeleteTransferFiles_ClickedAsync(object sender, EventArgs e)
        {
            ResetGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await ShowMessagePopupAsync("Delete Save Transfer Logs?", "Are you sure to delete all files in transfer_temp, transfer_upload, and transfer_download directories?", "Yes", "No");
            if (answer)
            {
                try
                {
                    // Delete transfer_temp and any numbered fallback directories (transfer_temp2..10)
                    string tempBase = Path.Combine(GHApp.GHPath, GHConstants.TransferTempDirectory);
                    for (int i = 0; i <= 10; i++)
                    {
                        string tempDir = i == 0 ? tempBase : tempBase + i.ToString();
                        if (Directory.Exists(tempDir))
                            Directory.Delete(tempDir, true);
                    }

                    string uploadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferUploadDirectory);
                    if (Directory.Exists(uploadDir))
                        Directory.Delete(uploadDir, true);

                    string downloadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferDownloadDirectory);
                    if (Directory.Exists(downloadDir))
                        Directory.Delete(downloadDir, true);

                    btnDeleteTransferFiles.Text = "Done";
                    btnDeleteTransferFiles.TextColor = GHColors.Red;
                }
                catch
                {
                    btnDeleteTransferFiles.Text = "Failed";
                    btnDeleteTransferFiles.TextColor = GHColors.Red;
                }
            }
            ResetGrid.IsEnabled = true;
        }

        /* Gamepad focus: the buttons in layout order, Close last and first focused since every other button deletes;
           B closes the page as Escape does */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButtons(ResetGrid);
            main.ScrollView = ResetScrollView;
            main.SetInitialFocus(CloseButton);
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


