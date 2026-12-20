using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;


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

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class VersionPage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage
    {
        private GamePage _gamePage = null;
        public VersionPage(GamePage gamePage)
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

            _gamePage = gamePage;
            InitializeGamepadNavigation();

            if (GHApp.DarkMode)
            {
                HeaderLabel.TextColor = GHColors.White;
                LongTitleLabel.TextColor = GHColors.White;
                LongLabel.TextColor = GHColors.White;
                foreach (View child in VersionInfoGrid.Children)
                {
                    if (child != null && child is Label)
                    {
                        Label label = (Label)child;
                        label.TextColor = GHColors.White;
                    }
                }
            }


            string compatstr = GHApp.GHVersionCompatibilityString;
            string replaycompatstr = GHApp.GHReplayCompatibilityString;
            string manufacturer = DeviceInfo.Manufacturer;
            if (manufacturer?.Length > 0)
                manufacturer = manufacturer.Substring(0, 1).ToUpper() + manufacturer.Substring(1);

            ulong TotalMemInMB = GHApp.TotalMemory / (1024 * 1024);
            long UsedMemInBytes = GHApp.GetUsedMemoryInBytes();
            long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
            ulong FreeDiskSpaceInBytes = GHApp.PlatformService.GetDeviceFreeDiskSpaceInBytes();
            ulong FreeDiskSpaceInGB = ((FreeDiskSpaceInBytes / 1024) / 1024) / 1024;
            ulong TotalDiskSpaceInBytes = GHApp.PlatformService.GetDeviceTotalDiskSpaceInBytes();
            ulong TotalDiskSpaceInGB = ((TotalDiskSpaceInBytes / 1024) / 1024) / 1024;
            long UsedManagedMemInBytes = GHApp.GetUsedManagedMemoryInBytes(); // GC.GetTotalMemory(false);
            long UsedManagedMemInMB = UsedManagedMemInBytes == -1 ? -1 : UsedManagedMemInBytes / (1024 * 1024);
            int fmodMemCur = -1, fmodMemMax = -1;
            var fmodService = GHApp.FmodService;
            if (fmodService != null)
                fmodService.GetStats(out fmodMemCur, out fmodMemMax);
            long UsedSoundMemInMB = fmodMemCur == -1 ? -1 : fmodMemCur / (1024 * 1024);
            ulong UsedBitmapMemInBytes = GHApp.UsedBitmapBytes;
            long UsedBitmapMemInMB = (long)UsedBitmapMemInBytes / (1024 * 1024);

            long TotalPlayTime = GHApp.RealPlayTime;
            long TotalPlayHours = TotalPlayTime / 3600;
            long TotalPlayMinutes = (TotalPlayTime % 3600) / 60;
            long TotalPlaySeconds = TotalPlayTime - TotalPlayHours * 3600 - TotalPlayMinutes * 60;

            long CurrentPlayTime = GHApp.AggregateSessionPlayTime;
            long CurrentPlayHours = CurrentPlayTime / 3600;
            long CurrentPlayMinutes = (CurrentPlayTime % 3600) / 60;
            long CurrentPlaySeconds = CurrentPlayTime - CurrentPlayHours * 3600 - CurrentPlayMinutes * 60;

            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                long GameDurationTime = curGame.GamePlayTime;
                long GameDurationHours = GameDurationTime / 3600;
                long GameDurationMinutes = (GameDurationTime % 3600) / 60;
                long GameDurationSeconds = GameDurationTime - GameDurationHours * 3600 - GameDurationMinutes * 60;
                GameDurationLabel.Text = GameDurationHours + " h " + GameDurationMinutes + " min " + GameDurationSeconds + " s";

                long SessionPlayTime = curGame.SessionPlayTime;
                long SessionPlayHours = SessionPlayTime / 3600;
                long SessionPlayMinutes = (SessionPlayTime % 3600) / 60;
                long SessionPlaySeconds = SessionPlayTime - SessionPlayHours * 3600 - SessionPlayMinutes * 60;
                SessionTimeLabel.Text = SessionPlayHours + " h " + SessionPlayMinutes + " min " + SessionPlaySeconds + " s";
            }
            else
            {
                GameDurationLabel.Text = "";
                GameDurationLabel.IsVisible = false;
                GameDurationTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(GameDurationLabel);
                VersionInfoGrid.Children.Remove(GameDurationTitleLabel);
                //VersionInfoGrid.RowDefinitions.Remove(GameDurationRowDefinition);
                GameDurationRowDefinition.Height = 0;

                SessionTimeLabel.Text = "";
                SessionTimeLabel.IsVisible = false;
                SessionTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(SessionTimeLabel);
                VersionInfoGrid.Children.Remove(SessionTitleLabel);
                //VersionInfoGrid.RowDefinitions.Remove(SessionPlayTimeRowDefinition);
                SessionPlayTimeRowDefinition.Height = 0;
            }

            /* Update GPU resource usage to latest value */
            if(_gamePage != null)
            {
                GHApp.CurrentGPUCacheUsage = _gamePage.GetPrimaryCanvasResourceCacheUsage();
            }

            string backend = GHApp.GPUBackend;
            if (backend != null)
            {
                GPUBackendLabel.Text = backend;
            }
            else
            {
                GPUBackendLabel.Text = "";
                GPUBackendLabel.IsVisible = false;
                GPUBackendTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(GPUBackendLabel);
                VersionInfoGrid.Children.Remove(GPUBackendTitleLabel);
                //VersionInfoGrid.RowDefinitions.Remove(GPUBackendRowDefinition);
                GPUBackendRowDefinition.Height = 0;
            }

            long cacheSize = GHApp.CurrentGPUCacheSize;
            if (cacheSize >= 0)
            {
                long TotalGPUCacheInBytes = cacheSize;
                long TotalGPUCacheInMB = (TotalGPUCacheInBytes / 1024) / 1024;
                GPUCacheSizeLabel.Text = TotalGPUCacheInMB + " MB";
            }
            else
            {
                GPUCacheSizeLabel.Text = "";
                GPUCacheSizeLabel.IsVisible = false;
                GPUCacheSizeTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(GPUCacheSizeLabel);
                VersionInfoGrid.Children.Remove(GPUCacheSizeTitleLabel);
                //VersionInfoGrid.RowDefinitions.Remove(GPUCacheSizeRowDefinition);
                GPUCacheSizeRowDefinition.Height = 0;
            }

            CacheUsageInfo cacheUsage = GHApp.CurrentGPUCacheUsage;
            int cacheUsageResources = cacheUsage.MaxResources;
            long cacheUsageBytes = cacheUsage.MaxResourceBytes;
            if (cacheUsageBytes >= 0 || cacheUsageResources >= 0)
            {
                string str = "";
                if(cacheUsageBytes >= 0)
                {
                    long TotalCacheUsageInBytes = cacheUsageBytes;
                    long TotalCacheUsageInMB = (TotalCacheUsageInBytes / 1024) / 1024;
                    str += TotalCacheUsageInMB + " MB";
                }
                if (cacheUsageResources >= 0)
                {
                    if (str != "")
                        str += " / ";
                    str += cacheUsageResources + " #";
                }
                GPUCacheUsageLabel.Text = str;
            }
            else
            {
                GPUCacheUsageLabel.Text = "";
                GPUCacheUsageLabel.IsVisible = false;
                GPUCacheUsageTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(GPUCacheUsageLabel);
                VersionInfoGrid.Children.Remove(GPUCacheUsageTitleLabel);
                //VersionInfoGrid.RowDefinitions.Remove(GPUCacheUsageRowDefinition);
                GPUCacheUsageRowDefinition.Height = 0;
            }

