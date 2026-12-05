using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using GnollHackX.Controls;
#endif

namespace GnollHackX
{
    /* The Gnoll Overseer: the environment data and AI snapshot it receives, and its terms consent */
    public static partial class GHApp
    {
        public static OverseerEnvironmentData GetEnvironmentData()
        {
            var data = new OverseerEnvironmentData();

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
            long UsedManagedMemInBytes = GHApp.GetUsedManagedMemoryInBytes();
            long UsedManagedMemInMB = UsedManagedMemInBytes == -1 ? -1 : UsedManagedMemInBytes / (1024 * 1024);
            
            int fmodMemCur = -1, fmodMemMax = -1;
            if (GHApp.FmodService != null)
                GHApp.FmodService.GetStats(out fmodMemCur, out fmodMemMax);
            long UsedSoundMemInMB = fmodMemCur == -1 ? -1 : fmodMemCur / (1024 * 1024);
            
            ulong UsedBitmapMemInBytes = GHApp.UsedBitmapBytes;
            long UsedBitmapMemInMB = (long)UsedBitmapMemInBytes / (1024 * 1024);

            long TotalPlayTime = GHApp.RealPlayTime;
            long CurrentPlayTime = GHApp.AggregateSessionPlayTime;

            data.StringData["Platform"] = DeviceInfo.Platform.ToString();
            data.StringData["OSVersion"] = DeviceInfo.VersionString;
            data.StringData["DeviceModel"] = manufacturer + " " + DeviceInfo.Model;
            data.StringData["GHVersion"] = GHApp.GHVersionString;
            data.StringData["GHVersionId"] = GHApp.GHVersionId;
            data.StringData["GHConfiguration"] = GHApp.GHDebug ? "Debug" : "Release";
            data.StringData["PortVersion"] = AppUtils.GetPortVersionString();
            data.StringData["PortBuild"] = AppUtils.GetPortBuildString();
            data.StringData["PortConfiguration"] = GHApp.IsDebug ? "Debug" : "Release";
            data.StringData["PackagingModel"] = GHApp.IsPackaged ? "Packaged" : "Unpackaged";
            data.StringData["Culture"] = System.Globalization.CultureInfo.CurrentCulture?.EnglishName ?? "";
            data.StringData["FMODVersion"] = GHApp.FMODVersionString;
            data.StringData["SkiaVersion"] = GHApp.SkiaVersionString;
            data.StringData["FrameworkVersion"] = GHApp.FrameworkVersionString;
            data.StringData["UIFrameworkVersion"] = (GHApp.IsMaui ? ".NET MAUI " : "XF ") + GHApp.UIFrameworkVersionString;
#if GNH_AVALONIA
            data.StringData["AvaloniaVersion"] = GHApp.AvaloniaVersionString ?? "";
            data.StringData["AvaloniaMauiVersion"] = GHApp.AvaloniaMauiVersionString ?? "";
#endif
            data.StringData["Compiler"] = GHApp.IsLLVM ? "LLVM" : GHApp.IsCoreCLR ? "Crossgen2" : GHApp.IsiOS ? "Clang" : GHApp.IsWindows ? "Standard" : "Mono AOT";
            data.StringData["RuntimeVersion"] = GHApp.RuntimeVersionString;
            data.StringData["GPUBackend"] = GHApp.GPUBackend ?? "";
            data.StringData["Timestamp"] = DateTime.UtcNow.ToString("O");

            data.LongData["TotalMemoryMB"] = (long)TotalMemInMB;
            data.LongData["UsedMemoryMB"] = UsedMemInMB;
            data.LongData["FreeDiskSpaceGB"] = (long)FreeDiskSpaceInGB;
            data.LongData["TotalDiskSpaceGB"] = (long)TotalDiskSpaceInGB;
            data.LongData["UsedManagedMemoryMB"] = UsedManagedMemInMB;
            data.LongData["UsedSoundMemoryMB"] = UsedSoundMemInMB;
            data.LongData["UsedBitmapMemoryMB"] = UsedBitmapMemInMB;
            data.LongData["TotalPlayTimeSeconds"] = TotalPlayTime;
            data.LongData["CurrentPlayTimeSeconds"] = CurrentPlayTime;
            
            long cacheSize = GHApp.CurrentGPUCacheSize;
            data.LongData["GPUCacheSizeMB"] = cacheSize >= 0 ? (cacheSize / 1024 / 1024) : -1;
            
            CacheUsageInfo cacheUsage = GHApp.CurrentGPUCacheUsage;
            data.LongData["GPUCacheUsageMB"] = cacheUsage.MaxResourceBytes >= 0 ? (cacheUsage.MaxResourceBytes / 1024 / 1024) : -1;
            data.IntData["GPUCacheUsageResources"] = cacheUsage.MaxResources >= 0 ? cacheUsage.MaxResources : -1;

            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                data.LongData["GameDurationSeconds"] = curGame.GamePlayTime;
                data.LongData["SessionPlayTimeSeconds"] = curGame.SessionPlayTime;
                data.IntData["PendingResponses"] = curGame.ResponseQueue?.Count ?? 0;
            }

