using System;
using System.Collections.Generic;
using System.Threading;

namespace GnollHackX
{
    /* One grip and the key the Steam Input layout sends for it, by Avalonia PhysicalKey name */
    public struct GHGamepadKeyBinding
    {
        public GHGamepadButton Button;
        public string KeyName;

        public GHGamepadKeyBinding(GHGamepadButton button, string keyName)
        {
            Button = button;
            KeyName = keyName;
        }
    }

    /* The keys GnollHack's Steam Input layout binds to the back grips. Steam, KWin and gamescope ignore F2-F5
       without modifiers, and GnollHack does unless the player binds them. Fallback lists replacement keys in order
       of preference. */
    public static class GHGamepadKeyMap
    {
        // WORKAROUND(WA-STEAM-0001): Steam Input's virtual gamepad has no back grips
        public static readonly GHGamepadKeyBinding[] Primary =
        {
            new GHGamepadKeyBinding(GHGamepadButton.L4, "F2"),
            new GHGamepadKeyBinding(GHGamepadButton.L5, "F3"),
            new GHGamepadKeyBinding(GHGamepadButton.R4, "F4"),
            new GHGamepadKeyBinding(GHGamepadButton.R5, "F5"),
        };

        public static readonly string[] Fallback = { "F6", "F7", "F9", "Insert", "Pause" };

        /* The keys of Primary as key identities, with no modifier */
        public static readonly IReadOnlyList<GHKeyIdentity> BridgeKeys = new GHKeyIdentity[]
        {
            GHKeyIdentity.FromNamed(GHNamedKey.F2, GHKeyModifiers.None, GHPhysicalKey.F2),
            GHKeyIdentity.FromNamed(GHNamedKey.F3, GHKeyModifiers.None, GHPhysicalKey.F3),
            GHKeyIdentity.FromNamed(GHNamedKey.F4, GHKeyModifiers.None, GHPhysicalKey.F4),
            GHKeyIdentity.FromNamed(GHNamedKey.F5, GHKeyModifiers.None, GHPhysicalKey.F5),
        };

        private static int _bridgeActive = 0;

        /* Whether the grip key bridge is running and takes BridgeKeys before key bindings do */
        public static bool BridgeActive
        {
            get { return Interlocked.CompareExchange(ref _bridgeActive, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _bridgeActive, value ? 1 : 0); }
        }

        public static bool TryGetButton(string keyName, out GHGamepadButton button)
        {
            foreach (GHGamepadKeyBinding binding in Primary)
            {
                if (string.Equals(binding.KeyName, keyName, StringComparison.Ordinal))
                {
                    button = binding.Button;
                    return true;
                }
            }
            button = GHGamepadButton.Count;
            return false;
        }
    }
}
