using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Sentry: breadcrumbs, sessions, tags, caught exceptions, the crash context scope and startup milestones */
    public static partial class GHApp
    {
        public static void AddSentryBreadcrumb(string message, string category)
        {
#if SENTRY
            if (!string.IsNullOrWhiteSpace(message))
            {
                try
                {
                    SentrySdk.AddBreadcrumb(message, category);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
#endif
        }

#if SENTRY
        private const int SentrySessionFlushTimeoutMilliseconds = 1000;
#endif

        /* Ends the release-health session as exited; for an exit that runs AppDomain.ProcessExit, whose Sentry
           handler then sends it */
        public static void EndSentrySession()
        {
#if SENTRY
            try
            {
                SentrySdk.EndSession();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* Ends the session and waits for it to be sent, for an exit that kills the process at once */
        public static Task EndSentrySessionAndFlushAsync()
        {
#if SENTRY
            try
            {
                SentrySdk.EndSession();
                return SentrySdk.FlushAsync(TimeSpan.FromMilliseconds(SentrySessionFlushTimeoutMilliseconds));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
            return Task.CompletedTask;
        }

        public static void SetSentryTag(string key, string value)
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope => scope.SetTag(key, value));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* Callers pass a non-null value: see WA-SENTRY-0008 */
        public static void SetSentryExtra(string key, string value)
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope => scope.SetExtra(key, value));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        private static readonly GHCaughtExceptionPolicy _caughtExceptionPolicy = new GHCaughtExceptionPolicy();

        /* For the top-level catch of an async void method or lambda. Logs and leaves a breadcrumb; sends the
           first exception of each type from each source to Sentry as a handled warning, except cancellations.
           Never throws. */
        public static void ReportCaughtException(Exception ex, [CallerMemberName] string memberName = "", [CallerFilePath] string callerFilePath = "")
        {
            if (ex == null)
                return;
            try
            {
                string source = GHCaughtExceptionPolicy.FormatSource(callerFilePath, memberName);
                MaybeWriteGHLog(source + ": " + ex.GetType().Name + ": " + ex.Message, true, GHConstants.SentryGnollHackCaughtExceptionCategoryName);
                if (GHCaughtExceptionPolicy.IsCancellation(ex))
                    return;
                if (!_caughtExceptionPolicy.TryClaimReport(source, ex))
                    return;
#if SENTRY
                SentrySdk.CaptureException(ex, scope =>
                {
                    scope.Level = SentryLevel.Warning;
                    scope.SetTag(GHConstants.SentryTagCaughtIn, source);
                });
#endif
            }
            catch (Exception reportEx)
            {
                Debug.WriteLine(reportEx.Message);
            }
        }

#if SENTRY
        private static long _sentryCrashContextSequence = 0;

        private static string TruncateForSentryScope(string text)
        {
            if (text == null || text.Length <= GHConstants.MaxSentryScopeExtraLength)
                return text;
            /* Keep the leading characters: allocate_buffer_with_debug_buffers emits
               entry 1 (the newest) first, so truncating the tail drops the oldest. */
            return text.Substring(0, GHConstants.MaxSentryScopeExtraLength) + " [truncated]";
        }
#endif

        /* Called on the game thread from GUI_CMD_DEBUGLOG / DEBUGLOG_CRASH_CONTEXT.
           Writes the snapshot to the Sentry scope, which the SDK mirrors into the
           native crash reporter, so that a hard native crash carries it. Event-level
           extras set by impossible() and panic() take precedence over these, so those
           events keep their fresher values. */
        public static void UpdateSentryCrashContextScope(string crashContextString)
        {
#if SENTRY
            if (string.IsNullOrEmpty(crashContextString))
                return;

            try
            {
                string[] strs = crashContextString.Split('|');
                string debugBuffers = strs.Length > 1 ? TruncateForSentryScope(strs[1]) : null;
                string gameState = strs.Length > 2 ? TruncateForSentryScope(strs[2]) : null;
                long seq = Interlocked.Increment(ref _sentryCrashContextSequence);
                string stamp = "#" + seq + " at " + DateTime.UtcNow.ToString("o");

                SentrySdk.ConfigureScope(scope =>
                {
                    if (debugBuffers != null)
                        scope.SetExtra(GHConstants.SentryExtraDebugBuffers, debugBuffers);
                    if (gameState != null)
                        scope.SetExtra(GHConstants.SentryExtraGameState, gameState);
                    scope.SetExtra(GHConstants.SentryExtraCrashContextStamp, stamp);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        // WORKAROUND(WA-SENTRY-0008): The Android and iOS scope observers ignore a null extra
        /* Replaces, never removes: the SDK's native scope observer logs and returns
           early on a null value, so setting null would leave the previous, now stale,
           snapshot in the native scope. Always write a sentinel string instead. */
        public static void ClearSentryCrashContextScope()
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope =>
                {
                    scope.SetExtra(GHConstants.SentryExtraDebugBuffers, GHConstants.SentryNoGameRunningText);
                    scope.SetExtra(GHConstants.SentryExtraGameState, GHConstants.SentryNoGameRunningText);
                    scope.SetExtra(GHConstants.SentryExtraCrashContextStamp, GHConstants.SentryNoGameRunningText);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* Marks the scope at startup so that a later native crash report tells us
           whether scope sync reached the native layer at all. If this is present but
           the crash context snapshot is not, sync works and no snapshot was taken; if
           neither is present, sync itself is broken on this build. */
        public static void InitializeSentryScopeDiagnostics()
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope =>
                {
                    scope.SetExtra(GHConstants.SentryExtraScopeSyncCheck,
                                   "set at " + DateTime.UtcNow.ToString("o"));
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* The milestones every platform passes through after this handler is subscribed, latest first.
           AppCreate, Runtime, NativeLoaded, Activity, FirstDraw and Focused are Android-only, MauiBuilder,
           SentryInit, SentryDone and MauiAppBuilt come before the subscription, and MainActivity marks
           Activity after MainPage, so they do not set the phase. */
        private static readonly GHStartupMilestone[] _startupPhaseOrder =
        {
            GHStartupMilestone.MainMenu, GHStartupMilestone.StartUpTasks, GHStartupMilestone.MainPage,
            GHStartupMilestone.AppReady, GHStartupMilestone.CredentialsDone, GHStartupMilestone.Credentials,
            GHStartupMilestone.BaseAssets, GHStartupMilestone.AppInit
        };

        /* The scope is persisted, so an ANR or crash during startup names the furthest phase it reached */
        private static void OnStartupMilestoneReached(GHStartupMilestone milestone)
        {
#if SENTRY
            try
            {
                GHStartupTimeline timeline = GHStartupTimeline.Current;
                string phase = null;
                foreach (GHStartupMilestone candidate in _startupPhaseOrder)
                {
                    if (timeline.HasReached(candidate))
                    {
                        phase = candidate == GHStartupMilestone.MainMenu ? "done" : GHStartupTimeline.Name(candidate);
                        break;
                    }
                }
                string timings = timeline.FormatTimings();
                SentrySdk.ConfigureScope(scope =>
                {
                    if (phase != null)
                        scope.SetTag(GHConstants.SentryTagAppStartup, phase);
                    scope.SetExtra(GHConstants.SentryExtraStartupTiming, timings);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

#if GNH_MAUI && ANDROID
        /* An x86 device running the arm64 build through binary translation, as automated test farms do */
        private static void TagTranslatedProcess()
        {
            try
            {
                IList<string> abis = Android.OS.Build.SupportedAbis;
                string primaryAbi = abis != null && abis.Count > 0 ? abis[0] : null;
                System.Runtime.InteropServices.Architecture processArchitecture = RuntimeInformation.ProcessArchitecture;
                bool translated = primaryAbi != null && primaryAbi.StartsWith("x86", StringComparison.Ordinal)
                    && (processArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                        || processArchitecture == System.Runtime.InteropServices.Architecture.Arm);
                SetSentryTag(GHConstants.SentryTagDeviceTranslated, translated ? "yes" : "no");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }
#endif
    }
}
