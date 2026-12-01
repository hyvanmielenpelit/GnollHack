using System;
using System.Collections.Generic;

namespace GnollHackM
{
    /* The Windows GPU mode of --win-gpu and GNOLLHACK_WIN_GPU, apart from "default" and its synonym "avalonia",
       which choose no adapter: no adapter selection callback on Windows Avalonia, no ANGLE pre-initialization on
       WinUI 3. On WinUI 3 Auto pre-initializes nothing either; only Dedicated and Integrated force an adapter. */
    public enum GHWindowsGpuMode
    {
        Auto,
        Dedicated,
        Integrated,
    }

    /* The per-app Windows graphics preference: GpuPreference=1 is Integrated, 2 Dedicated; everything else,
       0 ("Let Windows decide") and no value included, is Unset */
    public enum GHWindowsGpuPreference
    {
        Unset,
        Integrated,
        Dedicated,
    }

    /* The Windows render adapter rules without DXGI, Avalonia or GHApp: the adapter choice of the Windows Avalonia
       selection callback and of the WinUI 3 ANGLE pre-initialization in its Dedicated and Integrated modes, its
       inputs' parsing, the rule of GHApp.InformAboutGPU, and when WinUI 3 writes Windows' per-app setting */
    public static class GHWindowsGpuChoice
    {
        private const string PreferenceKey = "GpuPreference";
        private const int PreferenceIntegratedValue = 1;
        private const int PreferenceDedicatedValue = 2;

        /* An index into adapterLuids (Avalonia's order); 0 when the wanted adapter is not in the list or its LUID
           is unknown, which is Avalonia's own choice. Integrated mode, and Auto with the Integrated preference,
           want the minimum-power adapter; every other case wants the high-performance one. */
        public static int ChooseIndex(IReadOnlyList<long> adapterLuids, GHWindowsGpuMode mode,
            GHWindowsGpuPreference preference, long? highPerformanceLuid, long? minimumPowerLuid)
        {
            if (adapterLuids == null || adapterLuids.Count == 0)
                return 0;

            long? wanted = WantedLuid(mode, preference, highPerformanceLuid, minimumPowerLuid);
            if (!wanted.HasValue)
                return 0;

            for (int i = 0; i < adapterLuids.Count; i++)
            {
                if (adapterLuids[i] == wanted.Value)
                    return i;
            }
            return 0;
        }

        /* The LUID the rule wants: minimum power for the Integrated mode, or Auto with the Integrated (Power saving)
           preference; high performance otherwise; null when that LUID is unknown */
        public static long? WantedLuid(GHWindowsGpuMode mode, GHWindowsGpuPreference preference,
            long? highPerformanceLuid, long? minimumPowerLuid)
        {
            if (mode == GHWindowsGpuMode.Integrated)
                return minimumPowerLuid;
            if (mode == GHWindowsGpuMode.Dedicated)
                return highPerformanceLuid;
            if (preference == GHWindowsGpuPreference.Integrated)
                return minimumPowerLuid;
            return highPerformanceLuid;
        }

        /* GHApp.GetActiveGPU's text: "Integrated", "Dedicated", anything else Unset; case-insensitive, trimmed */
        public static GHWindowsGpuPreference ParseActiveGpu(string activeGpu)
        {
            if (activeGpu == null)
                return GHWindowsGpuPreference.Unset;
            string trimmed = activeGpu.Trim();
            if (string.Equals(trimmed, "Integrated", StringComparison.OrdinalIgnoreCase))
                return GHWindowsGpuPreference.Integrated;
            if (string.Equals(trimmed, "Dedicated", StringComparison.OrdinalIgnoreCase))
                return GHWindowsGpuPreference.Dedicated;
            return GHWindowsGpuPreference.Unset;
        }

        /* GNOLLHACK_WIN_GPU on WinUI 3: false for "default" and "avalonia" (no selection at all); otherwise true with
           the mode: null or empty is Auto, an unknown word is Auto with unknown set; case-insensitive, trimmed. Of the
           true results only Dedicated and Integrated pre-initialize; GHAngleAdapterSelection records Windows' first
           adapter for Auto. */
        public static bool ShouldPreinitialize(string switchText, out GHWindowsGpuMode mode, out bool unknown)
        {
            mode = GHWindowsGpuMode.Auto;
            unknown = false;
            if (switchText == null)
                return true;
            string trimmed = switchText.Trim();
            if (trimmed.Length == 0)
                return true;
            if (string.Equals(trimmed, "default", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "avalonia", StringComparison.OrdinalIgnoreCase))
                return false;
            if (TryParseMode(trimmed, out mode))
                return true;
            mode = GHWindowsGpuMode.Auto;
            unknown = true;
            return true;
        }

