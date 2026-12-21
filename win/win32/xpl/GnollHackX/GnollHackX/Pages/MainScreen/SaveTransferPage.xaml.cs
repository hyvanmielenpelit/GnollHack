using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Newtonsoft.Json;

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
    public class GHSaveTransferFile
    {
        public string Name { get; set; }
        public string SaveFileName { get; set; }
        public string Description { get; set; }
        public string CharacterDescription { get; set; }
        public string LocationDescription { get; set; }
        public string ModeDescription { get; set; }
        public bool IsCloud { get; set; }
        public bool IsTracked { get; set; }
        public bool IsValid { get; set; } = true;
        public string FileName { get; set; }
        public string ExtraInfo { get; set; }
        public string CloudDirectory { get; set; } // e.g. playername-GUID
        public int Glyph { get; set; } = 0;
        public int GuiGlyph { get; set; } = 0;
        public long TurnCount { get; set; } = 0;
        public uint SaveFlags { get; set; } = 0;
        public Color TextColor => GHApp.DarkMode ? GHColors.White : GHColors.Black;
    }

    public class SaveManifest
    {
        public int ManifestVersion { get; set; }
        public long CreationDateUtc { get; set; }  // Unix timestamp (seconds since UTC epoch)
        public string UserName { get; set; }
        public string PlayerName { get; set; }
        public ulong SaveVersion { get; set; }
        public ulong SaveVersionCompatibility { get; set; }
        public ulong LibVersion { get; set; }
        public ulong LibVersionCompatibility { get; set; }
        public string AppVersion { get; set; }
        public int AppBuildNumber { get; set; }
        public bool HasBackupSaveFile { get; set; }
        public bool HasTrackingFile { get; set; }
        public long SaveTimeStamp { get; set; }
        /// <summary>
        /// Reason the backup (.bup) file was omitted from this transfer.
        /// 0x0000 = not omitted (included normally).
        /// 0x0001 = file was not found in the save directory.
        /// 0x0002 = backup content is identical to the save file (redundant).
        /// Bits may be combined.
        /// </summary>
        public int BackupOmitReason { get; set; }
        /// <summary>
        /// Reason the tracking token file was omitted from this transfer.
        /// 0x0000 = not omitted (token included normally).
        /// 0x0001 = token file was not found in the save/staging directory.
        /// Bits may be combined.
        /// </summary>
        public int TokenOmitReason { get; set; }
        public string CharacterDescription { get; set; }
        public string LocationDescription { get; set; }
        public string ModeDescription { get; set; }
        public int Glyph { get; set; }
        public int GuiGlyph { get; set; }
        public long TurnCount { get; set; }
        public uint SaveFlags { get; set; }
        public FileDetail SaveFile { get; set; }
        public FileDetail BackupFile { get; set; }
        public FileDetail TrackingToken { get; set; }
    }

    public class FileDetail
    {
        public string FileName { get; set; }
        public long FileLength { get; set; }
        public string Sha256 { get; set; }
    }

    public class SaveLock
    {
        public string Guid { get; set; }
        public int Direction { get; set; } // 0 = upload, 1 = download
        public long CreatedUtcUnix { get; set; }  // Unix timestamp (seconds since UTC epoch)
    }

    public partial class SaveTransferPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        private List<GHSaveTransferFile> _saves = new List<GHSaveTransferFile>();
        private GHSaveTransferFile _selectedSave = null;
        private RowImageButton _selectedButton = null;
        private CancellationTokenSource _cts = null;
        private bool _isProcessing = false;
        private bool _appeared = false;
        private int _isScanning = 0;

        public SaveTransferPage()
        {
            InitializeComponent();
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);
            if (GHApp.DarkMode)
            {
                HeaderLabel.TextColor = GHColors.White;
                StatusLabel.TextColor = GHColors.White;
                EmptyLabel.TextColor = GHColors.White;
                TransferModePicker.TextColor = GHColors.White;
                TransferModePicker.TitleColor = GHColors.White;
                TransferModePicker.BackgroundColor = GHColors.PickerDarkModeBkgColor;
                PopupFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;

            }

            // List is built dynamically in PopulateSavesList()

            TransferModePicker.SelectedIndexChanged -= TransferModePicker_SelectedIndexChanged;
            TransferModePicker.SelectedIndex = 0; // Default to Upload
            TransferModePicker.SelectedIndexChanged += TransferModePicker_SelectedIndexChanged;
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(HeaderLabel, GHScaledParts.Margin);
                scaler.Keep(SavesLayout, GHScaledParts.Margin);
                scaler.Keep(EmptyLabel, GHScaledParts.Margin);
                scaler.Keep(BottomLayout, GHScaledParts.Margin);
                /* The save rows, rebuilt by PopulateSavesList */
                scaler.Follow(SavesLayout, GHScaledParts.All);
                scaler.RequireFitWidth(TransferButtonRowWidth);
            });
        }

        /* Transfer and Close, 200 DIP each and 6 apart, in SaveTransferPage.xaml */
        private const double TransferButtonRowWidth = 406.0;

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            _appeared = true;
            _gamepadNavigator.Attach();
        }

        public async Task RefreshAsync()
        {
            await RefreshListAsync();
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            CancelCurrentProcess();
            _gamepadNavigator.Detach();
        }

        private async void TransferModePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                if (!_appeared) return;
                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                SavesLayout.IsEnabled = true;
            }
        }


        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;
                SavesLayout.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
                EmptyLabel.Margin = SavesLayout.Margin;
                HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                BottomLayout.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);

                if (width > height && width - BottomLayout.Margin.Left - BottomLayout.Margin.Right >= 500 * AppliedScreenScale)
                {
                    ButtonMainStack.Orientation = StackOrientation.Horizontal;
                }
                else
                {
                    ButtonMainStack.Orientation = StackOrientation.Vertical;
                }
            }
        }

        private void UpdateButtons()
        {
            var selected = _selectedSave;
            if (selected == null || _isProcessing)
            {
                ActionButton.IsEnabled = false;
                ActionButton.Text = "Transfer";
                ActionButton.TextColor = GHColors.Gray;
                return;
            }

            ActionButton.IsEnabled = true;
            if (!selected.IsValid)
            {
                ActionButton.Text = "Delete";
                ActionButton.TextColor = GHColors.Red;
            }
            else
            {
                if (selected.IsCloud)
                {
                    ActionButton.Text = "Download";
                }
                else
                {
                    ActionButton.Text = "Upload";
                }
                ActionButton.TextColor = GHColors.White;
            }
        }

        private bool _backPressed = false;
        private async Task ClosePageAsync(bool playClickedSound)
        {
            _backPressed = true;
            ButtonMainStack.IsEnabled = false;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            await GHApp.PopModalPageAsync();
        }

        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        public void ClosePage()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (PopupGrid.IsVisible)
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


        private async Task RefreshListAsync()
        {
            if (_isProcessing) return;
            if (Interlocked.CompareExchange(ref _isScanning, 1, 0) != 0) return;
            
            _saves.Clear();
            StatusLabel.Text = "Scanning...";
            EmptyLabel.IsVisible = false;
            SavesLayout.Children.Clear();
            SavesLayout.IsEnabled = false;
            await Task.Yield();

            try
            {
                if (TransferModePicker.SelectedIndex == 0)
                {
                    // Upload mode (Local files)
                    string saveDir = Path.Combine(GHApp.GHPath, GHConstants.SaveDirectory);
                    if (Directory.Exists(saveDir))
                    {
                        string[] files = Directory.GetFiles(saveDir);
                        foreach (string file in files)
                        {
                            FileInfo fi = new FileInfo(file);
                            if (string.IsNullOrEmpty(fi.Extension))
                            {
                                // Eligible normal save file (not imported .i, error .e, backup .bup, or tracking .ghsft)
                                string baseName = fi.Name;
                                string charName = baseName.StartsWith("1") ? baseName.Substring(1) : baseName;
                                if (files.Any(f => Path.GetFileName(f) == baseName + ".i") ||
                                    files.Any(f => Path.GetFileName(f) == baseName + ".e"))
                                {
                                    continue; // Skip imported or error saves
                                }

                                bool validated = GHApp.GnollHackService.ValidateSaveFile(file, out string resStr);
                                ulong version = 0, compat = 0;
                                uint saveFlags = 0;
                                long timeStamp = 0;
                                int glyph = 0, guiGlyph = 0;
                                long turnCount = 0;
                                bool hasInfo = GHApp.GnollHackService.GetSaveFileInfo(file, out version, out compat, out saveFlags, out timeStamp, out glyph, out guiGlyph, out turnCount);
                                bool isTracked = hasInfo && ((GHSaveFlags)saveFlags & GHSaveFlags.FileTrackValid) != 0 && ((GHSaveFlags)saveFlags & GHSaveFlags.NonTrackingMask) == 0;

                                string verStr = AppUtils.VersionNumberToString(version).Replace(" (", " ").Replace(")", "");
                                string compatStr = AppUtils.VersionNumberToString(compat).Replace(" (", " ").Replace(")", "");

                                string charDesc = "", locDesc = "", modeDesc = "";
                                GHApp.GnollHackService.GetSaveFileDescription(file, out charDesc, out locDesc, out modeDesc);

                                _saves.Add(new GHSaveTransferFile
                                {
                                    Name = charName,
                                    SaveFileName = baseName,
                                    Description = $"Version: {verStr} (From {compatStr}) - " + (validated ? "Valid" : "Invalid/Incompatible") + " and " + (isTracked ? "Tracked" : "Untracked"),
                                    CharacterDescription = charDesc,
                                    LocationDescription = locDesc,
                                    ModeDescription = modeDesc,
                                    IsCloud = false,
                                    IsTracked = isTracked,
                                    IsValid = validated,
                                    FileName = file,
                                    ExtraInfo = "",
                                    Glyph = glyph,
                                    GuiGlyph = guiGlyph,
                                    TurnCount = turnCount,
                                    SaveFlags = saveFlags
                                });
                                await Task.Yield();
                            }
                        }
                    }
                }
                else
                {
                    // Download mode (Cloud files)
                    if (!GHApp.HasInternetAccess)
                    {
                        StatusLabel.Text = "No internet access";
                        RefillGamepadNavigation();
                        Interlocked.Exchange(ref _isScanning, 0);
                        return;
                    }

                    IGHCloudContainer containerClient = GHApp.GetCloudContainer(GHCloudArea.SaveTransfer);

                    /* Listed names are relative to the player's folder: <playerName>-<guid>/<file> */
                    List<GHCloudItem> listedBlobs = await containerClient.ListAsync("", false, CancellationToken.None);

                    List<string> manifestNames = new List<string>();
                    List<(string path, string folder)> unknownManifests = new List<(string, string)>();
                    foreach (GHCloudItem blobItem in listedBlobs)
                    {
                        if (!blobItem.IsPrefix && blobItem.Name.EndsWith(".json"))
                        {
                            manifestNames.Add(blobItem.Name);
                        }
                    }

                    Dictionary<string, BlobClient> manifestClients = await containerClient.GetBlobsAsync(manifestNames, GHCloudAccess.Read, CancellationToken.None);
                    foreach (var manifestPath in manifestNames)
                    {
                        BlobClient manifestClient;
                        manifestClients.TryGetValue(manifestPath, out manifestClient);
                        string manifestText = await DownloadCloudTextAsync(containerClient, manifestPath, manifestClient, CancellationToken.None);
                        var manifest = JsonConvert.DeserializeObject<SaveManifest>(manifestText);
                        if (manifest == null)
                            continue;

                        // Check manifest version; version 0 means old/unrecognized format
                        if (manifest.ManifestVersion == 0)
                        {
                            string[] pathParts = manifestPath.Split('/');
                            string folder = pathParts.Length > 1 ? pathParts[pathParts.Length - 2] : "";
                            unknownManifests.Add((manifestPath, folder));
                            continue;
                        }

                        string[] parts = manifestPath.Split('/');
                        string directory = parts.Length > 1 ? parts[parts.Length - 2] : "";

                        string baseName = manifest.SaveFile.FileName;
                        string charName = baseName.StartsWith("1") ? baseName.Substring(1) : baseName;
                        bool cloudValid = manifest.SaveVersion == GHApp.GHVersionNumber ? true :
                            (GHApp.GHVersionNumber > manifest.SaveVersion ? GHApp.GHVersionCompatibility <= manifest.SaveVersion :
                            manifest.SaveVersionCompatibility <= GHApp.GHVersionNumber);

                        string verStr = AppUtils.VersionNumberToString(manifest.SaveVersion).Replace(" (", " ").Replace(")", "");
                        string compatStr = AppUtils.VersionNumberToString(manifest.SaveVersionCompatibility).Replace(" (", " ").Replace(")", "");

                        _saves.Add(new GHSaveTransferFile
                        {
                            Name = charName,
                            SaveFileName = baseName,
                            Description = $"Version: {verStr} (From {compatStr}) - " + (cloudValid ? "Valid" : "Invalid/Incompatible") + " and " + (manifest.HasTrackingFile ? "Tracked" : "Untracked"),
                            CharacterDescription = manifest.CharacterDescription,
                            LocationDescription = manifest.LocationDescription,
                            ModeDescription = manifest.ModeDescription,
                            IsCloud = true,
                            IsTracked = manifest.HasTrackingFile,
                            IsValid = cloudValid,
                            FileName = manifestPath,
                            ExtraInfo = "",
                            CloudDirectory = directory,
                            Glyph = manifest.Glyph,
                            GuiGlyph = manifest.GuiGlyph,
                            TurnCount = manifest.TurnCount,
                            SaveFlags = manifest.SaveFlags
                        });
                        await Task.Yield();
                    }

                    // Prompt user about any unrecognized manifests
                    foreach (var (blobPath, folder) in unknownManifests)
                    {
                        bool deleteIt = await AppUtils.DisplayMessageBox(this,
                            "Unrecognized Cloud Save",
                            $"A cloud save file with an unrecognized format was found (path: {blobPath}). " +
                            "This may be from an older version of the app that is no longer compatible. " +
                            "Do you want to delete it from cloud storage?",
                            "Delete", "Keep");
                        if (deleteIt)
                        {
                            try
                            {
                                if (!string.IsNullOrEmpty(folder))
                                {
                                    List<GHCloudItem> folderBlobs = await containerClient.ListAsync($"{folder}/", false, CancellationToken.None);
                                    await DeleteCloudBlobsAsync(containerClient, GetBlobNames(folderBlobs), CancellationToken.None);
                                }
                                else
                                {
                                    // Fallback: delete just the manifest blob
                                    await DeleteCloudBlobsAsync(containerClient, new List<string> { blobPath }, CancellationToken.None);
                                }
                            }
                            catch (Exception delEx)
                            {
                                await AppUtils.DisplayMessageBox(this, "Deletion Failed",
                                    "Could not delete the unrecognized cloud save: " + GetCloudErrorText(delEx), "OK");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(GetCloudErrorText(ex));
                /* A refusal from the game API server carries its own text for the player */
                StatusLabel.Text = ex is GHCloudRefusedException || ex is GHCloudUnavailableException ? ex.Message : "Error loading list";
                EmptyLabel.IsVisible = _saves.Count == 0;
                SavesLayout.IsEnabled = true;
                UpdateButtons();
                RefillGamepadNavigation();
                Interlocked.Exchange(ref _isScanning, 0);
                return;
            }

            StatusLabel.Text = TransferModePicker.SelectedIndex == 0 ? "Local Save Files" : "Cloud Save Files";
            EmptyLabel.IsVisible = _saves.Count == 0;
            PopulateSavesList();
            SavesLayout.IsEnabled = true;
            UpdateButtons();
            RefillGamepadNavigation();
            Interlocked.Exchange(ref _isScanning, 0);
        }

        private void PopulateSavesList()
        {
            // Reset selection
            _selectedSave = null;
            _selectedButton = null;

            // Rebuild list
            SavesLayout.Children.Clear();

            Color lblColor = GHApp.DarkMode ? GHColors.LightBlue : GHColors.DarkBlue;
            Color subLblColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;

            int i = -1;
            foreach (var save in _saves)
            {
                i++;
                var rib = new RowImageButton();

                // Set tile image: use gui_glyph if tiles are loaded, else fall back to you.png
                if (save.IsValid && GHApp.Glyph2Tile != null && GHApp._tileMap[0] != null && save.GuiGlyph > 0)
                {
                    var gis = new GlyphImageSource();
                    gis.Glyph = save.GuiGlyph;
                    gis.AutoSize = true;
                    rib.ImgGlyphImageSource = gis;
                }
                else
                {
                    rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.you.png";
                }
                rib.ImgHighFilterQuality = true;
                rib.LblText = save.Name;
                rib.LblTextColor = save.IsValid ? lblColor : GHColors.Red;
                rib.LblFontSize = 18;
                rib.SubLblText = save.CharacterDescription;
                rib.SubLbl2Text = save.LocationDescription;
                rib.SubLbl3Text = save.ModeDescription;
                rib.SubLbl4Text = save.Description;
                rib.SubLblTextColor = subLblColor;
                rib.SubLbl2TextColor = subLblColor;
                rib.SubLbl3TextColor = subLblColor;
                rib.SubLbl4TextColor = save.IsValid ? (GHApp.DarkMode ? GHColors.LightGreen : GHColors.DarkGreen) : GHColors.Red;
                rib.SubLblFontSize = 13;
                rib.SubLbl2FontSize = 13;
                rib.SubLbl3FontSize = 13;
                rib.SubLbl4FontSize = 11;
                rib.IsSubLblVisible = !string.IsNullOrEmpty(save.CharacterDescription);
                rib.IsSubLbl2Visible = !string.IsNullOrEmpty(save.LocationDescription);
                rib.IsSubLbl3Visible = !string.IsNullOrEmpty(save.ModeDescription);
                rib.IsSubLbl4Visible = !string.IsNullOrEmpty(save.Description);

                rib.IsImgLblVisible = save.IsCloud;
                rib.ImgLblText = save.IsCloud ? "Cloud" : "";
                rib.ImgLblTextColor = save.IsCloud
                    ? (GHApp.DarkMode ? GHColors.LightBlue : GHColors.DarkBlue)
                    : subLblColor;
                rib.ImgLblFontSize = 12;
                rib.ImgWidth = 80;
                rib.ImgHeight = 80;
                rib.Padding = new Thickness(6);
                rib.GridWidth = 480;
                rib.GridHeight = 280;
#if GNH_MAUI
                rib.MaximumWidthRequest = 480;
                rib.MaximumHeightRequest = 280;
#else
                rib.WidthRequest = 480;
                rib.HeightRequest = 280;
#endif
                rib.GridMargin = new Thickness(rib.ImgWidth / 15, 0);
                rib.BtnCommand = i;
                rib.BtnClicked += SaveRowButton_Clicked;

                SavesLayout.Children.Add(rib);
            }
        }

        private void SaveRowButton_Clicked(object sender, EventArgs e)
        {
            var rib = sender as RowImageButton;
            if (rib == null || _isProcessing) return;

            int idx = rib.BtnCommand;
            if (idx < 0 || idx >= _saves.Count) return;

            // Deselect previous
            if (_selectedButton != null)
                _selectedButton.BackgroundColor = GHColors.Transparent;

            var save = _saves[idx];
            if (_selectedSave == save)
            {
                // Tapping the same row deselects
                _selectedSave = null;
                _selectedButton = null;
            }
            else
            {
                _selectedSave = save;
                _selectedButton = rib;
                rib.BackgroundColor = Color.FromRgba(1, 0.5, 0, 0.5); // same orange as CollectionView selected
            }
            UpdateButtons();
        }

        private async void ActionButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ActionButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                PopupGrid.IsVisible = false;
                PopupCancelButton.IsEnabled = true;
                ActionButton.IsEnabled = true;
            }
        }

        private async Task ActionButton_ClickedAsync(object sender, EventArgs e)
        {
            var selected = _selectedSave;
            if (selected == null || _isProcessing) return;

            if (!selected.IsValid)
            {
                if (selected.IsCloud && !GHApp.HasInternetAccess)
                {
                    await ShowMessagePopupAsync("No Internet Connection", "Deleting a save from the cloud requires an internet connection.", "OK");
                    return;
                }
                string displayCharName = selected.Name;
                bool confirm = await ShowMessagePopupAsync("Confirm Deletion", $"Are you sure to delete the invalid save game \"{displayCharName}\" from save file transfer?", "Yes", "No", titleColor: GHColors.Red);
                if (confirm)
                {
                    await DeleteInvalidSaveAsync(selected);
                }
                return;
            }

            ActionButton.IsEnabled = false;
            if (selected.IsCloud)
            {
                await RunDownloadProcessAsync(selected);
            }
            else
            {
                await RunUploadProcessAsync(selected);
            }
            ActionButton.IsEnabled = true;
        }

        private async Task DeleteInvalidSaveAsync(GHSaveTransferFile file)
        {
            _isProcessing = true;
            UpdateButtons();
            
            PopupGrid.IsVisible = true;
            PopupProgressBar.Progress = 0.0;
            PopupStatusLabel.Text = "Deleting invalid save...";
            PopupCancelButton.IsEnabled = false;

            try
            {
                if (file.IsCloud)
                {
                    IGHCloudContainer containerClient = GHApp.GetCloudContainer(GHCloudArea.SaveTransfer);

                    string cloudFolder = file.CloudDirectory;
                    if (!string.IsNullOrEmpty(cloudFolder))
                    {
                        List<GHCloudItem> folderBlobs = await containerClient.ListAsync($"{cloudFolder}/", false, CancellationToken.None);
                        await DeleteCloudBlobsAsync(containerClient, GetBlobNames(folderBlobs), CancellationToken.None);
                    }
                }
                else
                {
                    string localSaveFile = file.FileName;
                    if (File.Exists(localSaveFile)) File.Delete(localSaveFile);
                    if (File.Exists(localSaveFile + ".bup")) File.Delete(localSaveFile + ".bup");
                    if (File.Exists(localSaveFile + GHConstants.SaveFileTrackingSuffix)) File.Delete(localSaveFile + GHConstants.SaveFileTrackingSuffix);
                }
                PopupProgressBar.Progress = 1.0;
                PopupStatusLabel.Text = "Deleted successfully!";
                await Task.Delay(1000);
            }
            catch (Exception ex)
            {
                await AppUtils.DisplayMessageBox(this, "Deletion Failed", "Error during deletion: " + GetCloudErrorText(ex), "OK");
            }
            finally
            {
                PopupGrid.IsVisible = false;
                PopupCancelButton.IsEnabled = true;
                _isProcessing = false;
                UpdateButtons();
                await RefreshListAsync();
            }
        }

        private async void CloseButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                CancelCurrentProcess();
                await ClosePageAsync(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void PopupCancelButton_Clicked(object sender, EventArgs e)
        {
            CancelCurrentProcess();
        }

        private void CancelCurrentProcess()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                // Do not Dispose here â€” the upload/download task may still be
                // referencing the CancellationToken.  Disposal happens in the
                // finally block of RunUploadProcessAsync / RunDownloadProcessAsync.
            }
        }

        private async Task<bool> CheckServerUpAsync()
        {
            try
            {
                string host = "gnollhack.com";
                if (!string.IsNullOrEmpty(GHApp.XlogPostAddress))
                {
                    var uri = new Uri(GHApp.XlogPostAddress);
                    host = uri.Host;
                }
                using (var tcp = new System.Net.Sockets.TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(host, 443);
                    /* WhenAny does not observe a fault, and the task may also fault after the timeout disposes the client */
                    _ = connectTask.ContinueWith(t =>
                    {
                        Exception ignored = t.Exception;
                    }, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                    var delayTask = Task.Delay(3000); // 3 sec timeout
                    var completedTask = await Task.WhenAny(connectTask, delayTask);
                    if (completedTask == connectTask)
                    {
                        return tcp.Connected;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Server reachability check failed: " + ex.Message);
            }
            return false;
        }

        private async Task RunUploadProcessAsync(GHSaveTransferFile fileInfo)
        {
            _isProcessing = true;
            UpdateButtons();
            PopupGrid.IsVisible = true;
            PopupProgressBar.Progress = 0.0;
            PopupStatusLabel.Text = "Preparing upload...";
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            string playerName = fileInfo.SaveFileName;
            string guid = Guid.NewGuid().ToString();
            string cloudFolder = $"{playerName}-{guid}";
            string localSaveDir = Path.Combine(GHApp.GHPath, GHConstants.SaveDirectory);
            string localSaveFile = Path.Combine(localSaveDir, playerName);
            string localBackupFile = localSaveFile + ".bup";

            string tempDir = Path.Combine(GHApp.GHPath, GHConstants.TransferTempDirectory);
            string uploadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferUploadDirectory);
            // Each upload session stores its files in a GUID-based subdirectory to avoid conflicts
            string uploadSessionDir = Path.Combine(uploadDir, "files-" + guid);
            
            bool createdToken = false;
            long trackedSaveLength = 0;
            string trackedSaveSha256 = "";
            bool isTracked = false;
            long saveTimeStamp = 0;
            IGHCloudContainer containerClient = null;

            try
            {
                // Check Internet & Server Reachability
                token.ThrowIfCancellationRequested();
                if (!GHApp.HasInternetAccess)
                {
                    throw new Exception("Internet connection was lost.");
                }

                PopupStatusLabel.Text = "Checking server reachability...";
                bool serverUp = await CheckServerUpAsync();
                if (!serverUp)
                {
                    bool proceed = await ShowMessagePopupAsync("Server Unreachable", "The GnollHack tracking server is unreachable. If your save is tracked, upload will fail to register the tracking token. Do you want to proceed anyway?", "Yes", "No", titleColor: GHColors.Red);
                    if (!proceed)
                    {
                        throw new OperationCanceledException("Server unreachable.");
                    }
                }

                // 2. Target check & Lock Expiry checks
                PopupStatusLabel.Text = "Checking existing files on Azure...";
                containerClient = GHApp.GetCloudContainer(GHCloudArea.SaveTransfer);

                // Look for active locks for this player. Other cloud saves of the same name are kept:
                // each upload has its own folder, and a download asks before replacing a local save.
                /* Listed names are relative to the player's folder: <playerName>-<guid>/<file> */
                List<GHCloudItem> listedBlobs = await containerClient.ListAsync("", false, token);
                List<string> lockPaths = new List<string>();
                foreach (GHCloudItem item in listedBlobs)
                {
                    if (!item.IsPrefix && item.Name.StartsWith($"{playerName}-", StringComparison.Ordinal) && item.Name.EndsWith(".lock"))
                    {
                        lockPaths.Add(item.Name);
                    }
                }

                if (lockPaths.Count > 0)
                {
                    Dictionary<string, BlobClient> lockReadClients = await containerClient.GetBlobsAsync(lockPaths, GHCloudAccess.Read, token);
                    foreach (string lockPath in lockPaths)
                    {
                        BlobClient lockClient;
                        lockReadClients.TryGetValue(lockPath, out lockClient);
                        string lockJson = await DownloadCloudTextAsync(containerClient, lockPath, lockClient, token);
                        var existingLock = JsonConvert.DeserializeObject<SaveLock>(lockJson);
                        if (existingLock != null)
                        {
                            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - existingLock.CreatedUtcUnix < 3600)
                            {
                                // Lock is active
                                bool overrideLock = await ShowMessagePopupAsync("Active Lock Found", "An active Save Transfer session is currently locked on another device for this save name. Force override?", "Yes", "No", titleColor: GHColors.Red);
                                if (!overrideLock)
                                {
                                    throw new Exception("Transfer aborted: Another device has locked this save file.");
                                }
                            }
                            // Lock is expired (or user overrode); delete it
                            await DeleteCloudBlobsAsync(containerClient, new List<string> { lockPath }, token);
                        }
                    }
                }

                // 3a. Cleanup before start â€” find a usable temp directory
                PopupStatusLabel.Text = "Cleaning temp folders...";
                tempDir = await FindUsableTempDirectoryAsync(tempDir);

                // Create the per-session upload subdirectory (files-{guid}/)
                // Guard: if the directory somehow already exists (extremely unlikely), try to delete it;
                // if that fails, generate a fresh GUID so neither the local dir nor the cloud folder collide.
                if (!Directory.Exists(uploadDir)) AppUtils.CheckCreateDirectory(uploadDir);
                if (Directory.Exists(uploadSessionDir))
                {
                    try
                    {
                        Directory.Delete(uploadSessionDir, true);
                    }
                    catch
                    {
                        guid = Guid.NewGuid().ToString();
                        cloudFolder = $"{playerName}-{guid}";
                        uploadSessionDir = Path.Combine(uploadDir, "files-" + guid);
                        Debug.WriteLine("RunUploadProcessAsync: collision on session dir, regenerated GUID: " + guid);
                    }
                }
                AppUtils.CheckCreateDirectory(uploadSessionDir);

                // 3b. Verify existence and validity of local save file (FIX-U4)
                PopupStatusLabel.Text = "Validating local save file...";
                if (!File.Exists(localSaveFile))
                {
                    throw new Exception($"Local save file '{playerName}' was not found on disk.");
                }
                bool validated = GHApp.GnollHackService.ValidateSaveFile(localSaveFile, out string validateMsg);
                if (!validated)
                {
                    throw new Exception("Local save file failed validation check: " + validateMsg);
                }

                ulong saveVer = 0, saveCompat = 0;
                uint saveFlags = 0;
                long saveTurnCount = 0;
                if (!GHApp.GnollHackService.GetSaveFileInfo(localSaveFile, out saveVer, out saveCompat, out saveFlags, out saveTimeStamp, out _, out _, out saveTurnCount))
                {
                    throw new Exception("Could not read save file header statistics.");
                }
                isTracked = ((GHSaveFlags)saveFlags & GHSaveFlags.FileTrackValid) != 0 && ((GHSaveFlags)saveFlags & GHSaveFlags.NonTrackingMask) == 0;

                string charDesc = "", locDesc = "", modeDesc = "";
                GHApp.GnollHackService.GetSaveFileDescription(localSaveFile, out charDesc, out locDesc, out modeDesc);

                // 4. Create lock file locally
                PopupStatusLabel.Text = "Creating upload lock...";
                var uploadLock = new SaveLock
                {
                    Guid = guid,
                    Direction = 0,
                    CreatedUtcUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                string localLockPath = Path.Combine(tempDir, playerName + ".lock");
                if (File.Exists(localLockPath))
                {
                    try { File.SetAttributes(localLockPath, FileAttributes.Normal); } catch { /* best effort */ }
                    File.Delete(localLockPath);
                }
                File.WriteAllText(localLockPath, JsonConvert.SerializeObject(uploadLock));

                // 5. Upload lock file to Azure
                string cloudLockPath = $"{cloudFolder}/{playerName}.lock";
                Dictionary<string, BlobClient> lockCreateClients = await containerClient.GetBlobsAsync(new List<string> { cloudLockPath }, GHCloudAccess.Create, token);
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudLockPath, GHCloudAccess.Create, lockCreateClients[cloudLockPath],
                    c => c.UploadAsync(localLockPath, overwrite: false, cancellationToken: token), token);

                // 6. Download and double-check GUID matches (in-memory â€” no disk write needed)
                PopupStatusLabel.Text = "Verifying upload lock...";
                SaveLock downloadedLock = JsonConvert.DeserializeObject<SaveLock>(await DownloadCloudTextAsync(containerClient, cloudLockPath, null, token));
                if (downloadedLock == null || downloadedLock.Guid != guid)
                {
                    throw new Exception("Upload lock verify failed. A concurrent session may have overwritten the lock.");
                }

                PopupProgressBar.Progress = 0.2;

                // 7. Save tracking file (with GnollHack server)
                if (isTracked)
                {
                    PopupStatusLabel.Text = "Handling tracking token...";
                    string localTokenPath = localSaveFile + GHConstants.SaveFileTrackingSuffix;
                    string uploadTokenPath = Path.Combine(uploadSessionDir, playerName + GHConstants.SaveFileTrackingSuffix);

                    bool platformUsesTracking = GHApp.IsSaveFileTrackingNeeded;

                    if (platformUsesTracking)
                    {
                        if (File.Exists(localTokenPath))
                        {
                            File.Copy(localTokenPath, uploadTokenPath, true);
                        }
                        else
                        {
                            // Token missing on Windows — offer to proceed untracked (FIX-U3)
                            bool continueUntracked = await ShowMessagePopupAsync(
                                "Tracking Token Missing",
                                "The tracking token for this save is missing. The upload will succeed but the save will not be registered as a tracked game. Proceed without tracking?",
                                "Yes", "No", titleColor: GHColors.Red);
                            if (!continueUntracked)
                            {
                                throw new Exception("Upload aborted: tracking token missing.");
                            }
                            isTracked = false; // treat as untracked for the rest of the upload
                        }
                    }
                    else
                    {
                        // On Android/iOS: Register new token with server
                        long timeStamp = saveTimeStamp;
                        long saveLength = new FileInfo(localSaveFile).Length;
                        string saveSha = "";
                        using (var sha = SHA256.Create())
                        {
                            using (var fs = File.OpenRead(localSaveFile))
                            {
                                saveSha = Convert.ToBase64String(sha.ComputeHash(fs));
                            }
                        }

                        string conflictMsg = "To avoid duplication, the same save game cannot be uploaded more than once and needs to be played further before it can be uploaded again.";
                        SendResult sResult = await GHApp.SendSaveFileTrackingSaveRequest(this, timeStamp, Path.Combine(uploadSessionDir, playerName), saveLength, saveSha, conflictMsg, "Duplicate Upload");
                        if (!sResult.IsSuccess)
                        {
                            if (sResult.HasHttpStatusCode && sResult.StatusCode == HttpStatusCode.Conflict)
                            {
                                throw new OperationCanceledException("SilentCancel");
                            }
                            throw new Exception("Failed to register tracking token on server: " + sResult.Message);
                        }
                        createdToken = true;
                        trackedSaveLength = saveLength;
                        trackedSaveSha256 = saveSha;
                    }
                }

                // 8. Compute hashes
                PopupStatusLabel.Text = "Computing hashes...";
                FileInfo fiSave = new FileInfo(localSaveFile);
                string hashSave = "";
                using (var sha = SHA256.Create())
                {
                    using (var fs = File.OpenRead(localSaveFile))
                    {
                        hashSave = Convert.ToBase64String(sha.ComputeHash(fs));
                    }
                }

                bool backupExists = File.Exists(localBackupFile);
                bool backupIsDifferent = false;
                int backupOmitReason = 0x0000;
                string hashBackup = "";
                long backupLen = 0;
                if (backupExists)
                {
                    FileInfo fiBup = new FileInfo(localBackupFile);
                    backupLen = fiBup.Length;
                    using (var sha = SHA256.Create())
                    {
                        using (var fs = File.OpenRead(localBackupFile))
                        {
                            hashBackup = Convert.ToBase64String(sha.ComputeHash(fs));
                        }
                    }
                    backupIsDifferent = (backupLen != fiSave.Length) || (hashBackup != hashSave);
                    if (!backupIsDifferent)
                        backupOmitReason |= 0x0002; // same content as save file
                }
                else
                {
                    backupOmitReason |= 0x0001; // file not found in save directory
                }

                string hashToken = "";
                long tokenLen = 0;
                int tokenOmitReason = 0x0000;

                // Record all reasons why a tracking token may be absent.
                // Multiple flags can be set simultaneously (e.g. wizard + non-scoring).
                // Bit definitions:
                //   0x0001 â€” token file not found in local staging directory (isTracked but file missing)
                //   0x0002 â€” (case 5) tracking not supported by this platform/build
                //   0x0004 â€” (case 6) tracking supported but not needed on this platform (Android/iOS)
                //   0x0008 â€” (case 7) tracking supported+needed but turned off by user
                //   0x0010 â€” (case 8) tracking supported+needed+on but save tracking has failed (FileTrackValid not set)
                //   0x0020 â€” (case 4) non-scoring game (imported/modified save)
                //   0x0040 â€” (case 1) wizard / debug mode
                //   0x0080 â€” (case 2) explore mode
                //   0x0100 â€” (case 3) casual mode
                var ghFlags = (GHSaveFlags)saveFlags;
                bool trackingSupportedOnPlatform = true; /* Yes for this app */
                bool trackingNeededOnPlatform = GHApp.IsSaveFileTrackingNeeded;
                bool trackingOn = GHApp.SaveFileTracking;

                if (!trackingSupportedOnPlatform)
                    tokenOmitReason |= 0x0002;
                else if (!trackingNeededOnPlatform)
                    tokenOmitReason |= 0x0004; // supported but not needed (Android/iOS)
                else if (!trackingOn)
                    tokenOmitReason |= 0x0008; // turned off by user
                else if ((ghFlags & GHSaveFlags.FileTrackValid) == 0)
                    tokenOmitReason |= 0x0010; // tracking failed

                if ((ghFlags & GHSaveFlags.NonScoring) != 0)
                    tokenOmitReason |= 0x0020; // non-scoring game
                if ((ghFlags & GHSaveFlags.DebugMode) != 0)
                    tokenOmitReason |= 0x0040; // wizard / debug mode
                if ((ghFlags & GHSaveFlags.ExploreMode) != 0)
                    tokenOmitReason |= 0x0080; // explore mode
                if ((ghFlags & GHSaveFlags.CasualMode) != 0)
                    tokenOmitReason |= 0x0100; // casual mode

                string uploadTokenFile = Path.Combine(uploadSessionDir, playerName + GHConstants.SaveFileTrackingSuffix);
                if (isTracked && File.Exists(uploadTokenFile))
                {
                    FileInfo fiTok = new FileInfo(uploadTokenFile);
                    tokenLen = fiTok.Length;
                    using (var sha = SHA256.Create())
                    {
                        using (var fs = File.OpenRead(uploadTokenFile))
                        {
                            hashToken = Convert.ToBase64String(sha.ComputeHash(fs));
                        }
                    }
                }
                else if (isTracked)
                {
                    tokenOmitReason |= 0x0001; // token file not found in staging directory
                }

                // 9. Create manifest file
                PopupStatusLabel.Text = "Creating JSON manifest...";
                var manifest = new SaveManifest
                {
                    ManifestVersion = 1,
                    CreationDateUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    UserName = GHApp.XlogUserName,
                    PlayerName = playerName,
                    SaveVersion = saveVer,
                    SaveVersionCompatibility = saveCompat,
                    LibVersion = GHApp.GHVersionNumber,
                    LibVersionCompatibility = GHApp.GHVersionCompatibility,
                    AppVersion = GHApp.GHVersionString,
                    AppBuildNumber = 0, // build number is int, default 0 if not available
                    HasBackupSaveFile = backupIsDifferent,
                    HasTrackingFile = isTracked,
                    SaveTimeStamp = saveTimeStamp,
                    BackupOmitReason = backupOmitReason,
                    TokenOmitReason = tokenOmitReason,
                    CharacterDescription = charDesc,
                    LocationDescription = locDesc,
                    ModeDescription = modeDesc,
                    Glyph = fileInfo.Glyph,
                    GuiGlyph = fileInfo.GuiGlyph,
                    TurnCount = saveTurnCount,
                    SaveFlags = saveFlags,
                    SaveFile = new FileDetail { FileName = playerName, FileLength = fiSave.Length, Sha256 = hashSave },
                    BackupFile = backupIsDifferent ? new FileDetail { FileName = playerName + ".bup", FileLength = backupLen, Sha256 = hashBackup } : null,
                    TrackingToken = isTracked ? new FileDetail { FileName = playerName + GHConstants.SaveFileTrackingSuffix, FileLength = tokenLen, Sha256 = hashToken } : null
                };

                string manifestLocalPath = Path.Combine(uploadSessionDir, playerName + ".json");
                File.WriteAllText(manifestLocalPath, JsonConvert.SerializeObject(manifest, Formatting.Indented));

                // 10. Copy save + backup to uploadSessionDir and upload them
                PopupStatusLabel.Text = "Uploading files to cloud...";
                File.Copy(localSaveFile, Path.Combine(uploadSessionDir, playerName), true);
                if (backupExists)
                {
                    File.Copy(localBackupFile, Path.Combine(uploadSessionDir, playerName + ".bup"), true);
                }

                PopupProgressBar.Progress = 0.5;

                string cloudManifestPath = $"{cloudFolder}/{playerName}.json";
                string cloudSavePath = $"{cloudFolder}/{playerName}";
                string cloudBupPath = $"{cloudFolder}/{playerName}.bup";
                string cloudTokenPath = $"{cloudFolder}/{playerName}{GHConstants.SaveFileTrackingSuffix}";
                bool uploadsToken = isTracked && File.Exists(uploadTokenFile);
                List<string> cloudFilePaths = new List<string> { cloudManifestPath, cloudSavePath };
                if (backupIsDifferent)
                    cloudFilePaths.Add(cloudBupPath);
                if (uploadsToken)
                    cloudFilePaths.Add(cloudTokenPath);
                Dictionary<string, BlobClient> writeClients = await containerClient.GetBlobsAsync(cloudFilePaths, GHCloudAccess.Write, token);

                // Upload manifest
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudManifestPath, GHCloudAccess.Write, writeClients[cloudManifestPath],
                    c => c.UploadAsync(manifestLocalPath, overwrite: false, cancellationToken: token), token);

                // Upload save file
                string uploadSavePath = Path.Combine(uploadSessionDir, playerName);
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudSavePath, GHCloudAccess.Write, writeClients[cloudSavePath],
                    c => c.UploadAsync(uploadSavePath, overwrite: false, cancellationToken: token), token);

                // Upload backup if different
                if (backupIsDifferent)
                {
                    string uploadBupPath = Path.Combine(uploadSessionDir, playerName + ".bup");
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudBupPath, GHCloudAccess.Write, writeClients[cloudBupPath],
                        c => c.UploadAsync(uploadBupPath, overwrite: false, cancellationToken: token), token);
                }

                // Upload tracking token if exists
                if (uploadsToken)
                {
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudTokenPath, GHCloudAccess.Write, writeClients[cloudTokenPath],
                        c => c.UploadAsync(uploadTokenFile, overwrite: false, cancellationToken: token), token);
                }

                // 11. Verify uploads with Azure Blob Properties
                PopupStatusLabel.Text = "Verifying cloud file integrity...";
                Dictionary<string, BlobClient> readClients = await containerClient.GetBlobsAsync(cloudFilePaths, GHCloudAccess.Read, token);
                var saveProps = await GHApp.WithCloudGrantRetryAsync(containerClient, cloudSavePath, GHCloudAccess.Read, readClients[cloudSavePath],
                    c => c.GetPropertiesAsync(cancellationToken: token), token);
                if (saveProps.Value.ContentLength != fiSave.Length) throw new Exception("Cloud save file size mismatch.");

                if (backupIsDifferent)
                {
                    var bupProps = await GHApp.WithCloudGrantRetryAsync(containerClient, cloudBupPath, GHCloudAccess.Read, readClients[cloudBupPath],
                        c => c.GetPropertiesAsync(cancellationToken: token), token);
                    if (bupProps.Value.ContentLength != backupLen) throw new Exception("Cloud backup save file size mismatch.");
                }

                if (uploadsToken)
                {
                    var tokProps = await GHApp.WithCloudGrantRetryAsync(containerClient, cloudTokenPath, GHCloudAccess.Read, readClients[cloudTokenPath],
                        c => c.GetPropertiesAsync(cancellationToken: token), token);
                    if (tokProps.Value.ContentLength != tokenLen) throw new Exception("Cloud tracking token size mismatch.");
                }

                // 12. Double-check download to transfer_temp
                PopupStatusLabel.Text = "Downloading files for verification...";
                string tempManifest = Path.Combine(tempDir, playerName + ".json");
                string tempSave = Path.Combine(tempDir, playerName);
                string tempBup = Path.Combine(tempDir, playerName + ".bup");
                string tempTok = Path.Combine(tempDir, playerName + GHConstants.SaveFileTrackingSuffix);

                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudManifestPath, GHCloudAccess.Read, readClients[cloudManifestPath],
                    c => c.DownloadToAsync(tempManifest, token), token);
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudSavePath, GHCloudAccess.Read, readClients[cloudSavePath],
                    c => c.DownloadToAsync(tempSave, token), token);

                if (backupIsDifferent)
                {
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudBupPath, GHCloudAccess.Read, readClients[cloudBupPath],
                        c => c.DownloadToAsync(tempBup, token), token);
                }
                if (uploadsToken)
                {
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudTokenPath, GHCloudAccess.Read, readClients[cloudTokenPath],
                        c => c.DownloadToAsync(tempTok, token), token);
                }

                // 13. Verify download
                PopupStatusLabel.Text = "Double checking hashes and validate check...";
                string dlSaveHash = "";
                using (var sha = SHA256.Create())
                {
                    using (var fs = File.OpenRead(tempSave))
                    {
                        dlSaveHash = Convert.ToBase64String(sha.ComputeHash(fs));
                    }
                }
                if (dlSaveHash != hashSave || new FileInfo(tempSave).Length != fiSave.Length)
                {
                    throw new Exception("Downloaded save file does not match locally uploaded file.");
                }

                bool dlValidated = GHApp.GnollHackService.ValidateSaveFile(tempSave, out string dlValidateMsg);
                if (!dlValidated)
                {
                    throw new Exception("Downloaded save file failed validation check: " + dlValidateMsg);
                }

                if (File.ReadAllText(tempManifest) != File.ReadAllText(manifestLocalPath))
                {
                    throw new Exception("Downloaded manifest does not match locally created manifest.");
                }

                PopupProgressBar.Progress = 0.8;

                // 14. (Old backups now stored as files-{guid}/ subdirs cleaned by date at startup)

                PopupProgressBar.Progress = 1.0;
                PopupStatusLabel.Text = "Transfer successful.";
                await Task.Delay(1000);
                PopupGrid.IsVisible = false;

                // FIX-U1: Local file cleanup is separated from the verified-upload try block.
                // If deletion of local files fails, the cloud copy is already complete and verified —
                // we must NOT roll it back. Warn the user instead.
                try
                {
                    await DeleteCloudBlobsAsync(containerClient, new List<string> { cloudLockPath }, CancellationToken.None);
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                    File.Delete(localSaveFile);
                    if (File.Exists(localBackupFile)) File.Delete(localBackupFile);
                    if (File.Exists(localSaveFile + GHConstants.SaveFileTrackingSuffix)) File.Delete(localSaveFile + GHConstants.SaveFileTrackingSuffix);
                }
                catch (Exception cleanEx)
                {
                    Debug.WriteLine("Post-upload cleanup warning: " + cleanEx.Message);
                    await ShowMessagePopupAsync("Cleanup Warning",
                        "The save file was uploaded and verified successfully, but the local copy could not be deleted automatically. Please delete it manually from the save folder to avoid confusion.",
                        "OK");
                }

                await ShowMessagePopupAsync("Success", "Save file uploaded successfully to cloud.", "OK");
            }
            catch (OperationCanceledException ex)
            {
                PopupGrid.IsVisible = false;
                await CleanUpUploadFailAsync(playerName, uploadSessionDir, isTracked && createdToken, trackedSaveLength, trackedSaveSha256, containerClient, cloudFolder, saveTimeStamp);
                if (ex.Message != "SilentCancel")
                {
                    await ShowMessagePopupAsync("Cancelled", "Save transfer was cancelled.", "OK");
                }
            }
            catch (Exception ex)
            {
                PopupGrid.IsVisible = false;
                await CleanUpUploadFailAsync(playerName, uploadSessionDir, isTracked && createdToken, trackedSaveLength, trackedSaveSha256, containerClient, cloudFolder, saveTimeStamp);
                await AppUtils.DisplayMessageBox(this, "Upload Failed", "Error during save file upload: " + GetCloudErrorText(ex), "OK");
            }
            finally
            {
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
                _isProcessing = false;
                UpdateButtons();
                await RefreshListAsync();
            }
        }

        private async Task CleanUpUploadFailAsync(string playerName, string uploadDir, bool consumeToken, long trackedSaveLength, string trackedSaveSha256, IGHCloudContainer containerClient, string cloudFolder, long timeStamp)
        {
            try
            {
                if (consumeToken)
                {
                    string tokenPath = Path.Combine(uploadDir, playerName);
                    if (File.Exists(tokenPath + GHConstants.SaveFileTrackingSuffix))
                    {
                        SendResult useResult = await GHApp.SendSaveFileTrackingUseSilentlyAsync(timeStamp, tokenPath, trackedSaveLength, trackedSaveSha256);
                        if (useResult.IsSuccess)
                            GHApp.MaybeWriteGHLog("Save transfer upload clean-up: tracking token used");
                        else
                            GHApp.MaybeWriteGHLog("Save transfer upload clean-up: tracking token not used: "
                                + (useResult.HasHttpStatusCode ? ((int)useResult.StatusCode).ToString() : "no response") + ", " + useResult.Message);
                    }
                }

                // Delete remote lock and folder files
                if (containerClient != null)
                {
                    List<GHCloudItem> folderBlobs = await containerClient.ListAsync($"{cloudFolder}/", false, CancellationToken.None);
                    await DeleteCloudBlobsAsync(containerClient, GetBlobNames(folderBlobs), CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("CleanUpUploadFailAsync error: " + GetCloudErrorText(ex));
            }
        }

        private async Task RunDownloadProcessAsync(GHSaveTransferFile cloudFile)
        {
            _isProcessing = true;
            UpdateButtons();
            PopupGrid.IsVisible = true;
            PopupProgressBar.Progress = 0.0;
            PopupStatusLabel.Text = "Preparing download...";
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            string playerName = cloudFile.SaveFileName;
            string cloudFolder = cloudFile.CloudDirectory;
            string guid = cloudFolder.Substring(cloudFolder.LastIndexOf('-') + 1);

            string saveDir = Path.Combine(GHApp.GHPath, GHConstants.SaveDirectory);
            string localSaveFile = Path.Combine(saveDir, playerName);
            string localBackupFile = localSaveFile + ".bup";

            string tempDir = Path.Combine(GHApp.GHPath, GHConstants.TransferTempDirectory);
            string downloadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferDownloadDirectory);
            // Each download session logs its manifest in a GUID-based subdirectory to avoid conflicts
            string downloadSessionDir = Path.Combine(downloadDir, "files-" + guid);

            IGHCloudContainer containerClient = null;
            string cleanupLockPath = null; /* The lock blob removed when the download fails */
            bool validationFailed = false;

            try
            {
                token.ThrowIfCancellationRequested();

                // 2. Check local conflicts
                if (File.Exists(localSaveFile))
                {
                    // Enrich the prompt with save descriptions so the user can compare (FIX: enriched conflict prompt)
                    string localCharDesc = "", localLocDesc = "", localModeDesc = "";
                    long localTurnCount = 0;
                    uint localSaveFlags = 0;
                    try
                    {
                        GHApp.GnollHackService.GetSaveFileDescription(localSaveFile, out localCharDesc, out localLocDesc, out localModeDesc);
                        GHApp.GnollHackService.GetSaveFileInfo(localSaveFile, out _, out _, out localSaveFlags, out _, out _, out _, out localTurnCount);
                    }
                    catch { /* best effort — fall back to plain names */ }

                    string localInfo = BuildSaveInfoString(localCharDesc, localLocDesc, localModeDesc, localTurnCount, localSaveFlags);
                    string cloudInfo = BuildSaveInfoString(
                        cloudFile.CharacterDescription, cloudFile.LocationDescription,
                        cloudFile.ModeDescription, cloudFile.TurnCount, cloudFile.SaveFlags);

                    bool overwrite = await ShowMessagePopupAsync(
                        "Local Conflicting Save",
                        $"A local save named '{playerName}' already exists:\n\n" +
                        $"{localInfo}\n\n" +
                        "This will be overwritten with the cloud version:\n\n" +
                        $"{cloudInfo}\n\n" +
                        "Proceed?",
                        "Yes", "No", titleColor: GHColors.Red);
                    if (!overwrite)
                    {
                        throw new OperationCanceledException("Download cancelled due to local file conflict.");
                    }
                }

                // Check Internet & Server Reachability
                if (!GHApp.HasInternetAccess)
                {
                    throw new Exception("Internet connection was lost.");
                }

                PopupStatusLabel.Text = "Checking server reachability...";
                bool serverUp = await CheckServerUpAsync();
                if (!serverUp && cloudFile.IsTracked)
                {
                    bool proceed = await ShowMessagePopupAsync("Server Unreachable", "The GnollHack tracking server is unreachable. Since the save file in cloud is tracked, download will fail to verify the tracking token. Do you want to proceed anyway?", "Yes", "No", titleColor: GHColors.Red);
                    if (!proceed)
                    {
                        throw new OperationCanceledException("Server unreachable.");
                    }
                }

                // 3. Check for cloud lock files
                PopupStatusLabel.Text = "Checking cloud locks...";
                containerClient = GHApp.GetCloudContainer(GHCloudArea.SaveTransfer);

                string lockBlobPath = $"{cloudFolder}/{playerName}.lock";
                cleanupLockPath = lockBlobPath;
                Dictionary<string, BlobClient> lockReadClients = await containerClient.GetBlobsAsync(new List<string> { lockBlobPath }, GHCloudAccess.Read, token);
                BlobClient lockReadClient = lockReadClients[lockBlobPath];

                var lockExists = await GHApp.WithCloudGrantRetryAsync(containerClient, lockBlobPath, GHCloudAccess.Read, lockReadClient,
                    c => c.ExistsAsync(token), token);
                if (lockExists.Value)
                {
                    string lockJson = await DownloadCloudTextAsync(containerClient, lockBlobPath, lockReadClient, token);
                    var existingLock = JsonConvert.DeserializeObject<SaveLock>(lockJson);
                    if (existingLock != null)
                    {
                        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - existingLock.CreatedUtcUnix < 3600)
                        {
                            // FIX-D3: Offer force override, mirroring upload behaviour
                            bool overrideLock = await ShowMessagePopupAsync(
                                "Download Locked",
                                "An active download session is currently locked on another device for this save. This may be a stale lock from a crashed session. Force override?",
                                "Yes", "No", titleColor: GHColors.Red);
                            if (!overrideLock)
                            {
                                throw new OperationCanceledException("Download aborted: active lock on another device.");
                            }
                        }
                        // Lock is expired or user overrode; delete it
                        await DeleteCloudBlobsAsync(containerClient, new List<string> { lockBlobPath }, token);
                    }
                }

                // 4. Clean transfer_temp â€” find a usable temp directory
                PopupStatusLabel.Text = "Cleaning local temp folder...";
                tempDir = await FindUsableTempDirectoryAsync(tempDir);

                // Create the per-session download subdirectory (files-{guid}/)
                // Guard: if the local session dir already exists, try to delete it first;
                // if that fails, use a fresh local GUID for the directory name only
                // (cloudFolder and guid are kept unchanged since they identify the cloud blob location).
                if (!Directory.Exists(downloadDir)) AppUtils.CheckCreateDirectory(downloadDir);
                if (Directory.Exists(downloadSessionDir))
                {
                    try
                    {
                        Directory.Delete(downloadSessionDir, true);
                    }
                    catch
                    {
                        string localFallbackGuid = Guid.NewGuid().ToString();
                        downloadSessionDir = Path.Combine(downloadDir, "files-" + localFallbackGuid);
                        Debug.WriteLine("RunDownloadProcessAsync: collision on session dir, using fallback dir: " + downloadSessionDir);
                    }
                }
                AppUtils.CheckCreateDirectory(downloadSessionDir);

                // 5. Create lock file in the session subdirectory
                PopupStatusLabel.Text = "Creating download lock...";
                var downloadLock = new SaveLock
                {
                    Guid = guid,
                    Direction = 1,
                    CreatedUtcUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                string localLockPath = Path.Combine(downloadSessionDir, playerName + ".lock");
                File.WriteAllText(localLockPath, JsonConvert.SerializeObject(downloadLock));

                // 6. Upload lock file to Azure; the lock's path is fixed for this cloud save, so another device may hold it
                try
                {
                    await GHApp.WithCloudGrantRetryAsync(containerClient, lockBlobPath, GHCloudAccess.Create, null,
                        c => c.UploadAsync(localLockPath, overwrite: false, cancellationToken: token), token);
                }
                catch (RequestFailedException lockEx) when (GHCloudRules.IsLockHeld(lockEx.Status, lockEx.ErrorCode))
                {
                    cleanupLockPath = null; /* Held by another device */
                    await ShowMessagePopupAsync("Download Locked", "An active Save Transfer session is currently locked on another device for this save name.", "OK", titleColor: GHColors.Red);
                    throw new OperationCanceledException("Download aborted: active lock on another device.");
                }

                // 7. Download lock file and check GUID (in-memory â€” no disk write needed)
                PopupStatusLabel.Text = "Verifying download lock...";
                SaveLock downloadedLock = JsonConvert.DeserializeObject<SaveLock>(await DownloadCloudTextAsync(containerClient, lockBlobPath, lockReadClient, token));
                if (downloadedLock == null || downloadedLock.Guid != guid)
                {
                    throw new Exception("Download lock verification failed. Race condition detected.");
                }

                PopupProgressBar.Progress = 0.2;

                // 8. Check source files exist at Azure
                PopupStatusLabel.Text = "Verifying cloud file existence...";
                string cloudManifestPath = $"{cloudFolder}/{playerName}.json";
                string cloudSavePath = $"{cloudFolder}/{playerName}";
                string cloudBupPath = $"{cloudFolder}/{playerName}.bup";
                string cloudTokenPath = $"{cloudFolder}/{playerName}{GHConstants.SaveFileTrackingSuffix}";
                Dictionary<string, BlobClient> readClients = await containerClient.GetBlobsAsync(
                    new List<string> { cloudManifestPath, cloudSavePath, cloudBupPath, cloudTokenPath }, GHCloudAccess.Read, token);
                var manifestExists = await GHApp.WithCloudGrantRetryAsync(containerClient, cloudManifestPath, GHCloudAccess.Read, readClients[cloudManifestPath],
                    c => c.ExistsAsync(token), token);
                if (!manifestExists.Value) throw new Exception("Save manifest does not exist in the cloud.");

                // 9. Download and verify manifest
                PopupStatusLabel.Text = "Downloading manifest...";
                string tempManifestPath = Path.Combine(tempDir, playerName + ".json");
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudManifestPath, GHCloudAccess.Read, readClients[cloudManifestPath],
                    c => c.DownloadToAsync(tempManifestPath, token), token);
                var manifest = JsonConvert.DeserializeObject<SaveManifest>(File.ReadAllText(tempManifestPath));
                if (manifest == null) throw new Exception("Could not parse cloud manifest.");

                // 10. Check version compatibility
                PopupStatusLabel.Text = "Verifying version compatibility...";
                bool compatible = manifest.SaveVersion == GHApp.GHVersionNumber ? true :
                    (GHApp.GHVersionNumber > manifest.SaveVersion ? GHApp.GHVersionCompatibility <= manifest.SaveVersion :
                    manifest.SaveVersionCompatibility <= GHApp.GHVersionNumber);
                if (!compatible)
                {
                    // FIX-D5: human-readable version strings instead of raw numbers
                    string cloudVer = string.IsNullOrEmpty(manifest.AppVersion) ? manifest.SaveVersion.ToString() : manifest.AppVersion;
                    string localVer = GHApp.GHVersionString;
                    throw new Exception(
                        $"The cloud save was created with GnollHack {cloudVer}, which is not compatible with the installed version {localVer}. " +
                        "Please update the app before downloading this save.");
                }

                PopupProgressBar.Progress = 0.4;

                // 11. Download files
                PopupStatusLabel.Text = "Downloading save files...";
                string tempSavePath = Path.Combine(tempDir, playerName);
                await GHApp.WithCloudGrantRetryAsync(containerClient, cloudSavePath, GHCloudAccess.Read, readClients[cloudSavePath],
                    c => c.DownloadToAsync(tempSavePath, token), token);

                if (manifest.HasBackupSaveFile)
                {
                    PopupStatusLabel.Text = "Downloading backup save...";
                    string tempBupPath = Path.Combine(tempDir, playerName + ".bup");
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudBupPath, GHCloudAccess.Read, readClients[cloudBupPath],
                        c => c.DownloadToAsync(tempBupPath, token), token);
                }

                if (manifest.HasTrackingFile)
                {
                    PopupStatusLabel.Text = "Downloading tracking token...";
                    string tempTokPath = Path.Combine(tempDir, playerName + GHConstants.SaveFileTrackingSuffix);
                    await GHApp.WithCloudGrantRetryAsync(containerClient, cloudTokenPath, GHCloudAccess.Read, readClients[cloudTokenPath],
                        c => c.DownloadToAsync(tempTokPath, token), token);
                }

                PopupProgressBar.Progress = 0.6;

                // 12. Check for non-corruption — verify save, backup, and token (FIX-D4)
                PopupStatusLabel.Text = "Checking file integrity...";
                FileInfo dlSaveFi = new FileInfo(tempSavePath);
                if (dlSaveFi.Length != manifest.SaveFile.FileLength) throw new Exception("Save file size mismatch.");
                string dlSaveSha = "";
                using (var sha = SHA256.Create())
                {
                    using (var fs = File.OpenRead(tempSavePath))
                    {
                        dlSaveSha = Convert.ToBase64String(sha.ComputeHash(fs));
                    }
                }
                if (dlSaveSha != manifest.SaveFile.Sha256) throw new Exception("Save file checksum mismatch.");

                if (manifest.HasBackupSaveFile && manifest.BackupFile != null)
                {
                    string tempBupPath2 = Path.Combine(tempDir, playerName + ".bup");
                    FileInfo dlBupFi = new FileInfo(tempBupPath2);
                    if (dlBupFi.Length != manifest.BackupFile.FileLength) throw new Exception("Backup save file size mismatch.");
                    string dlBupSha = "";
                    using (var sha = SHA256.Create())
                    {
                        using (var fs = File.OpenRead(tempBupPath2))
                        {
                            dlBupSha = Convert.ToBase64String(sha.ComputeHash(fs));
                        }
                    }
                    if (dlBupSha != manifest.BackupFile.Sha256) throw new Exception("Backup save file checksum mismatch.");
                }

                if (manifest.HasTrackingFile && manifest.TrackingToken != null)
                {
                    string tempTokPath2 = Path.Combine(tempDir, playerName + GHConstants.SaveFileTrackingSuffix);
                    FileInfo dlTokFi = new FileInfo(tempTokPath2);
                    if (dlTokFi.Length != manifest.TrackingToken.FileLength) throw new Exception("Tracking token size mismatch.");
                    string dlTokSha = "";
                    using (var sha = SHA256.Create())
                    {
                        using (var fs = File.OpenRead(tempTokPath2))
                        {
                            dlTokSha = Convert.ToBase64String(sha.ComputeHash(fs));
                        }
                    }
                    if (dlTokSha != manifest.TrackingToken.Sha256) throw new Exception("Tracking token checksum mismatch.");
                }

                bool dlValidated = GHApp.GnollHackService.ValidateSaveFile(tempSavePath, out string dlValidateMsg);
                if (!dlValidated)
                {
                    validationFailed = true;
                    throw new Exception(dlValidateMsg);
                }

                ulong dlVer = 0, dlCompat = 0;
                uint dlFlags = 0;
                long dlTimeStamp = 0;
                if (!GHApp.GnollHackService.GetSaveFileInfo(tempSavePath, out dlVer, out dlCompat, out dlFlags, out dlTimeStamp, out _, out _, out _))
                {
                    validationFailed = true;
                    throw new Exception("Could not read save statistics.");
                }
                bool dlTracked = ((GHSaveFlags)dlFlags & GHSaveFlags.FileTrackValid) != 0 && ((GHSaveFlags)dlFlags & GHSaveFlags.NonTrackingMask) == 0;
                if (dlTracked != manifest.HasTrackingFile)
                {
                    validationFailed = true;
                    throw new Exception("Tracked status mismatch.");
                }

                // FIX-D1: Copy files to save folder BEFORE consuming the tracking token.
                // If the copy fails the token is still intact; if the token is consumed first
                // and the copy then fails, the token is permanently lost.

                // 15. Copy to save folder
                PopupStatusLabel.Text = "Copying files to local save folder...";
                if (!Directory.Exists(saveDir)) AppUtils.CheckCreateDirectory(saveDir);
                File.Copy(tempSavePath, localSaveFile, true);
                if (manifest.HasBackupSaveFile)
                {
                    File.Copy(Path.Combine(tempDir, playerName + ".bup"), localBackupFile, true);
                }
                else
                {
                    // Copy save as backup .bup
                    File.Copy(tempSavePath, localBackupFile, true);
                }

                PopupProgressBar.Progress = 0.8;

                // 13 & 14. Save file tracking token handling (after local copy is safe)
                if (manifest.HasTrackingFile)
                {
                    PopupStatusLabel.Text = "Consuming tracking token...";
                    string tempTokPath = Path.Combine(tempDir, playerName + GHConstants.SaveFileTrackingSuffix);
                    if (!File.Exists(tempTokPath)) throw new Exception("Downloaded tracking token file is missing.");

                    bool platformUsesTracking = GHApp.IsSaveFileTrackingNeeded;

                    if (platformUsesTracking)
                    {
                        // Copy token to save folder
                        File.Copy(tempTokPath, Path.Combine(saveDir, playerName + GHConstants.SaveFileTrackingSuffix), true);
                    }
                    else
                    {
                        // Consume tracking token on GnollHack Server
                        // Prefer the timestamp stored in the manifest (set by the uploader from the native C library);
                        // fall back to what we read from the downloaded file via LibGetSaveFileInfo.
                        long timeStamp = manifest.SaveTimeStamp != 0 ? manifest.SaveTimeStamp : dlTimeStamp;
                        if (timeStamp == 0)
                            throw new Exception("Cannot consume tracking token: save file timestamp is 0.");
                        SendResult loadResult = await GHApp.SendSaveFileTrackingLoadRequest(this, timeStamp, Path.Combine(tempDir, playerName), dlSaveFi.Length, dlSaveSha, GHApp.SilentMessageValue);
                        if (!loadResult.IsSuccess)
                        {
                            // Token consumption failed but local save is already placed — warn and continue
                            Debug.WriteLine("Token consumption failed: " + loadResult.Message);
                            await ShowMessagePopupAsync("Tracking Warning",
                                "The save was downloaded successfully, but the tracking token could not be registered with the server: " + loadResult.Message +
                                "\nThe game is playable but may not count as a tracked session.",
                                "OK");
                        }
                        else
                        {
                            File.Delete(tempTokPath);
                        }
                    }
                }

                // FIX-D2: Azure cloud cleanup is isolated in its own try-catch.
                // By this point the local save is safely in place; cloud cleanup failures
                // are non-fatal — warn the user rather than reporting "Download Failed".
                try
                {
                    // 16. Delete the files from Azure Blob Storage
                    PopupStatusLabel.Text = "Cleaning files in cloud...";
                    List<string> deletePaths = new List<string> { cloudManifestPath, cloudSavePath };
                    if (manifest.HasBackupSaveFile)
                    {
                        deletePaths.Add(cloudBupPath);
                    }
                    if (manifest.HasTrackingFile)
                    {
                        deletePaths.Add(cloudTokenPath);
                    }
                    await DeleteCloudBlobsAsync(containerClient, deletePaths, token);

                    // 17. Verify deletion and delete lock
                    PopupStatusLabel.Text = "Confirming deletion and removing lock...";
                    bool clean = true;
                    List<GHCloudItem> remBlobs = await containerClient.ListAsync($"{cloudFolder}/", false, token);
                    foreach (GHCloudItem remBlob in remBlobs)
                    {
                        if (!remBlob.IsPrefix && !remBlob.Name.EndsWith(".lock"))
                        {
                            clean = false;
                            break;
                        }
                    }

                    if (!clean)
                    {
                        Debug.WriteLine("Cloud cleanup incomplete: some files remained in " + cloudFolder);
                    }

                    await DeleteCloudBlobsAsync(containerClient, new List<string> { lockBlobPath }, CancellationToken.None);

                    // 18. Move manifest to the per-session download subdirectory as a log
                    try
                    {
                        string finalManifestLog = Path.Combine(downloadSessionDir, playerName + ".json");
                        File.Move(tempManifestPath, finalManifestLog);
                    }
                    catch (Exception moveEx)
                    {
                        Debug.WriteLine("Could not move manifest to download log: " + moveEx.Message);
                    }

                    // 19. Final cleanup
                    if (File.Exists(tempSavePath)) File.Delete(tempSavePath);
                    if (File.Exists(Path.Combine(tempDir, playerName + ".bup"))) File.Delete(Path.Combine(tempDir, playerName + ".bup"));
                    if (Directory.GetFiles(tempDir).Length > 0)
                        Debug.WriteLine("Warning: tempDir not fully cleared.");
                }
                catch (Exception cloudCleanEx)
                {
                    Debug.WriteLine("Post-download cloud cleanup warning: " + cloudCleanEx.Message);
                    await ShowMessagePopupAsync("Cleanup Notice",
                        "Your save file was downloaded successfully. However, the cloud copy could not be fully removed. " +
                        "It will appear again in the cloud list next time you open Save Transfer, and can be deleted then.",
                        "OK");
                }
                PopupProgressBar.Progress = 1.0;
                PopupStatusLabel.Text = "Transfer successful.";
                await Task.Delay(1000);
                PopupGrid.IsVisible = false;

                await ShowMessagePopupAsync("Success", "Save file was downloaded successfully.", "OK");
            }
            catch (OperationCanceledException)
            {
                PopupGrid.IsVisible = false;
                await CleanUpDownloadFailAsync(containerClient, cleanupLockPath, tempDir, downloadSessionDir);
                await ShowMessagePopupAsync("Cancelled", "Save download was cancelled.", "OK");
            }
            catch (Exception ex)
            {
                PopupGrid.IsVisible = false;
                await CleanUpDownloadFailAsync(containerClient, cleanupLockPath, tempDir, downloadSessionDir);
                if (validationFailed)
                {
                    bool deleteCloudSave = await AppUtils.DisplayMessageBox(
                        this,
                        "Validation Failed",
                        "Download succeeded, but the validation of the downloaded save file failed: " + ex.Message + "\n\nDo you want to delete this invalid save game from cloud storage?",
                        "Yes",
                        "No"
                    );
                    if (deleteCloudSave)
                    {
                        await DeleteInvalidSaveAsync(cloudFile);
                    }
                }
                else
                {
                    await AppUtils.DisplayMessageBox(this, "Download Failed", "Error during save file download: " + GetCloudErrorText(ex), "OK");
                }
            }
            finally
            {
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
                _isProcessing = false;
                UpdateButtons();
                await RefreshListAsync();
            }
        }

        /// <summary>
        /// Attempts to find and prepare a clean temp directory. Tries the base path first, then
        /// transfer_temp2, transfer_temp3, â€¦ up to transfer_temp10, returning the first directory
        /// that can be emptied successfully. The returned directory is guaranteed to exist and be empty.
        /// </summary>
        private async Task<string> FindUsableTempDirectoryAsync(string baseDir)
        {
            string baseName = baseDir; // e.g. .../transfer_temp
            for (int suffix = 0; suffix <= 10; suffix++)
            {
                string candidate = suffix == 0 ? baseName : baseName + suffix.ToString();
                try
                {
                    if (Directory.Exists(candidate))
                    {
                        // Try recursive delete first
                        try
                        {
                            Directory.Delete(candidate, true);
                        }
                        catch
                        {
                            await Task.Delay(300);
                            try
                            {
                                Directory.Delete(candidate, true);
                            }
                            catch
                            {
                                // Last resort: delete files one by one, clearing attributes first
                                foreach (string f in Directory.GetFiles(candidate))
                                {
                                    try
                                    {
                                        File.SetAttributes(f, FileAttributes.Normal);
                                        File.Delete(f);
                                    }
                                    catch { /* best effort */ }
                                }
                            }
                        }
                    }

                    // (Re-)create the directory
                    AppUtils.CheckCreateDirectory(candidate);

                    // Accept this directory only if it is now empty
                    if (Directory.GetFiles(candidate).Length == 0)
                    {
                        if (suffix > 0)
                            Debug.WriteLine($"FindUsableTempDirectory: using fallback '{candidate}' (base was locked).");
                        return candidate;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"FindUsableTempDirectory: candidate '{candidate}' failed: {ex.Message}");
                }
            }

            // Should never reach here, but guarantee a result
            Debug.WriteLine("FindUsableTempDirectory: all candidates failed, falling back to base dir.");
            AppUtils.CheckCreateDirectory(baseName);
            return baseName;
        }

        private async Task CleanUpDownloadFailAsync(IGHCloudContainer containerClient, string lockBlobPath, string tempDir, string downloadSessionDir = null)
        {
            try
            {
                // Delete Azure lock
                if (containerClient != null && lockBlobPath != null)
                    await DeleteCloudBlobsAsync(containerClient, new List<string> { lockBlobPath }, CancellationToken.None);

                // Clean temp directory
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);

                // Clean the per-session download subdirectory if one was created
                if (downloadSessionDir != null && Directory.Exists(downloadSessionDir))
                    Directory.Delete(downloadSessionDir, true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("CleanUpDownloadFailAsync error: " + GetCloudErrorText(ex));
            }
        }

        /* Names of the blobs in a listing, without virtual folder prefixes */
        private static List<string> GetBlobNames(List<GHCloudItem> items)
        {
            List<string> names = new List<string>();
            if (items == null)
                return names;
            foreach (GHCloudItem item in items)
            {
                if (!item.IsPrefix && !string.IsNullOrEmpty(item.Name))
                    names.Add(item.Name);
            }
            return names;
        }

        /* Deletes the given blobs, if present, with one grant request for the group */
        private static async Task DeleteCloudBlobsAsync(IGHCloudContainer container, List<string> paths, CancellationToken token)
        {
            if (paths == null || paths.Count == 0)
                return;
            Dictionary<string, BlobClient> deleteClients = await container.GetBlobsAsync(paths, GHCloudAccess.Delete, token);
            foreach (string path in paths)
            {
                BlobClient granted;
                deleteClients.TryGetValue(path, out granted);
                await GHApp.WithCloudGrantRetryAsync(container, path, GHCloudAccess.Delete, granted,
                    c => c.DeleteIfExistsAsync(cancellationToken: token), token);
            }
        }

        /* Reads a small blob, such as a manifest or a lock, as UTF-8 text */
        private static async Task<string> DownloadCloudTextAsync(IGHCloudContainer container, string path, BlobClient granted, CancellationToken token)
        {
            return await GHApp.WithCloudGrantRetryAsync(container, path, GHCloudAccess.Read, granted, async c =>
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    await c.DownloadToAsync(ms, token);
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }, token);
        }

        /* Error text for the player; an Azure error is reduced to its status and error code, because its full text may carry a SAS URL */
        private static string GetCloudErrorText(Exception ex)
        {
            RequestFailedException requestFailed = ex as RequestFailedException;
            if (requestFailed != null)
            {
                return "Cloud storage request failed (status " + requestFailed.Status
                    + (string.IsNullOrEmpty(requestFailed.ErrorCode) ? "" : ", " + requestFailed.ErrorCode) + ").";
            }
            return ex.Message;
        }

        /// <summary>
        /// Builds a compact, human-readable description of a save file for use in prompts.
        /// Format: (CharDesc, LocDesc, Turn:N, ModeDesc[, Wizard mode / Explore mode / Casual mode])
        /// Any empty or zero-value fields are omitted.
        /// </summary>
        private static string BuildSaveInfoString(string charDesc, string locDesc, string modeDesc, long turnCount, uint saveFlags)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrWhiteSpace(charDesc)) parts.Add(charDesc.Trim());
            //if (!string.IsNullOrWhiteSpace(locDesc))  parts.Add(locDesc.Trim());
            if (turnCount > 0)                         parts.Add("Turn:" + turnCount);
            //if (!string.IsNullOrWhiteSpace(modeDesc))  parts.Add(modeDesc.Trim());
            var ghFlags = (GHSaveFlags)saveFlags;
            
            if ((ghFlags & GHSaveFlags.FileTrackValid) != 0)
                parts.Add("Tracked");
            else
                parts.Add("Untracked");

            if ((ghFlags & GHSaveFlags.NonScoring) != 0) 
                parts.Add("Non-scoring");
            if ((ghFlags & GHSaveFlags.TournamentMode) != 0) 
                parts.Add("Tournament");

            if ((ghFlags & GHSaveFlags.DebugMode)   != 0) 
                parts.Add("Wizard");
            else if ((ghFlags & GHSaveFlags.ExploreMode) != 0) 
                parts.Add("Explore");

            if ((ghFlags & (GHSaveFlags.CasualMode | GHSaveFlags.ModernMode)) == (GHSaveFlags.CasualMode | GHSaveFlags.ModernMode))
                parts.Add("Casual mode");
            else if ((ghFlags & GHSaveFlags.CasualMode) != 0)
                parts.Add("Reloadable mode");
            else if ((ghFlags & GHSaveFlags.ModernMode) != 0)
                parts.Add("Modern mode");
            else 
                parts.Add("Classic mode");

            return string.Join(", ", parts);
        }

        /* Gamepad focus: the save rows, the transfer mode picker, Transfer and Close; the rows are added after each
           scan, the first row taking the focus after the first one, and the focus otherwise kept. The progress popup
           has its Cancel button. B cancels the transfer in the popup or closes the page as Escape does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();
        private bool _gamepadListFilled = false;

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddPicker(TransferModePicker, null);
            main.AddButton(ActionButton);
            main.AddButton(CloseButton);
            main.ScrollView = GHGamepadPageNavigator.FindScrollViewAncestor(SavesLayout);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };

            GHGamepadPageNavigator.Layer layer = _gamepadNavigator.AddOverlay(() => PopupGrid.IsVisible);
            layer.AddButton(PopupCancelButton);
            layer.Back = () =>
            {
                if (PopupCancelButton.IsEnabled)
                    PopupCancelButton_Clicked(PopupCancelButton, EventArgs.Empty);
                return true;
            };
        }

        /* Called once SavesLayout is enabled, so that the first row is available for the initial focus */
        private void RefillGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.Clear();
            main.AddRowButtons(SavesLayout);
            main.AddPicker(TransferModePicker, null);
            main.AddButton(ActionButton);
            main.AddButton(CloseButton);
            if (!_gamepadListFilled || main.Focus.FocusIndex < 0)
                main.FocusInitial();
            _gamepadListFilled = true;
            _gamepadNavigator.RefreshVisuals();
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
            Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false
#else
            Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false
#endif
            ) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }
}



