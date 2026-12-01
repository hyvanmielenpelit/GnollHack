#if WINDOWS
using System;
using System.Diagnostics;
using GnollHackX;
using Microsoft.Win32;

namespace GnollHackM
{
    /* Windows' per-app graphics setting for the WinUI 3 app. On a hybrid machine an unpackaged build with no setting
       writes High performance (GpuPreference=2) for its own value name, once per value name, and records whether
       this process already sees the high-performance adapter first or needs a restart. The rule is
       GHWindowsGpuChoice.ShouldWriteDedicatedPreference. */
    public static class GHWindowsGpuPreferenceSetup
    {
        private const string UserGpuPreferencesKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        private const string DedicatedPreferenceData = "GpuPreference=2;";
        private const char NameSeparator = '|';
        private const string LogCategory = "gpu";

        private static bool _started = false;

        /* UI thread, at startup, before GHAngleAdapterSelection.EnsureSelected; the first call does the work and
           writes one "Windows GPU setting" log line; never throws */
        public static void EnsureDedicatedPreference()
        {
            if (_started)
                return;
            _started = true;

            string name = null;
            bool attempted = false;
            try
            {
                name = GHApp.GetGpuPreferenceValueName();
                if (string.IsNullOrEmpty(name))
                    return;
                string writtenNames = GHApp.GpuPreferenceWrittenNames;
                bool alreadyWrittenForName = ContainsName(writtenNames, name);
                long? highPerformanceLuid, minimumPowerLuid;
                GHDxgiAdapters.TryGetPreferenceLuids(out highPerformanceLuid, out minimumPowerLuid);
                string activeGpu = GHApp.GetActiveGPU();
                if (!GHWindowsGpuChoice.ShouldWriteDedicatedPreference(GHApp.IsPackaged, activeGpu, alreadyWrittenForName,
                    highPerformanceLuid, minimumPowerLuid))
                {
                    WriteLog("Windows GPU setting kept (" + (string.IsNullOrEmpty(activeGpu) ? "none" : activeGpu) + ")");
                    return;
                }

                attempted = true;
                GHApp.GpuPreferenceWrittenNames = AppendName(writtenNames, name);
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserGpuPreferencesKey))
                {
                    if (key == null)
                        throw new InvalidOperationException("the UserGpuPreferences key could not be opened");
                    key.SetValue(name, DedicatedPreferenceData, RegistryValueKind.String);
                }
                GHApp.GpuPreferenceWrittenThisSession = true;

                /* A new factory, as ANGLE creates when the first GL view loads */
                GHRenderAdapter first;
                bool discretePresent;
                bool appliesNow = GHDxgiAdapters.TryGetDefaultAdapter(Array.Empty<DeviceGPU>(), out first, out discretePresent)
                    && first != null && first.Luid == highPerformanceLuid.Value;
                GHApp.GpuPreferenceRestartNeeded = !appliesNow;
                WriteLog("Windows GPU setting written for " + name + (appliesNow ? ", applies now" : ", applies after restart"));
            }
            catch (Exception ex)
            {
                if (attempted && !GHApp.GpuPreferenceWrittenThisSession)
                {
                    GHApp.GpuPreferenceWriteFailedThisSession = true;
                    WriteLog("Windows GPU setting write failed: " + ex.Message);
                }
                else
                {
                    WriteLog("Windows GPU setting check failed: " + ex.Message);
                }
            }
        }

        private static bool ContainsName(string names, string name)
        {
            if (string.IsNullOrEmpty(names))
                return false;
            string[] parts = names.Split(NameSeparator);
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i], name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string AppendName(string names, string name)
        {
            return string.IsNullOrEmpty(names) ? name : names + NameSeparator + name;
        }

        private static void WriteLog(string line)
        {
            try
            {
                GHApp.MaybeWriteGHLog(line, addBreadcrumb: true, category: LogCategory);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }
    }
}
#endif