#if WINDOWS
            string winRTAssemblyVersion = GetAssemblyInformationalVersion(typeof(WinRT.AgileReference));
            WinRTLabel.Text = !string.IsNullOrEmpty(winRTAssemblyVersion) ? winRTAssemblyVersion : "?";

            string winUIAssemblyVersion = GetAssemblyFileVersion(typeof(Microsoft.UI.Xaml.Application));
            WinUILabel.Text = !string.IsNullOrEmpty(winUIAssemblyVersion) ? winUIAssemblyVersion : "?";

            string winSDKAssemblyVersion = GetAssemblyInformationalVersion(typeof(Windows.UI.Color));
            WinSDKLabel.Text = !string.IsNullOrEmpty(winSDKAssemblyVersion) ? winSDKAssemblyVersion : "?";

            //string winAppSDKAssemblyVersion = typeof(Microsoft.Windows.ApplicationModel.DynamicDependency.Bootstrap)?.Assembly?.GetName()?.Version?.ToString();
            // WORKAROUND(WA-WINUI-0010): ReleaseInfo throws in self-contained apps
            string winAppSDKAssemblyVersion = global::Microsoft.WindowsAppSDK.Release.Major + "." + global::Microsoft.WindowsAppSDK.Release.Minor + "."
                + global::Microsoft.WindowsAppSDK.Release.Patch + global::Microsoft.WindowsAppSDK.Release.FormattedVersionTag;
            WinAppSDKLabel.Text = !string.IsNullOrEmpty(winAppSDKAssemblyVersion) ? winAppSDKAssemblyVersion : "?";