            data.BoolData["IsBeta"] = GHApp.IsBeta;
            data.BoolData["IsPlaytest"] = GHApp.IsPlaytest;
            data.BoolData["DeveloperMode"] = GHApp.DeveloperMode;
            data.BoolData["LowLevelLogging"] = GHApp.LowLevelLogging;
            data.BoolData["ScreenLogging"] = GHApp.ScreenLogging;
            data.BoolData["FrameTimeProfiler"] = GHApp.IsFrameTimeProfilerOn;
            data.BoolData["DebugLogMessages"] = GHApp.DebugLogMessages;
            data.BoolData["KeyboardConnected"] = GHApp.IsKeyboardConnected;
            data.BoolData["enableClientTools"] = GHApp.OverseerEnableClientTools;
            data.BoolData["enableGameActions"] = GHApp.OverseerEnableGameActions;

            return data;
        }

        /// <summary>
        /// Generates an AI snapshot and returns its text with LF line endings.
        /// The game thread produces the snapshot on its next poll, so this can be awaited from any thread.
        /// </summary>
        /// <returns>The untruncated snapshot text and the full path of its file, or null if there is no
        /// running game, the game thread does not answer within GHConstants.AiSnapshotTimeoutMs, or the
        /// native side refuses or fails.</returns>
        public static async Task<AiSnapshotResult> GenerateAiSnapshotTextAsync()
        {
            GHGame curGame = CurrentGHGame;
            if (curGame == null)
                return null;

            /* Earlier snapshot files are left for the startup wipe, since a share target may still be reading one */
            Task<string> request = curGame.RequestAiSnapshotPathAsync();
            Task finished = await Task.WhenAny(request, Task.Delay(GHConstants.AiSnapshotTimeoutMs));
            if (finished != request)
            {
                curGame.WithdrawAiSnapshotRequest(request);
                return null;
            }

            string textpath = await request;
            if (string.IsNullOrEmpty(textpath))
                return null;

            /* The native side returns the sysconf path, which is relative to the GnollHack directory */
            if (!Path.IsPathRooted(textpath))
                textpath = Path.Combine(GHPath, textpath);
            /* sysconf writes the path with forward slashes, which the Windows share API rejects */
            textpath = Path.GetFullPath(textpath);
            if (!File.Exists(textpath))
                return null;

            /* The C runtime writes CRLF on Windows; TruncateSnapshotForLlm() splits on LF */
            string text = File.ReadAllText(textpath).Replace("\r\n", "\n").Replace('\r', '\n');
            return new AiSnapshotResult(text.Trim(), textpath);
        }

