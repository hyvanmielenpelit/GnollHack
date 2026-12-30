using System.Collections.Generic;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Context menu: the context menu buttons the engine reports, and the other command shortcuts it reports:
       the quick wand and spell and the role's mouse click commands. */
    public sealed partial class GHGame
    {
        public readonly object _contextMenuDataLock = new object();
        public readonly List<ContextMenuButton> _contextMenuData = new List<ContextMenuButton>();

        public void ClearContextMenu()
        {
            //ContextLayout.Children.Clear();
            //ContextLayout.IsVisible = false;
            lock (_contextMenuDataLock)
            {
                _contextMenuData.Clear();
            }
        }
        public void AddContextMenu(AddContextMenuData data)
        {
            int cmddefchar = data.cmd_def_char;
            int cmdcurchar = data.cmd_cur_char;
            if (cmddefchar < 0)
                cmddefchar += 256; /* On this operating system, chars are signed chars; fix to positive values */
            if (cmdcurchar < 0)
                cmdcurchar += 256; /* On this operating system, chars are signed chars; fix to positive values */
            string icon_string = "";
            int LastPickedCmd = GHUtils.Meta('<');
            int OfferCmd = GHUtils.Meta('o');
            int PrayCmd = GHUtils.Meta('p');
            int DipCmd = GHUtils.Meta('d');
            int DigCmd = GHUtils.Ctrl('g');
            int SitCmd = GHUtils.Ctrl('s');
            int RideCmd = GHUtils.Meta('R');
            int UntrapCmd = GHUtils.Meta('u');
            //int PrevWepCmd = GHUtils.Meta(16);
            //int PickNStashCmd = ';';
            //if (cmddefchar == PickNStashCmd && !ShowPut2BagContextCommand)
            //    return; /* Do not add */
            //if (cmddefchar == PrevWepCmd && !ShowPrevWepContextCommand)
            //    return; /* Do not add */

            switch ((char)cmddefchar)
            {
                case 'a':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_CLOSE_DISPLAY: /* Next interesting / monster */
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETDIR: /* Next interesting / monster */
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS: /* Next interesting / monster */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.next.png";
                            break;
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GENERAL: /* Apply */
                        default:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.apply.png";
                            break;
                    }
                    break;
                case 'm':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS: /* Next interesting / monster */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.next.png";
                            break;
                        default:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.next.png";
                            break;
                    }
                    break;
                case 'A':
                case 'M':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS: /* Previous interesting / monster */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.previous.png";
                            break;
                        default:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.previous.png";
                            break;
                    }
                    break;
                case 'e':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.eat.png";
                    break;
                case 'l':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.loot.png";
                    break;
                case 'b':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.lootout.png";
                    break;
                case 'B':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.lootin.png";
                    break;
                case 'p':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.pay.png";
                    break;
                case ',':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.pickup.png";
                    break;
                case '<':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETDIR: /* Upwards */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.target-upwards.png";
                            break;
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.stairs-up.png";
                            break;
                        default:
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GENERAL:
                            if (data.target_text != null && data.target_text == "Pit")
                                icon_string = GHApp.AppResourceName + ".Assets.UI.arrow_up.png";
                            else
                                icon_string = GHApp.AppResourceName + ".Assets.UI.stairs-up.png";
                            break;
                    }
                    break;
                case '>':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETDIR: /* Downwards, or the steed under the rider */
                            if (data.cmd_text == "Steed")
                                icon_string = GHApp.AppResourceName + ".Assets.UI.ride.png";
                            else
                                icon_string = GHApp.AppResourceName + ".Assets.UI.target-downwards.png";
                            break;
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.stairs-down.png";
                            break;
                        default:
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GENERAL:
                            if (data.target_text != null && data.target_text == "Pit")
                                icon_string = GHApp.AppResourceName + ".Assets.UI.arrow_down.png";
                            else
                                icon_string = GHApp.AppResourceName + ".Assets.UI.stairs-down.png";
                            break;
                    }
                    break;
                case ':':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.lookhere.png";
                    break;
                case 'q':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.quaff.png";
                    break;
                case 'r':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.read.png";
                    break;
                case '.':
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETPOS: /* Pick position in getpos */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.select.png";
                            break;
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GETDIR: /* Self in getdir */
                            icon_string = GHApp.AppResourceName + ".Assets.UI.target-self.png";
                            break;
                        default:
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_GENERAL:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.wait.png";
                            break;
                    }
                    break;
                case (char)GHConstants.CancelChar:
                    switch (data.style)
                    {
                        case (int)context_menu_styles.CONTEXT_MENU_STYLE_CLOSE_DISPLAY:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.exit-to-map.png";
                            break;
                        default:
                            icon_string = GHApp.AppResourceName + ".Assets.UI.no.png";
                            break;
                    }
                    break;
                case 'C':
                    if (data.cmd_text == "Steed")
                        icon_string = GHApp.AppResourceName + ".Assets.UI.chatsteed.png";
                    else
                        icon_string = GHApp.AppResourceName + ".Assets.UI.chat.png";
                    break;
                case 'o':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.open.png";
                    break;
                case 'c':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.close.png";
                    break;
                case ';':
                    icon_string = GHApp.AppResourceName + ".Assets.UI.picktobag.png";
                    break;
                default:
                    if (cmddefchar == LastPickedCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.lastitem.png";
                    else if (cmddefchar == OfferCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.offer.png";
                    else if (cmddefchar == PrayCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.pray.png";
                    else if (cmddefchar == DipCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.dip.png";
                    else if (cmddefchar == DigCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.dig.png";
                    else if (cmddefchar == SitCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.sit.png";
                    else if (cmddefchar == UntrapCmd)
                        icon_string = GHApp.AppResourceName + ".Assets.UI.untrap.png";
                    else if (cmddefchar == RideCmd)
                    {
                        if (data.cmd_text == "Dismount")
                            icon_string = GHApp.AppResourceName + ".Assets.UI.dismount.png";
                        else
                            icon_string = GHApp.AppResourceName + ".Assets.UI.ride.png";
                    }
                    //else if (cmddefchar == PickNStashCmd)
                    //    icon_string = GHApp.AppResourceName + ".Assets.UI.picktobag.png";
                    //else if (cmddefchar == PrevWepCmd)
                    //    icon_string = GHApp.AppResourceName + ".Assets.UI.wield.png";
                    else
                        icon_string = GHApp.AppResourceName + ".Assets.UI.missing_icon.png";
                    break;
            }

            string sourcePath = "resource://" + icon_string;
            ContextMenuButton cmb = new ContextMenuButton(data.cmd_text, sourcePath, GHApp.GetCachedImageSourceBitmap(sourcePath, true), cmdcurchar, cmddefchar, data.target_text, data.style);
            //cmb.ImgSourcePath = "resource://" + icon_string;
            //cmb.Bitmap = GHApp.GetCachedImageSourceBitmap(cmb.ImgSourcePath, true);
            //cmb.LblText = data.cmd_text;
            //cmb.BtnCommand = cmdcurchar;
            lock (_contextMenuDataLock)
            {
                _contextMenuData.Add(cmb);
            }
        }

        public void ClientCallback_ClearContextMenu()
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ClearContextMenu);
            }
            ClearContextMenu();
            //RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ClearContextMenu));
        }

        public void ClientCallback_AddContextMenu(int cmd_def_char, int cmd_cur_char, int style, int glyph, string cmd_text, string target_text, int attr, int color)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.AddContextMenu, cmd_def_char, cmd_cur_char, style, glyph, cmd_text, target_text, attr, color);
            }

            AddContextMenuData data = new AddContextMenuData();
            data.cmd_def_char = cmd_def_char;
            data.cmd_cur_char = cmd_cur_char;
            data.style = style;
            data.glyph = glyph;
            data.cmd_text = cmd_text;
            data.target_text = target_text;
            data.attr = attr;
            data.color = color;
            //RequestQueue.Enqueue(new GHRequest(this, GHRequestType.AddContextMenu, data));
            AddContextMenu(data);
        }

        public readonly object _quickLock = new object();
        public int _quickWandGlyph = 0;
        public int _quickWandExceptionality = 0;
        public string _quickWandName = "";
        public int _quickSpellGlyph = 0;
        public int _quickSpellOtyp = 0;
        public string _quickSpellName = "";
        private int _roleRightClickCommand;
        private int _roleMiddleClickCommand;
        /* The mouse buttons' By Role commands for this game's role (NhGetPosMods); 0 until reported */
        public int RoleRightClickCommand { get { return Interlocked.CompareExchange(ref _roleRightClickCommand, 0, 0); } }
        public int RoleMiddleClickCommand { get { return Interlocked.CompareExchange(ref _roleMiddleClickCommand, 0, 0); } }
        /* A quick spell is set, as the game last reported */
        public bool HasQuickCastSpell { get { lock (_quickLock) { return _quickSpellOtyp > 0; } } }
        /* The quick spell's name, null while none is set */
        public string QuickCastSpellName { get { lock (_quickLock) { return _quickSpellOtyp > 0 && !string.IsNullOrEmpty(_quickSpellName) ? _quickSpellName : null; } } }
        public void SetQuickZapWand(int glyph, int exceptionality, string name)
        {
            lock (_quickLock)
            {
                _quickWandGlyph = glyph;
                _quickWandExceptionality = exceptionality;
                _quickWandName = name;
            }
        }

        public void SetQuickCastSpell(int glyph, int otyp, string name)
        {
            lock (_quickLock)
            {
                _quickSpellGlyph = glyph;
                _quickSpellOtyp = otyp;
                _quickSpellName = name;
            }
        }
    }
}
