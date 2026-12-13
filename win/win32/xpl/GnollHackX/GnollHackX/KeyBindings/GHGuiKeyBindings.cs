using System;

namespace GnollHackX
{
    /* Interface actions a key can run on the UI thread, outside the engine */
    public enum GHGuiAction
    {
        None = 0,
        GameMenu,
        ZoomIn,
        ZoomOut,
        ZoomReset,
        Minimap,
        ZoomInFine,     /* ZoomInOutInCurrentMode with isSmallChange: a tenth of the normal step */
        ZoomOutFine,
    }

    /* The names of interface actions in keymap.gnh: gui.<action> */
    public static class GHGuiKeyBindings
    {
        public const string Prefix = "gui.";

        private static readonly GHGuiAction[] _actions =
        {
            GHGuiAction.GameMenu,
            GHGuiAction.ZoomIn,
            GHGuiAction.ZoomOut,
            GHGuiAction.ZoomReset,
            GHGuiAction.Minimap,
            GHGuiAction.ZoomInFine,
            GHGuiAction.ZoomOutFine,
        };

        /* Every action except None, in display order */
        public static GHGuiAction[] AllActions
        {
            get { return (GHGuiAction[])_actions.Clone(); }
        }

        /* "gui.gamemenu" and so on; null for None or an unknown value */
        public static string ToName(GHGuiAction action)
        {
            switch (action)
            {
            case GHGuiAction.GameMenu: return "gui.gamemenu";
            case GHGuiAction.ZoomIn: return "gui.zoomin";
            case GHGuiAction.ZoomOut: return "gui.zoomout";
            case GHGuiAction.ZoomReset: return "gui.zoomreset";
            case GHGuiAction.Minimap: return "gui.minimap";
            case GHGuiAction.ZoomInFine: return "gui.zoominfine";
            case GHGuiAction.ZoomOutFine: return "gui.zoomoutfine";
            default:
                return null;
            }
        }

        /* Reads a full name such as "gui.zoomin", case-insensitively */
        public static bool TryParse(string name, out GHGuiAction action)
        {
            action = GHGuiAction.None;
            if (string.IsNullOrEmpty(name))
                return false;

            string trimmed = name.Trim();
            int i;
            for (i = 0; i < _actions.Length; i++)
            {
                if (string.Equals(trimmed, ToName(_actions[i]), StringComparison.OrdinalIgnoreCase))
                {
                    action = _actions[i];
                    return true;
                }
            }
            return false;
        }
    }
}