#else
            WinRTLabel.Text = "";
            WinRTLabel.IsVisible = false;
            WinRTTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(WinRTLabel);
            VersionInfoGrid.Children.Remove(WinRTTitleLabel);
            WinRTRowDefinition.Height = 0;

            WinUILabel.Text = "";
            WinUILabel.IsVisible = false;
            WinUITitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(WinUILabel);
            VersionInfoGrid.Children.Remove(WinUITitleLabel);
            WinUIRowDefinition.Height = 0;

            WinSDKLabel.Text = "";
            WinSDKLabel.IsVisible = false;
            WinSDKTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(WinSDKLabel);
            VersionInfoGrid.Children.Remove(WinSDKTitleLabel);
            WinSDKRowDefinition.Height = 0;

            WinAppSDKLabel.Text = "";
            WinAppSDKLabel.IsVisible = false;
            WinAppSDKTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(WinAppSDKLabel);
            VersionInfoGrid.Children.Remove(WinAppSDKTitleLabel);
            WinAppSDKRowDefinition.Height = 0;
#endif

#if GNH_AVALONIA
            AvaloniaLabel.Text = !string.IsNullOrEmpty(GHApp.AvaloniaVersionString) ? GHApp.AvaloniaVersionString : "?";
            AvaloniaMauiLabel.Text = !string.IsNullOrEmpty(GHApp.AvaloniaMauiVersionString) ? GHApp.AvaloniaMauiVersionString : "?";
#else
            AvaloniaLabel.Text = "";
            AvaloniaLabel.IsVisible = false;
            AvaloniaTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(AvaloniaLabel);
            VersionInfoGrid.Children.Remove(AvaloniaTitleLabel);
            AvaloniaRowDefinition.Height = 0;

            AvaloniaMauiLabel.Text = "";
            AvaloniaMauiLabel.IsVisible = false;
            AvaloniaMauiTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(AvaloniaMauiLabel);
            VersionInfoGrid.Children.Remove(AvaloniaMauiTitleLabel);
            AvaloniaMauiRowDefinition.Height = 0;
#endif

            string gpuWindowsSetting = null;
#if WINDOWS || WINDOWS_AVALONIA
            if (GHApp.DeviceGPUs.Count > 1)
            {
                ActiveGPULabel.Text = GetActiveGPUText(out gpuWindowsSetting);
            }
            else
#endif
            {
                ActiveGPULabel.Text = "";
                ActiveGPULabel.IsVisible = false;
                ActiveGPUTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(ActiveGPULabel);
                VersionInfoGrid.Children.Remove(ActiveGPUTitleLabel);
                ActiveGPURowDefinition.Height = 0;
            }

            if (!string.IsNullOrEmpty(gpuWindowsSetting))
            {
                GPUWindowsSettingLabel.Text = gpuWindowsSetting;
            }
            else
            {
                GPUWindowsSettingLabel.Text = "";
                GPUWindowsSettingLabel.IsVisible = false;
                GPUWindowsSettingTitleLabel.IsVisible = false;
                VersionInfoGrid.Children.Remove(GPUWindowsSettingLabel);
                VersionInfoGrid.Children.Remove(GPUWindowsSettingTitleLabel);
                GPUWindowsSettingRowDefinition.Height = 0;
            }

            PortVersionLabel.Text = AppUtils.GetPortVersionString();
            PortBuildLabel.Text = AppUtils.GetPortBuildString();
#if GNH_AVALONIA
            PortVersionTitleLabel.Text = GHApp.PlatformDisplayName + " Version:";
            PortBuildTitleLabel.Text = GHApp.PlatformDisplayName + " Build:";
#else
            PortVersionTitleLabel.Text = GHApp.RuntimePlatform + " Port Version:";
            PortBuildTitleLabel.Text = GHApp.RuntimePlatform + " Port Build:";