        /* The data of the UserGpuPreferences value, such as "GpuPreference=2;" or
           "SwapEffectUpgradeEnable=1;GpuPreference=1;". Read as GHApp.GetActiveGPU reads it: the first entry whose
           key is exactly GpuPreference decides. Null, empty and unparsable data are Unset. */
        public static GHWindowsGpuPreference ParsePreferenceValue(string registryData)
        {
            if (string.IsNullOrEmpty(registryData))
                return GHWindowsGpuPreference.Unset;
            string[] entries = registryData.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < entries.Length; i++)
            {
                string[] parts = entries[i].Split(new char[] { '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || parts[0] != PreferenceKey)
                    continue;
                int value;
                if (!int.TryParse(parts[1], out value))
                    return GHWindowsGpuPreference.Unset;
                if (value == PreferenceIntegratedValue)
                    return GHWindowsGpuPreference.Integrated;
                if (value == PreferenceDedicatedValue)
                    return GHWindowsGpuPreference.Dedicated;
                return GHWindowsGpuPreference.Unset;
            }
            return GHWindowsGpuPreference.Unset;
        }

        /* Whether WinUI 3 writes Windows' High performance setting for its own value name: an unpackaged app (a
           packaged app's registry writes go to its private copy), not yet written for this value name, on a hybrid
           machine (both preference LUIDs known and different), with activeGpu, a GHApp.GetActiveGPU result, saying
           there is no value ("Not set", also an empty value) or no key ("Not found") */
        public static bool ShouldWriteDedicatedPreference(bool isPackaged, string activeGpu, bool alreadyWrittenForName,
            long? highPerformanceLuid, long? minimumPowerLuid)
        {
            if (isPackaged || alreadyWrittenForName)
                return false;
            if (!highPerformanceLuid.HasValue || !minimumPowerLuid.HasValue
                || highPerformanceLuid.Value == minimumPowerLuid.Value)
                return false;
            return activeGpu == "Not set" || activeGpu == "Not found";
        }

        /* "Unset", "Integrated", "Dedicated" */
        public static string PreferenceName(GHWindowsGpuPreference preference)
        {
            switch (preference)
            {
            case GHWindowsGpuPreference.Integrated:
                return "Integrated";
            case GHWindowsGpuPreference.Dedicated:
                return "Dedicated";
            default:
                return "Unset";
            }
        }

        /* "auto", "dedicated", "integrated", in any case, trimmed; false for anything else */
        public static bool TryParseMode(string text, out GHWindowsGpuMode mode)
        {
            mode = GHWindowsGpuMode.Auto;
            if (text == null)
                return false;
            string trimmed = text.Trim();
            if (string.Equals(trimmed, "auto", StringComparison.OrdinalIgnoreCase))
            {
                mode = GHWindowsGpuMode.Auto;
                return true;
            }
            if (string.Equals(trimmed, "dedicated", StringComparison.OrdinalIgnoreCase))
            {
                mode = GHWindowsGpuMode.Dedicated;
                return true;
            }
            if (string.Equals(trimmed, "integrated", StringComparison.OrdinalIgnoreCase))
            {
                mode = GHWindowsGpuMode.Integrated;
                return true;
            }
            return false;
        }

        /* "auto", "dedicated", "integrated" */
        public static string ModeName(GHWindowsGpuMode mode)
        {
            switch (mode)
            {
            case GHWindowsGpuMode.Dedicated:
                return "dedicated";
            case GHWindowsGpuMode.Integrated:
                return "integrated";
            default:
                return "auto";
            }
        }

        /* A LUID as Avalonia passes it, BitConverter.GetBytes of ((long)HighPart << 32) | LowPart; 0 for null or
           under 8 bytes */
        public static long LuidFromBytes(byte[] deviceLuid)
        {
            if (deviceLuid == null || deviceLuid.Length < 8)
                return 0;
            return BitConverter.ToInt64(deviceLuid, 0);
        }

        /* GHApp.InformAboutGPU's hardware part: true when the render adapter is integrated and a discrete one
           exists. renderIsIntegrated null (the adapter is unknown) keeps the registry rule on activeGpu, a
           GHApp.GetActiveGPU result: packaged, any preference but "Dedicated"; unpackaged, "Integrated" only. */
        public static bool ShouldInformAboutGpu(bool? renderIsIntegrated, bool discretePresent, bool isPackaged,
            string activeGpu)
        {
            if (renderIsIntegrated.HasValue)
                return renderIsIntegrated.Value && discretePresent;
            return isPackaged ? activeGpu != "Dedicated" : activeGpu == "Integrated";
        }
    }
}
