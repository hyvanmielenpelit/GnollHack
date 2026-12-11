using SkiaSharp;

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

        //public SKRect Rect;
        public ContextMenuButton(string lblText, string imgSourcePath, SKImage bitmap, int btnCommand, int defCommand, string targetText)
        {
            LblText = lblText;
            ImgSourcePath = imgSourcePath;
            Bitmap = bitmap;
            BtnCommand = btnCommand;
            DefCommand = defCommand;
            TargetText = targetText;
            ShortcutText = GHUtils.ConstructShortcutText(btnCommand);
        }
    }
}
