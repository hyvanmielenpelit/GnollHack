using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
#if GNH_MAUI
using GnollHackM;
#endif
#if WINDOWS
using GnollHackM.Platforms.Windows;
#endif

namespace GnollHackX
{
    /* The mouse: the custom cursors and the mouse command choices */
    public static partial class GHApp
    {
        public static void LoadCustomCursor()
        {
#if WINDOWS
            try
            {
                string target_dir = Path.Combine(GHApp.GHPath, "windows_resources");
                AppUtils.CheckCreateDirectory(target_dir);

                bool useCursor64 = DisplayDensity >= 2.0f;
                string source_cursor_name = useCursor64 ? "custom-cursor-64.cur" : "custom-cursor-32.cur";
                string target_cursor_name = "used-cursor.cur";
                string target_cur_path = Path.Combine(target_dir, target_cursor_name);
                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    using (FileStream fileStream = File.OpenWrite(target_cur_path))
                    {
                        stream.CopyTo(fileStream);
                    }
                }

                var cursor = CursorUtilities.LoadCursor(target_cur_path);
                WindowsCursor = cursor;

                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                /* Info Cursor */
                source_cursor_name = useCursor64 ? "info-cursor-64.cur" : "info-cursor-32.cur";
                target_cursor_name = "used-info-cursor.cur";
                target_cur_path = Path.Combine(target_dir, target_cursor_name);
                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    using (FileStream fileStream = File.OpenWrite(target_cur_path))
                    {
                        stream.CopyTo(fileStream);
                    }
                }

                cursor = CursorUtilities.LoadCursor(target_cur_path);
                WindowsInfoCursor = cursor;

                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                if (Directory.Exists(target_dir))
                    Directory.Delete(target_dir);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#elif GNH_AVALONIA
            try
            {
                bool useCursor64 = DisplayDensity >= 2.0f;
                string source_cursor_name = useCursor64 ? "custom-cursor-64.cur" : "custom-cursor-32.cur";
                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    AvaloniaCursor = GnollHackM.GHAvaloniaCursors.FromCurStream(stream);
                }

                /* Info Cursor */
                source_cursor_name = useCursor64 ? "info-cursor-64.cur" : "info-cursor-32.cur";
                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    AvaloniaInfoCursor = GnollHackM.GHAvaloniaCursors.FromCurStream(stream);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#endif
        }

        public static readonly List<MouseCommandItem> MouseCommandItems = new List<MouseCommandItem>()
        {
            new MouseCommandItem("Default", (int)NhGetPosMods.Default),
            new MouseCommandItem("Off", (int)NhGetPosMods.ClickOff),
            new MouseCommandItem("Look", (int)NhGetPosMods.ClickLook),
            new MouseCommandItem("Move", (int)NhGetPosMods.ClickMove),
            new MouseCommandItem("Cast", (int)NhGetPosMods.ClickCast),
            new MouseCommandItem("Fire", (int)NhGetPosMods.ClickFire),
            new MouseCommandItem("Zap", (int)NhGetPosMods.ClickZap),
            new MouseCommandItem("Polearm", (int)NhGetPosMods.ClickPole),
        };
    }

    public class MouseCommandItem
    {
        public string DisplayName = "";
        public int Value = 0;
        public MouseCommandItem()
        {
        }
        public MouseCommandItem(string displayName, int value)
        {
            DisplayName = displayName;
            Value = value;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }
}