#endif
            PortConfigurationTitleLabel.Text ="Port Configuration:";
            if (GHApp.IsBeta && (!GHApp.IsSteam || GHApp.IsPlaytest))
                PortVersionLabel.Text += " (Beta)";
            if (GHApp.IsPlaytest)
                PortBuildLabel.Text += " (Playtest)";

            GnollHackVersionLabel.Text = GHApp.GHVersionString;
            GnollHackConfigurationLabel.Text = GHApp.GHDebug ? "Debug" : "Release";
            PortConfigurationLabel.Text = GHApp.IsDebug ? "Debug" : "Release";
            PackagingModelLabel.Text = GHApp.IsPackaged ? "Packaged" : "Unpackaged";
            CultureLabel.Text = CultureInfo.CurrentCulture?.EnglishName; // + " / " + CultureInfo.InstalledUICulture.EnglishName + " / " + CultureInfo.CurrentUICulture.EnglishName;

            GnollHackCompatibilityLabel.Text = compatstr == "" ? "" : "From " + compatstr;
            GnollHackReplayCompatibilityLabel.Text = replaycompatstr == "" ? "" : "From " + replaycompatstr;
            FMODVersionLabel.Text = GHApp.FMODVersionString;
            SkiaVersionLabel.Text = GHApp.SkiaVersionString + " (# " + GHApp.SkiaSharpVersionString + ")";
            FrameworkVersionLabel.Text = GHApp.FrameworkVersionString;
            UIFrameworkVersionLabel.Text = (GHApp.IsMaui ? ".NET MAUI " : "XF ")
                + (!string.IsNullOrEmpty(GHApp.UIFrameworkFullVersionString) ? GHApp.UIFrameworkFullVersionString : GHApp.UIFrameworkVersionString);
#if WINDOWS || GNH_AVALONIA
            /* Desktop has more space, so can use non-abbreviated strings */
            string readyToRunMode = GnollHackX.Performance.GHPerformanceEnvironment.ReadReadyToRunMode();
            CompilerLabel.Text = readyToRunMode == "Full" ? "Crossgen2 R2R" : readyToRunMode == "Partial" ? "Crossgen2 R2R Partial"
                : readyToRunMode == "None" ? "RyuJIT" : "CoreCLR";
#elif GNH_MAUI && CORECLR
            /* Android JITs what is not precompiled; iOS cannot JIT and interprets it */
            string readyToRunMode = GnollHackX.Performance.GHPerformanceEnvironment.ReadReadyToRunMode();
            if (readyToRunMode == "Full" || readyToRunMode == "Partial")
                CompilerLabel.Text = "Crossgen2 R2R" + (readyToRunMode == "Partial" ? " P" : "")
                    + (GnollHackX.Performance.GHPerformanceEnvironment.ReadReadyToRunComposite() ? " C" : "")
                    + (GHApp.IsiOS ? "+" + (GHApp.IsiOS ? "I" : "RJ") : "");
            else if (readyToRunMode == "None")
                CompilerLabel.Text = GHApp.IsiOS ? "Interpreter" : "RyuJIT";
            else
                CompilerLabel.Text = "CoreCLR";
#elif GNH_MAUI
            CompilerLabel.Text = GHApp.IsLLVM ? "Mono AOT LLVM" : GHApp.IsAndroid && GHApp.IsDebug ? "Mono JIT" : "Mono AOT";
#else
            CompilerLabel.Text = GHApp.IsLLVM ? "LLVM" : GHApp.IsCoreCLR ? "Crossgen2" : GHApp.IsiOS ? "Clang" : GHApp.IsWindows ? "Standard" : "Mono AOT";
#endif
            RuntimeVersionLabel.Text = GHApp.RuntimeVersionString;
            PlatformLabel.Text = DeviceInfo.Platform + " " + DeviceInfo.VersionString;
#if WINDOWS || WINDOWS_AVALONIA
            CodePageLabel.Text = GHWindowsCodePage.FormatCodePages(GHWindowsCodePage.AnsiCodePage, GHWindowsCodePage.SystemAnsiCodePage);
#else
            CodePageLabel.Text = "";
            CodePageLabel.IsVisible = false;
            CodePageTitleLabel.IsVisible = false;
            VersionInfoGrid.Children.Remove(CodePageLabel);
            VersionInfoGrid.Children.Remove(CodePageTitleLabel);
            CodePageRowDefinition.Height = 0;