        /// <summary>
        /// Asks the Overseer server which Terms of Service version it requires.
        /// Known is false when the server could not be asked or gave no usable answer;
        /// Version is null when the server enforces no Terms.
        /// </summary>
        public static async Task<(bool Known, string Version)> GetOverseerTermsVersionAsync()
        {
            string url = OverseerAddress + GHConstants.OverseerTermsVersionPath;
            try
            {
#if DEBUG
                using (var httpClient = UIUtils.CreateHttpClientForUrl(url, TimeSpan.FromSeconds(5)))
#else
                using (var httpClient = new HttpClient() { Timeout = TimeSpan.FromSeconds(5) })
#endif
                {
                    using (var response = await httpClient.GetAsync(url))
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                            return (false, null);

                        string json = await response.Content.ReadAsStringAsync();
                        var result = Newtonsoft.Json.Linq.JObject.Parse(json);
                        Newtonsoft.Json.Linq.JToken token;
                        if (!result.TryGetValue("version", out token))
                            return (false, null);

                        string version = (string)token;
                        if (string.IsNullOrWhiteSpace(version))
                            version = null;
                        return (true, version);
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("GetOverseerTermsVersionAsync failed: " + ex.Message);
                return (false, null);
            }
        }

        /* The server's answer, kept for the rest of the app run; a failed check is retried at the next opening */
        private static bool _overseerTermsVersionChecked = false;
        private static string _overseerTermsRequiredVersion = null;

        /// <summary>
        /// Makes sure the player has agreed to the Gnoll Overseer Terms and AI data sharing before
        /// anything is sent to Overseer, asking with <see cref="QueryOverseerTermsConsent"/> when needed.
        /// Returns false if the player cancels.
        /// </summary>
        public static async Task<bool> EnsureOverseerTermsAcceptedAsync(ContentPage contentPage, MessagePopupView messagePopup)
        {
            bool known;
            string version;
            if (_overseerTermsVersionChecked)
            {
                known = true;
                version = _overseerTermsRequiredVersion;
            }
            else
            {
                messagePopup.ShowNonBlockingPopup("Gnoll Overseer Terms", "Checking the Terms of Service... Please wait.");
                try
                {
                    (known, version) = await GetOverseerTermsVersionAsync();
                }
                finally
                {
                    messagePopup.HideNonBlockingPopup();
                }
                if (known)
                {
                    _overseerTermsRequiredVersion = version;
                    _overseerTermsVersionChecked = true;
                }
            }

            string accepted = OverseerTermsAcceptedVersion ?? "";
            if (known && version == null)
                return true; /* The server enforces no Terms */
            if (known && version == accepted)
                return true;
            if (!known && accepted != "")
                return true; /* The server asks inside Overseer if it needs a newer version */

            bool agreed = await QueryOverseerTermsConsent(contentPage, messagePopup);
            if (!agreed)
                return false;

            /* An unknown version never equals a server version, so the popup returns once the server names one */
            string acceptedVersion = known ? version : GHConstants.OverseerTermsUnknownVersion;
            OverseerTermsAcceptedVersion = acceptedVersion;
            Preferences.Set(GHConstants.OverseerTermsAcceptedVersionKey, acceptedVersion);
            return true;
        }

        private static MessagePopupView.PopupLink CreateLink(ContentPage contentPage, string text, string browserTitle, string url)
        {
            var linkSpan = new Span
            {
                Text = text,
                TextColor = GHColors.LightBlue,
                TextDecorations = TextDecorations.Underline,
                FontFamily = "Underwood"
            };

            Func<Task> open = () => OpenBrowser(contentPage, browserTitle, new Uri(url));
            var tapGestureRecognizer = new TapGestureRecognizer();
            tapGestureRecognizer.Tapped += async (s, e) =>
            {
                try
                {
                    await open();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
            };
            linkSpan.GestureRecognizers.Add(tapGestureRecognizer);
            return new MessagePopupView.PopupLink { Span = linkSpan, Open = open };
        }

        /* AI Data Processing Consent (Apple Guideline 5.1.2) */
        public static async Task<bool> QueryOverseerTermsConsent(ContentPage contentPage, MessagePopupView messagePopup)
        {
            var formattedConsentMessage = new FormattedString();
            formattedConsentMessage.Spans.Add(new Span
            {
                Text = "Gnoll Overseer is an AI assistant. When you use it, your chat messages, game data "
                + "and device information are sent to our server and processed by a third-party AI service "
                + "(OpenAI, Anthropic or Google). AI replies can be wrong."
                + Environment.NewLine + Environment.NewLine
                + "Your data is used only to generate responses. It is not used for advertising or sold."
                + Environment.NewLine + Environment.NewLine
                + "Please read the ",
                FontFamily = "Underwood"
            });

            MessagePopupView.PopupLink termsLink = CreateLink(contentPage, "Terms of Service", "Terms of Service", GHConstants.OverseerTermsOfServicePage);
            formattedConsentMessage.Spans.Add(termsLink.Span);
            formattedConsentMessage.Spans.Add(new Span { Text = " and the ", FontFamily = "Underwood" });
            MessagePopupView.PopupLink privacyLink = CreateLink(contentPage, "Privacy Policy", "Privacy Policy", GHConstants.OverseerPrivacyPolicyPage);
            formattedConsentMessage.Spans.Add(privacyLink.Span);

            formattedConsentMessage.Spans.Add(new Span
            {
                Text = "."
                + Environment.NewLine + Environment.NewLine
                + "By tapping I Agree, you confirm that you are at least 13 years old, and if you are under 18, "
                + "that your parent or guardian agrees to the Terms. You agree to the Gnoll Overseer Terms of Service.",
                FontFamily = "Underwood"
            });

            bool accepted = await messagePopup.ShowMessagePopupAsync(
                "Gnoll Overseer Terms and AI Data",
                formattedConsentMessage,
                new List<MessagePopupView.PopupLink> { termsLink, privacyLink },
                "I Agree",
                "Cancel");

            return accepted;
        }

        public static async Task ShowLegalLinksAsync(ContentPage contentPage, MessagePopupView messagePopup)
        {
            var formattedLegalMessage = new FormattedString();
            formattedLegalMessage.Spans.Add(new Span
            {
                Text = "Tap a document to read it." + Environment.NewLine + Environment.NewLine,
                FontFamily = "Underwood"
            });

            MessagePopupView.PopupLink overseerTermsLink = CreateLink(contentPage, "Gnoll Overseer Terms of Service", "Terms of Service", GHConstants.OverseerTermsOfServicePage);
            MessagePopupView.PopupLink overseerPrivacyLink = CreateLink(contentPage, "Gnoll Overseer Privacy Policy", "Privacy Policy", GHConstants.OverseerPrivacyPolicyPage);
            MessagePopupView.PopupLink appPrivacyLink = CreateLink(contentPage, "GnollHack App Privacy Policy", "Privacy Policy", GHConstants.GnollHackAppPrivacyPolicyPage);
            /* A half-height blank line between the links keeps them apart as tap targets */
            formattedLegalMessage.Spans.Add(overseerTermsLink.Span);
            formattedLegalMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine, FontFamily = "Underwood", FontSize = 8 });
            formattedLegalMessage.Spans.Add(overseerPrivacyLink.Span);
            formattedLegalMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine, FontFamily = "Underwood", FontSize = 8 });
            formattedLegalMessage.Spans.Add(appPrivacyLink.Span);

            await messagePopup.ShowMessagePopupAsync(
                "Legal",
                formattedLegalMessage,
                new List<MessagePopupView.PopupLink> { overseerTermsLink, overseerPrivacyLink, appPrivacyLink },
                "Close",
                focusFirstLink: true);
        }
    }

    public class OverseerEnvironmentData
    {
        public Dictionary<string, bool> BoolData { get; set; } = new Dictionary<string, bool>();
        public Dictionary<string, int> IntData { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, long> LongData { get; set; } = new Dictionary<string, long>();
        public Dictionary<string, double> DoubleData { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, string> StringData { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>
    /// An AI snapshot produced by GHApp.GenerateAiSnapshotTextAsync().
    /// </summary>
    public class AiSnapshotResult
    {
        /// <summary>The snapshot text with LF line endings, untruncated.</summary>
        public string Text { get; private set; }
        /// <summary>Full path of the snapshot text file.</summary>
        public string FilePath { get; private set; }

        public AiSnapshotResult(string text, string filePath)
        {
            Text = text;
            FilePath = filePath;
        }
    }
}
