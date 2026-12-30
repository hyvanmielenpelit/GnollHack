using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    public class ContextMenuButton
    {
        public readonly string LblText;
        public readonly string ImgSourcePath;
        public readonly SKImage Bitmap;
        public readonly int BtnCommand;
        public readonly int DefCommand;     /* the core's default, unmapped command character */
        public readonly string TargetText;  /* what the command acts on; may be null */
        public readonly string ShortcutText;
        public readonly int Sector;         /* the compass sector of the neighboring square it is for, 0-7 clockwise from north; or a GHGamepadFacing.ContextSector value */
        public readonly bool IsDirectionPrompt; /* Upwards, Downwards or Steed, or Self, which answer a direction prompt */

        //public SKRect Rect;
        public ContextMenuButton(string lblText, string imgSourcePath, SKImage bitmap, int btnCommand, int defCommand, string targetText, int style)
        {
            LblText = lblText;
            ImgSourcePath = imgSourcePath;
            Bitmap = bitmap;
            BtnCommand = btnCommand;
            DefCommand = defCommand;
            TargetText = targetText;
            Sector = GHGamepadFacing.GetContextMenuSector(style);
            IsDirectionPrompt = style == (int)context_menu_styles.CONTEXT_MENU_STYLE_GETDIR;
            ShortcutText = GHUtils.ConstructShortcutText(btnCommand);
        }
    }
}