#endif
            DeviceLabel.Text = manufacturer + " " + DeviceInfo.Model;
            TotalMemoryLabel.Text = (UsedMemInMB >= 0 ? (UsedMemInMB+ " MB / ") : "") +  TotalMemInMB + " MB";
            DiskSpaceLabel.Text = FreeDiskSpaceInGB + " GB" + " / " + TotalDiskSpaceInGB + " GB";
            MemoryDistributionLabel.Text = "M " + (UsedManagedMemInMB >= 0 ? UsedManagedMemInMB.ToString() : "?")
                + ", S " + (UsedSoundMemInMB >= 0 ? UsedSoundMemInMB.ToString() : "?")
                + ", B " + UsedBitmapMemInMB
                + " MB";
            TotalPlayTimeLabel.Text = TotalPlayHours + " h " + TotalPlayMinutes + " min " + TotalPlaySeconds + " s";
            CurrentPlayTimeLabel.Text = CurrentPlayHours + " h " + CurrentPlayMinutes + " min " + CurrentPlaySeconds + " s";
            LongTitleLabel.Text = Environment.NewLine + "GnollHack Long Version Identifier:";
            LongLabel.Text = GHApp.GHVersionId;
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated: the margins from the background's border, the text size to fit the width */
                scaler.Keep(MainGrid, GHScaledParts.Margin);
                scaler.Keep(HeaderLabel, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                foreach (View v in VersionInfoGrid.Children)
                {
                    if (v is Label)
                        scaler.Keep(v, GHScaledParts.Font);
                }
                scaler.Keep(LongTitleLabel, GHScaledParts.Font);
                scaler.Keep(LongLabel, GHScaledParts.Font);
            });
        }

#if WINDOWS || WINDOWS_AVALONIA
        /* "<adapter in use> (<n> GPUs)", with the Windows setting (GetActiveGPU, or Not set) in windowsSetting: the
           adapter the GPU selection chose, else the default adapter; "<GetActiveGPU> (<n> GPUs)" and no
           windowsSetting when no adapter is known */
        private static string GetActiveGPUText(out string windowsSetting)
        {
            windowsSetting = null;
            string activeGPU = GHApp.GetActiveGPU();
            int count = GHApp.DeviceGPUs.Count;
            try
            {
                GHRenderAdapter render = null;
#if WINDOWS_AVALONIA
                if (!GHWindowsGpuSelection.TryGetRenderAdapter(out render, null))
                    render = null;
#else
                if (!GHAngleAdapterSelection.TryGetRenderAdapter(out render, null))
                    render = null;
#endif
                if (render == null)
                {
                    bool discretePresent;
                    DeviceGPU[] gpus = GHApp.DeviceGPUs.ToArray();
                    if (!GHDxgiAdapters.TryGetDefaultAdapter(gpus, out render, out discretePresent))
                        render = null;
                }
                if (render != null && !string.IsNullOrWhiteSpace(render.Name))
                {
                    windowsSetting = string.IsNullOrEmpty(activeGPU) ? "Not set" : activeGPU;
                    return render.Name.Trim() + " (" + count + " GPUs)";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            return activeGPU + " (" + count + " GPUs)";
        }
#endif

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

        public void ClosePage()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (CloseButton.IsEnabled)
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

        private async Task ClosePageAsync(bool playClickSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            if (playClickSound)
                AppUtils.PlayButtonClickedSound();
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
            _gamepadNavigator.Attach();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
        }

        /* Gamepad: A on Close, B closes the page as Escape does, Up/Down scroll the text by a line and LB/RB by a page */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.ScrollView = TextScrollView;
            main.ScrollsContent = true;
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
                Thickness margins = new Thickness();
                margins = LongLabel.Margin;

                double bordermargin = UIUtils.GetBorderWidth(bkgView.BorderStyle, width, height);
                MainGrid.Margin = new Thickness(bordermargin, 0, bordermargin, 0);
                double target_width = (Math.Min(width,
#if GNH_MAUI
                        TextScrollGrid.MaximumWidthRequest
#else
                        TextScrollGrid.WidthRequest
#endif
                    ) - MainGrid.Margin.Left - MainGrid.Margin.Right
                    - MainGrid.Padding.Left - MainGrid.Padding.Right - margins.Left - margins.Right);
                double scale = AppliedScreenScale;
                double newsize = (width >= height ? 13.5 : 14.5) * scale * Math.Min(1.0, target_width / (400 * scale));

                foreach (View v in VersionInfoGrid.Children)
                {
                    if (v is Label)
                    {
                        ((Label)v).FontSize = newsize;
                    }
                }
                LongTitleLabel.FontSize = newsize;
                LongLabel.FontSize = newsize;

                HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
            }
        }

#if WINDOWS
        private string GetAssemblyInformationalVersion(Type type)
        {
            return GetAssemblyInformationalVersion(type?.Assembly);
        }

        private string GetAssemblyInformationalVersion(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }

            return TrimVersion(assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        }

        private string GetAssemblyFileVersion(Type type)
        {
            return GetAssemblyFileVersion(type?.Assembly);
        }
        private string GetAssemblyFileVersion(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }

            return assembly?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ?? "";
        }

        private string TrimVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                return version;
            }

            var plusIndex = version.IndexOf('+');
            if (plusIndex > 0)
            {
                return version.Substring(0, plusIndex);
            }

            return version;
        }
#endif
    }
}
