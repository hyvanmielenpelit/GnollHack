using System;
using System.Collections.Generic;
using System.Text;
using SkiaSharp;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net;


#if GNH_MAUI
using GnollHackM;
using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;

#if WINDOWS
using GnollHackM.Platforms.Windows;
using WinRT.Interop;
#endif
#else
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using System.Net.Http;
#endif

namespace GnollHackX
{
    public static class UIUtils
    {
        public static readonly SKColor ASCIIOutOfMapBoundsColor = new SKColor(32, 32, 32);

        private static readonly SKColor GHGray = new SKColor(128, 128, 128);
        private static readonly SKColor GHDarkGray = new SKColor(96, 96, 96);
        private static readonly SKColor GHVeryDarkGray = new SKColor(64, 64, 64);
        private static readonly SKColor GHVeryVeryDarkGray = new SKColor(32, 32, 32);
        private static readonly SKColor GHTitleGold = new SKColor(0xD4, 0xA0, 0x17);
        private static readonly SKColor GHRed = new SKColor(255, 64, 64);
        private static readonly SKColor GHDarkRed = new SKColor(224, 0, 0);
        private static readonly SKColor GHGreen = new SKColor(0, 255, 0);
        private static readonly SKColor GHRevertedBrightGreen = new SKColor(0, 160, 0);
        private static readonly SKColor GHDarkGreen = new SKColor(0, 192, 0);
        private static readonly SKColor GHBlue = new SKColor(112, 112, 255);
        private static readonly SKColor GHDarkBlue = new SKColor(64, 64, 255);
        private static readonly SKColor GHBrown = new SKColor(210, 128, 32);
        private static readonly SKColor GHDarkBrown = new SKColor(180, 92, 0);
        private static readonly SKColor GHBrightBlue = new SKColor(180, 200, 255);
        private static readonly SKColor GHCyan = new SKColor(133, 224, 224);
        private static readonly SKColor GHBrightCyan = new SKColor(165, 255, 255);
        private static readonly SKColor GHBrightCyanReverted = new SKColor(190, 255, 255);
        private static readonly SKColor GHBrightYellow = new SKColor(255, 255, 64);
        private static readonly SKColor GHDarkYellow = new SKColor(224, 224, 0);
        private static readonly SKColor GHVeryDarkYellow = new SKColor(116, 116, 0);
        private static readonly SKColor GHVeryVeryDarkYellow = new SKColor(96, 96, 0);
        private static readonly SKColor GHDarkOrange = new SKColor(136, 96, 0);
        private static readonly SKColor GHVeryDarkOrange = new SKColor(116, 76, 0);

        public static readonly SKColor GHSemiTransparentBlack = new SKColor(0 , 0, 0, 128);

        /* Gamepad focus: a gold background behind LabeledImageButton, RowImageButton and other highlighted views */
        public static readonly SKColor GamepadFocusBackgroundSKColor = new SKColor(0xFF, 0xBB, 0x00, 0x55);
        public static readonly Color GamepadFocusTintColor = Color.FromRgba(1.0, (double)0xBB / 255.0, 0.0, (double)0x40 / 255.0);
        public static readonly Color GamepadFocusRingColor = Color.FromRgba(1.0, (double)0xD2 / 255.0, (double)0x4D / 255.0, (double)0xE6 / 255.0);
        public static readonly Color GamepadFocusBackgroundColor = Color.FromRgba(1.0, (double)0xBB / 255.0, 0.0, (double)0x55 / 255.0);
        public static readonly Color GamepadDescriptionBackgroundColor = Color.FromRgba(0.0, 0.0, 0.0, 0.5);

        public static readonly SKColorFilter MapHighlightColorFilter = SKColorFilter.CreateLighting(new SKColor(255, 255, 255), new SKColor(10, 10, 10));
        public static readonly SKColorFilter LookHighlightColorFilter = SKColorFilter.CreateLighting(new SKColor(255, 245, 255), new SKColor(10, 0, 10));
        public static readonly SKColor TargetingAreaHarmfulFillColor = new SKColor(213, 94, 0, 72);
        public static readonly SKColor TargetingAreaHarmfulEdgeColor = new SKColor(240, 120, 30, 235);
        public static readonly SKColor TargetingAreaCharmFillColor = new SKColor(86, 180, 233, 64);
        public static readonly SKColor TargetingAreaCharmEdgeColor = new SKColor(110, 195, 245, 235);
        public static readonly bool TargetingAreaEdgesShown = false; /* Outline around a targeting area's fill */
        public static readonly SKColor TargetingWarningBadgeColor = new SKColor(240, 228, 66);
        public static readonly SKColor TargetingWarningBadgeInkColor = new SKColor(40, 32, 0);

        public const int TargetingPulseSteps = 6;
        public const int TargetingPulseCycleMs = 1200;

        /* Creatures in a targeting area pulse between two strengths of these tints */
        public static readonly SKColorFilter[] TargetingHostileColorFilters = CreateTargetingPulseFilters(
            new SKColor(255, 190, 160), new SKColor(255, 160, 120), new SKColor(70, 20, 0), new SKColor(110, 36, 0));
        public static readonly SKColorFilter[] TargetingFriendlyColorFilters = CreateTargetingPulseFilters(
            new SKColor(255, 245, 190), new SKColor(255, 245, 190), new SKColor(80, 70, 0), new SKColor(130, 115, 0));
        public static readonly SKColorFilter[] TargetingCharmColorFilters = CreateTargetingPulseFilters(
            new SKColor(200, 225, 255), new SKColor(200, 225, 255), new SKColor(0, 30, 70), new SKColor(0, 50, 110));

        public const int GamepadAimPulseSteps = 16;
        public const int GamepadAimPulseCycleMs = 2400;

        /* The gamepad's aimed or faced creature: red when A attacks it, a slight green when A chats with it. Each
           breathes from a trace of the tint, which leaves the creature's own colors visible, to the full tint. */
        public static readonly SKColorFilter[] GamepadAimHostileColorFilters = CreateLightingPulseFilters(GamepadAimPulseSteps,
            new SKColor(255, 238, 232), new SKColor(255, 150, 130), new SKColor(18, 0, 0), new SKColor(90, 0, 0));
        public static readonly SKColorFilter[] GamepadAimChatColorFilters = CreateLightingPulseFilters(GamepadAimPulseSteps,
            new SKColor(242, 255, 242), new SKColor(200, 255, 200), new SKColor(0, 8, 0), new SKColor(0, 36, 0));

        /* Index into a gamepad aim pulse array: eases from the trace to the full tint and back once per cycle */
        public static int GetGamepadAimPulseStep(int tickCountMs)
        {
            int phase = (tickCountMs & int.MaxValue) % GamepadAimPulseCycleMs;
            double strength = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * phase / GamepadAimPulseCycleMs);
            return (int)Math.Round(strength * (GamepadAimPulseSteps - 1));
        }

        private static SKColorFilter[] CreateTargetingPulseFilters(SKColor mulFrom, SKColor mulTo, SKColor addFrom, SKColor addTo)
        {
            return CreateLightingPulseFilters(TargetingPulseSteps, mulFrom, mulTo, addFrom, addTo);
        }

        private static SKColorFilter[] CreateLightingPulseFilters(int steps, SKColor mulFrom, SKColor mulTo, SKColor addFrom, SKColor addTo)
        {
            SKColorFilter[] filters = new SKColorFilter[steps];
            int i;
            for (i = 0; i < steps; i++)
            {
                float t = (float)i / (steps - 1);
                filters[i] = SKColorFilter.CreateLighting(LerpColor(mulFrom, mulTo, t), LerpColor(addFrom, addTo, t));
            }
            return filters;
        }

        private static SKColor LerpColor(SKColor from, SKColor to, float t)
        {
            return new SKColor(
                (byte)(from.Red + (to.Red - from.Red) * t + 0.5f),
                (byte)(from.Green + (to.Green - from.Green) * t + 0.5f),
                (byte)(from.Blue + (to.Blue - from.Blue) * t + 0.5f));
        }

        /* Index into a pulse filter array: rises through all steps and falls back once per TargetingPulseCycleMs */
        public static int GetTargetingPulseStep(int tickCountMs)
        {
            int half = TargetingPulseCycleMs / 2;
            int phase = (tickCountMs & int.MaxValue) % TargetingPulseCycleMs;
            int rising = phase < half ? phase : TargetingPulseCycleMs - 1 - phase;
            return Math.Min(TargetingPulseSteps - 1, rising * TargetingPulseSteps / half);
        }
        public static readonly SKColorFilter HighlightColorFilter = SKColorFilter.CreateLighting(new SKColor(255, 255, 255), new SKColor(20, 20, 20));
        public static readonly SKColorFilter GrayedColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                            {
                                0.21f, 0.72f, 0.07f, 0, 0,
                                0.21f, 0.72f, 0.07f, 0, 0,
                                0.21f, 0.72f, 0.07f, 0, 0,
                                0,     0,     0,     1, 0
                            });
        /* Worn icon tint in the inventory; the dark one is also the background of a container's item count circle */
        public static readonly SKColor InventoryLightWornColor = SKColors.SaddleBrown.WithAlpha(160);
        public static readonly SKColor InventoryDarkWornColor = SKColors.Gray.WithAlpha(160);
        public static readonly SKColorFilter InventoryLightWornColorFilter = SKColorFilter.CreateBlendMode(InventoryLightWornColor, SKBlendMode.SrcIn);
        public static readonly SKColorFilter InventoryLightUnwornColorFilter = SKColorFilter.CreateBlendMode(SKColors.SaddleBrown.WithAlpha(96), SKBlendMode.SrcIn);
        public static readonly SKColorFilter InventoryLightInactiveColorFilter = SKColorFilter.CreateBlendMode(SKColors.SaddleBrown.WithAlpha(48), SKBlendMode.SrcIn);
        public static readonly SKColorFilter InventoryDarkWornColorFilter = SKColorFilter.CreateBlendMode(InventoryDarkWornColor, SKBlendMode.SrcIn);
        public static readonly SKColorFilter InventoryDarkUnwornColorFilter = SKColorFilter.CreateBlendMode(SKColors.Gray.WithAlpha(96), SKBlendMode.SrcIn);
        public static readonly SKColorFilter InventoryDarkInactiveColorFilter = SKColorFilter.CreateBlendMode(SKColors.Gray.WithAlpha(48), SKBlendMode.SrcIn);

        public static SKColor NHColor2SKColor(int nhclr, int attr)
        {
            return NHColor2SKColorCore(nhclr, attr, false, false);
        }
        public static SKColor NHColor2SKColorCore(int nhclr, int attr, bool revertblackwhite, bool isselected)
        {
            SKColor res;
            if (isselected)
                res = revertblackwhite ? SKColors.DarkGray : SKColors.LightGray;
            else
                res = revertblackwhite ? SKColors.Black : SKColors.White;

            bool usealtcolors = (attr & (int)MenuItemAttributes.AltColors) != 0;
            switch ((NhColor)nhclr)
            {
                case NhColor.CLR_BLACK:
                    if(isselected)
                        res = revertblackwhite ? SKColors.Gray : GHVeryDarkGray;
                    else
                        res = revertblackwhite ? SKColors.White : GHDarkGray;
                    break;
                case NhColor.CLR_RED:
                    if (isselected)
                        res = revertblackwhite ? SKColors.DarkRed : GHDarkRed;
                    else
                        res = revertblackwhite ? SKColors.Red : GHRed;
                    break;
                case NhColor.CLR_GREEN:
                    if (isselected)
                        res = revertblackwhite ? SKColors.DarkGreen : GHDarkGreen;
                    else
                        res = revertblackwhite ? SKColors.Green : GHGreen;
                    break;
                case NhColor.CLR_BROWN:
                    if (usealtcolors)
                        res = GHTitleGold;
                    else
                    {
                        if (isselected)
                            res = revertblackwhite ? GHDarkBrown : GHDarkBrown;
                        else
                            res = revertblackwhite ? SKColors.Brown : GHBrown;
                    }
                    break;
                case NhColor.CLR_BLUE:
                    if (isselected)
                        res = revertblackwhite ? SKColors.DarkBlue : GHDarkBlue;
                    else
                        res = revertblackwhite ? SKColors.Blue : GHBlue;
                    break;
                case NhColor.CLR_MAGENTA:
                    if (isselected)
                        res = SKColors.DarkMagenta;
                    else
                        res = SKColors.Magenta;
                    break;
                case NhColor.CLR_CYAN:
                    if (isselected)
                        res = SKColors.DarkCyan;
                    else
                        res = SKColors.Cyan;
                    break;
                case NhColor.CLR_GRAY:
                    if (usealtcolors)
                    {
                        if (isselected)
                            res = revertblackwhite ? GHDarkGray : GHVeryDarkGray;
                        else
                            res = revertblackwhite ? GHGray : GHDarkGray;
                    }
                    else
                    {
                        if (isselected)
                            res = revertblackwhite ? GHVeryDarkGray : SKColors.Gray;
                        else
                            res = revertblackwhite ? GHDarkGray : SKColors.LightGray;
                    }
                    break;
                case NhColor.NO_COLOR:
                    break;
                case NhColor.CLR_ORANGE:
                    if (isselected)
                        res = revertblackwhite ? GHVeryDarkOrange : SKColors.DarkOrange;
                    else
                        res = revertblackwhite ? GHDarkOrange : SKColors.Orange;
                    break;
                case NhColor.CLR_BRIGHT_GREEN:
                    if (isselected)
                        res = revertblackwhite ? SKColors.Green : GHGreen;
                    else
                        res = revertblackwhite ? GHRevertedBrightGreen : SKColors.LightGreen;
                    break;
                case NhColor.CLR_YELLOW:
                    if (isselected)
                        res = revertblackwhite ? GHVeryVeryDarkYellow : GHDarkYellow;
                    else
                        res = revertblackwhite ? GHVeryDarkYellow : SKColors.Yellow;
                    break;
                case NhColor.CLR_BRIGHT_BLUE:
                    if (isselected)
                        res = revertblackwhite ? SKColors.Blue : GHBlue;
                    else
                        res = revertblackwhite ? SKColors.LightBlue : GHBrightBlue;
                    break;
                case NhColor.CLR_BRIGHT_MAGENTA:
                    if (isselected)
                        res = SKColors.Pink;
                    else
                        res = SKColors.LightPink;
                    break;
                case NhColor.CLR_BRIGHT_CYAN:
                    if (isselected)
                        res = revertblackwhite ? SKColors.Cyan : GHCyan;
                    else
                        res = revertblackwhite ? GHBrightCyanReverted : GHBrightCyan;
                    break;
                case NhColor.CLR_WHITE:
                    if (isselected)
                        res = revertblackwhite ? SKColors.DarkGray : SKColors.Gray;
                    else
                        res = revertblackwhite ? SKColors.Black : SKColors.White;
                    break;
                case NhColor.CLR_MAX:
                    break;
                default:
                    break;
            }
            return res;
        }

        public static Color NHColor2XColor(int nhclr, int attr, bool revertblackandwhite, bool istitle)
        {
            Color res = istitle ? GHColors.TitleGoldColor : revertblackandwhite ? GHColors.Black : GHColors.White;
            bool usealtcolors = (attr & (int)MenuItemAttributes.AltColors) != 0;
            switch ((NhColor)nhclr)
            {
                case NhColor.CLR_BLACK:
                    res = revertblackandwhite ? GHColors.White : GHColors.DarkGray;
                    break;
                case NhColor.CLR_RED:
                    res = revertblackandwhite ? GHColors.Red : GHColors.BrighterRed;
                    break;
                case NhColor.CLR_GREEN:
                    res = revertblackandwhite ? GHColors.Green : GHColors.BrighterGreen;
                    break;
                case NhColor.CLR_BROWN:
                    if (usealtcolors)
                        res = GHColors.TitleGoldColor;
                    else
                        res = revertblackandwhite ? GHColors.Brown : GHColors.BrighterBrown;
                    break;
                case NhColor.CLR_BLUE:
                    res = revertblackandwhite ? GHColors.Blue : GHColors.BrighterBlue;
                    break;
                case NhColor.CLR_MAGENTA:
                    res = GHColors.Magenta;
                    break;
                case NhColor.CLR_CYAN:
                    res = GHColors.Cyan;
                    break;
                case NhColor.CLR_GRAY:
                    res = GHColors.LightGray;
                    break;
                case NhColor.NO_COLOR:
                    break;
                case NhColor.CLR_ORANGE:
                    res = GHColors.Orange;
                    break;
                case NhColor.CLR_BRIGHT_GREEN:
                    res = GHColors.LightGreen;
                    break;
                case NhColor.CLR_YELLOW:
                    res = GHColors.Yellow;
                    break;
                case NhColor.CLR_BRIGHT_BLUE:
                    res = revertblackandwhite ? GHColors.LightBlue : GHColors.BrightBlue;
                    break;
                case NhColor.CLR_BRIGHT_MAGENTA:
                    res = GHColors.LightPink;
                    break;
                case NhColor.CLR_BRIGHT_CYAN:
                    res = revertblackandwhite ? GHColors.LightCyan : GHColors.BrightCyan;
                    break;
                case NhColor.CLR_WHITE:
                    res = revertblackandwhite ? GHColors.Black : GHColors.White;
                    break;
                case NhColor.CLR_MAX:
                    break;
                default:
                    break;
            }
            return res;
        }
        public static Color NHColor2GrayedXColor(int color, int attr, bool revertblackandwhite, bool istitle)
        {
            Color basecolor = NHColor2XColor(color, attr, revertblackandwhite, istitle);
            Color bgcolor = revertblackandwhite ? GHColors.White : GHColors.Black;
            Color grayedcolor;
#if GNH_MAUI
            if (color == (int)NhColor.NO_COLOR || color == (revertblackandwhite ? (int)NhColor.CLR_BLACK : (int)NhColor.CLR_WHITE))
                grayedcolor = new Color((basecolor.Red + bgcolor.Red) / 2, (basecolor.Green + bgcolor.Green) / 2, (basecolor.Blue + bgcolor.Blue) / 2, basecolor.Alpha);
            else /* Special colors are brighter */
                grayedcolor = new Color((basecolor.Red * 2 + bgcolor.Red) / 3, (basecolor.Green * 2 + bgcolor.Green) / 3, (basecolor.Blue * 2 + bgcolor.Blue) / 3, basecolor.Alpha);
#else
            if (color == (int)NhColor.NO_COLOR || color == (revertblackandwhite ? (int)NhColor.CLR_BLACK : (int)NhColor.CLR_WHITE))
                grayedcolor = new Color((basecolor.R + bgcolor.R) / 2, (basecolor.G + bgcolor.G) / 2, (basecolor.B + bgcolor.B) / 2, basecolor.A);
            else /* Special colors are brighter */
                grayedcolor = new Color((basecolor.R * 2 + bgcolor.R) / 3, (basecolor.G * 2 + bgcolor.G) / 3, (basecolor.B * 2 + bgcolor.B) / 3, basecolor.A);
#endif
            return grayedcolor;
        }


        public static double MenuViewWidthRequest(ghmenu_styles style)
        {
            double res = 440;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                case ghmenu_styles.GHMENU_STYLE_PREVIOUS_MESSAGES:
                case ghmenu_styles.GHMENU_STYLE_VIEW_FILE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_MONSTER_ABILITY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT_CHOOSE_ITEM:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SIMPLE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = 340;
                    break;
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SAVED_GAME:
                    res = 550;
                    break;
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ATTRIBUTES:
                    res = 660;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                    res = 1024;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                    res = 1024;
                    break;
                case ghmenu_styles.GHMENU_STYLE_DUNGEON_OVERVIEW:
                    res = 550;
                    break;
                case ghmenu_styles.GHMENU_STYLE_OPTIONS:
                    res = 660;
                    break;
                case ghmenu_styles.GHMENU_STYLE_HELP:
                    res = 880;
                    break;
                case ghmenu_styles.MAX_GHMENU_STYLES:
                    break;
            }
            return res;
        }

        public static string MenuHeaderFontFamily(ghmenu_styles style)
        {
            string res = "Immortal";
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                case ghmenu_styles.GHMENU_STYLE_PREVIOUS_MESSAGES:
                case ghmenu_styles.GHMENU_STYLE_VIEW_FILE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    res = "Diablo";
                    break;
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_MONSTER_ABILITY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT_CHOOSE_ITEM:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SIMPLE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = "ARChristy";
                    break;
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SAVED_GAME:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ATTRIBUTES:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                    break;
                case ghmenu_styles.GHMENU_STYLE_DUNGEON_OVERVIEW:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OPTIONS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_HELP:
                    break;
                case ghmenu_styles.MAX_GHMENU_STYLES:
                    break;
            }
            return res;
        }

        public static double MenuHeaderFontSize(ghmenu_styles style)
        {
            double res = 22;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                case ghmenu_styles.GHMENU_STYLE_PREVIOUS_MESSAGES:
                case ghmenu_styles.GHMENU_STYLE_VIEW_FILE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_MONSTER_ABILITY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT_CHOOSE_ITEM:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SIMPLE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = 42;
                    break;
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SAVED_GAME:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    res = 24;
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ATTRIBUTES:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                    break;
                case ghmenu_styles.GHMENU_STYLE_DUNGEON_OVERVIEW:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OPTIONS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_HELP:
                    break;
                case ghmenu_styles.MAX_GHMENU_STYLES:
                    break;
            }
            return res;
        }

        public static Color MenuHeaderTextColor(ghmenu_styles style)
        {
            Color res;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = GHColors.Beige;
                    break;
                default:
                    res = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    break;
            }
            return res;
        }

        public static double MenuHeaderOutlineWidth(ghmenu_styles style)
        {
            double res = 0;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = 4.0;
                    break;
                default:
                    break;
            }
            return res;
        }

        public static Color MenuHeaderOutlineColor(ghmenu_styles style)
        {
            Color res;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    res = GHColors.Black;
                    break;
                default:
                    res = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    break;
            }
            return res;
        }

        public static string MenuSubtitleFontFamily(ghmenu_styles style)
        {
            string res = "Immortal";
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                case ghmenu_styles.GHMENU_STYLE_PREVIOUS_MESSAGES:
                case ghmenu_styles.GHMENU_STYLE_VIEW_FILE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_MONSTER_ABILITY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT_CHOOSE_ITEM:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SIMPLE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SAVED_GAME:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ATTRIBUTES:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                    break;
                case ghmenu_styles.GHMENU_STYLE_DUNGEON_OVERVIEW:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OPTIONS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_HELP:
                    break;
                case ghmenu_styles.MAX_GHMENU_STYLES:
                    break;
            }
            return res;
        }

        public static double MenuSubtitleFontSize(ghmenu_styles style)
        {
            double res = 15;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                case ghmenu_styles.GHMENU_STYLE_PREVIOUS_MESSAGES:
                case ghmenu_styles.GHMENU_STYLE_VIEW_FILE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_MONSTER_ABILITY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHAT_CHOOSE_ITEM:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SIMPLE:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_COMMAND:
                    break;
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_SAVED_GAME:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    res = 21;
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    res = 16;
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                    break;
                case ghmenu_styles.GHMENU_STYLE_ATTRIBUTES:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    res = 13.5;
                    break;
                case ghmenu_styles.GHMENU_STYLE_DUNGEON_OVERVIEW:
                    break;
                case ghmenu_styles.GHMENU_STYLE_OPTIONS:
                    break;
                case ghmenu_styles.GHMENU_STYLE_HELP:
                    break;
                case ghmenu_styles.MAX_GHMENU_STYLES:
                    break;
            }
            return res;
        }

        public static bool MenuSubtitleUsesSpecialSymbols(ghmenu_styles style)
        {
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_PLAYER:
                    return true;
                default:
                    return false;
            }
        }

        public static char MenuSubtitleWordWrapSeparator(ghmenu_styles style)
        {
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    return ',';
                default:
                    return ' ';
            }
        }

        public static bool MenuSubtitleDisplayWrapSeparator(ghmenu_styles style)
        {
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                    return false;
                default:
                    return true;
            }
        }

        public static Color MenuSubtitleTextColor(ghmenu_styles style)
        {
            Color res;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    res = GHApp.DarkMode ? GHColors.LightGreen : GHColors.DarkGreen;
                    break;
                default:
                    res = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    break;
            }
            return res;
        }

        public static double MenuSubtitleOutlineWidth(ghmenu_styles style)
        {
            double res = 0;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    break;
                default:
                    break;
            }
            return res;
        }

        public static Color MenuSubtitleOutlineColor(ghmenu_styles style)
        {
            Color res;
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                default:
                    res = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    break;
            }
            return res;
        }

        public static Thickness MenuSubtitleMargin(ghmenu_styles style, double width, double height)
        {
            Thickness res = GetSmallBorderThickness(width, height, 1.5);
            switch (style)
            {
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    res.Left += 1;
                    res.Right += 1;
                    res.Top = 10;
                    res.Bottom = 15;
                    break;
                default:
                    res.Top = 2;
                    res.Bottom = 6;
                    break;
            }
            return res;
        }

        public static bool StyleClosesMenuUponDestroy(ghmenu_styles style)
        {
            switch (style)
            {
                default:
                case ghmenu_styles.GHMENU_STYLE_GENERAL:
                    return false; /* Closes already upon pressing OK / Cancel before destroy */
                case ghmenu_styles.GHMENU_STYLE_DELETE_SAVED_GAME:
                    return true;
            }
        }

        public static void ProcessAdjustedItems(List<GHPublishedWindowRow> adjusted_list, List<GHPublishedWindowRow> normal_list)
        {
            adjusted_list.Clear();
            GHPublishedWindowRow newpsi = null;

            for (int cnt = 0; cnt < normal_list.Count; cnt++)
            {
                GHPublishedWindowRow psi = normal_list[cnt];
                if (newpsi != null && (psi.Text == "" || psi.StartingSpaces != newpsi.PaddingAmount))
                {
                    adjusted_list.Add(newpsi);
                    newpsi = null;
                }

                if (psi.Text == "")
                {
                    adjusted_list.Add(psi);
                }
                else
                {
                    bool isnewpsi = false;
                    if (newpsi == null)
                    {
                        newpsi = new GHPublishedWindowRow(psi.Window, "");
                        isnewpsi = true;
                    }

                    if (newpsi.Text != "")
                    {
                        newpsi.Text += " ";
                        newpsi.InstructionList.Add(new GHPutStrInstructions((int)MenuItemAttributes.None, (int)NhColor.NO_COLOR, 1));
                    }

                    int spacecnt = 0;
                    for (int i = 0; i < psi.Text.Length; i++)
                    {
                        char ch = psi.Text[i];
                        if (ch == ' ')
                            spacecnt++;
                        else
                            break;
                    }
                    newpsi.Text += psi.Text.TrimStart(' ');
                    if (spacecnt > 0)
                    {
                        if (isnewpsi)
                            newpsi.PaddingAmount = spacecnt;

                        if (psi.InstructionList.Count > 0)
                        {
                            if (psi.InstructionList[0].PrintLength > spacecnt)
                                newpsi.InstructionList.Add(new GHPutStrInstructions(psi.InstructionList[0].Attributes, psi.InstructionList[0].Color, psi.InstructionList[0].PrintLength - spacecnt));
                            for (int i = 1; i < psi.InstructionList.Count; i++)
                                newpsi.InstructionList.Add(psi.InstructionList[i]);
                        }
                    }
                    else
                        newpsi.InstructionList.AddRange(psi.InstructionList);

                    if (newpsi != null && (cnt == normal_list.Count - 1))
                    {
                        adjusted_list.Add(newpsi);
                        break;
                    }
                }
            }
        }

        public static Thickness GetHeaderMarginWithBorder(BorderStyles borderstyle, double width, double height)
        {
            return GetHeaderMarginWithBorderWithBottom(borderstyle, width, height, 2.0);
        }

        public static Thickness GetMiddleElementMarginWithBorder(BorderStyles borderstyle, double width, double height)
        {
            switch (borderstyle)
            {
                case BorderStyles.None:
                    break;
                case BorderStyles.Simple:
                case BorderStyles.SimpleAlternative:
                case BorderStyles.SimpleTransformTopLeft:
                case BorderStyles.SimpleAlternativeTransformTopLeft:
                case BorderStyles.SimpleTransformTopRight:
                case BorderStyles.SimpleStashTopRight:
                case BorderStyles.SimpleAlternativeTransformTopRight:
                case BorderStyles.SimpleAlternativeStashTopRight:
                    {
                        double bordermarginsmall = GetSmallBorderMargin(width, height);
                        double bordermarginx = bordermarginsmall + (width / GHConstants.BackgroundBorderDivisor - bordermarginsmall) / 2;
                        double bordermarginy = bordermarginsmall + (height / GHConstants.BackgroundBorderDivisor - bordermarginsmall) / 2;
                        double bordermargin = Math.Min(bordermarginx, bordermarginy);
                        return new Thickness(bordermargin, 0, bordermargin, 0);
                    }
                case BorderStyles.Small:
                case BorderStyles.SmallAlternative:
                    {
                        double bordermargin = GetSmallBorderMargin(width, height);
                        return new Thickness(bordermargin, 0, bordermargin, 0);
                    }
                case BorderStyles.Custom:
                    break;
            }
            return new Thickness(2.0, 0, 2.0, 0);
        }

        public static Thickness GetHeaderMarginWithBorderWithBottom(BorderStyles borderstyle, double width, double height, double bottom)
        {
            switch (borderstyle)
            {
                case BorderStyles.None:
                    break;
                case BorderStyles.Simple:
                case BorderStyles.SimpleAlternative:
                case BorderStyles.SimpleTransformTopLeft:
                case BorderStyles.SimpleAlternativeTransformTopLeft:
                case BorderStyles.SimpleTransformTopRight:
                case BorderStyles.SimpleStashTopRight:
                case BorderStyles.SimpleAlternativeTransformTopRight:
                case BorderStyles.SimpleAlternativeStashTopRight:
                    {
                        double bordermarginx = (width / GHConstants.BackgroundBorderDivisor);
                        double bordermarginy = (height / GHConstants.BackgroundBorderDivisor);
                        double bordermargin = Math.Min(bordermarginx, bordermarginy);
                        return new Thickness(bordermargin, Math.Min((double)GHApp.SimpleFrameTopHorizontalBitmap.Height, bordermargin / GHConstants.BackgroundTopBorderExtraDivisor), bordermargin, bottom);
                    }
                case BorderStyles.Small:
                case BorderStyles.SmallAlternative:
                    {
                        double bordermargin = GetSmallBorderMargin(width, height);
                        return new Thickness(bordermargin, bordermargin, bordermargin, bottom);
                    }
                case BorderStyles.Custom:
                    break;
            }
            return new Thickness(2.0, 10.0, 2.0, 2.0);
        }

        public static Thickness GetFooterMarginWithBorder(BorderStyles borderstyle, double width, double height)
        {
            return GetFooterMarginWithBorderWithTop(borderstyle, width, height, 2.0);
        }

        public static Thickness GetFooterMarginWithBorderWithTop(BorderStyles borderstyle, double width, double height, double top)
        {
            switch (borderstyle)
            {
                case BorderStyles.None:
                    break;
                case BorderStyles.Simple:
                case BorderStyles.SimpleAlternative:
                case BorderStyles.SimpleTransformTopLeft:
                case BorderStyles.SimpleAlternativeTransformTopLeft:
                case BorderStyles.SimpleTransformTopRight:
                case BorderStyles.SimpleStashTopRight:
                case BorderStyles.SimpleAlternativeTransformTopRight:
                case BorderStyles.SimpleAlternativeStashTopRight:
                    {
                        double bordermarginx = (width / GHConstants.BackgroundBorderDivisor);
                        double bordermarginy = (height / GHConstants.BackgroundBorderDivisor);
                        double bordermargin = Math.Min(bordermarginx, bordermarginy);
                        return new Thickness(bordermargin, top, bordermargin, Math.Min((double)GHApp.SimpleFrameTopHorizontalBitmap.Height, bordermargin / GHConstants.BackgroundTopBorderExtraDivisor));
                    }
                case BorderStyles.Small:
                case BorderStyles.SmallAlternative:
                    {
                        double bordermargin = GetSmallBorderMargin(width, height);
                        return new Thickness(bordermargin, top, bordermargin, bordermargin);
                    }
                case BorderStyles.Custom:
                    break;
            }
            return new Thickness(2.0, 2.0, 2.0, 10.0);
        }

        public static double GetSmallBorderMargin(double width, double height)
        {
            double bordermarginx = (width / (GHConstants.BackgroundBorderDivisor * GHConstants.BackgroundTopBorderExtraDivisor));
            double bordermarginy = (height / (GHConstants.BackgroundBorderDivisor * GHConstants.BackgroundTopBorderExtraDivisor));
            return Math.Min(bordermarginx, bordermarginy);
        }

        public static Thickness GetSmallBorderThickness(double width, double height, double scaling_factor)
        {
            double bordermargin = GetSmallBorderMargin(width, height) * scaling_factor;
            return new Thickness(bordermargin, bordermargin, bordermargin, bordermargin);
        }

        public static double GetBorderScale(BorderStyles borderstyle, double width, double height)
        {
            double bordermarginx = (width / GHConstants.BackgroundBorderDivisor);
            double bordermarginy = (height / GHConstants.BackgroundBorderDivisor);
            double bordermargin = Math.Min(bordermarginx, bordermarginy);
            SKImage cornerbitmap;
            switch(borderstyle)
            {
                case BorderStyles.Simple:
                case BorderStyles.SimpleTransformTopLeft:
                case BorderStyles.SimpleTransformTopRight:
                case BorderStyles.SimpleStashTopRight:
                    cornerbitmap = GHApp.SimpleFrameTopLeftCornerBitmap;
                    break;
                case BorderStyles.Small:
                    cornerbitmap = GHApp.SimpleFrameSmallTopLeftCornerBitmap;
                    break;
                case BorderStyles.SimpleAlternative:
                case BorderStyles.SimpleAlternativeTransformTopLeft:
                case BorderStyles.SimpleAlternativeTransformTopRight:
                case BorderStyles.SimpleAlternativeStashTopRight:
                    cornerbitmap = GHApp.SimpleFrame2TopLeftCornerBitmap;
                    break;
                case BorderStyles.SmallAlternative:
                    cornerbitmap = GHApp.SimpleFrame2SmallTopLeftCornerBitmap;
                    break;
                default:
                    cornerbitmap = GHApp.SimpleFrameTopLeftCornerBitmap;
                    break;
            }
            double scale = Math.Max(0.1, Math.Min(1.0, bordermargin / (double)Math.Max(1 , cornerbitmap.Height)));
            return scale;
        }
        public static double GetBorderWidth(BorderStyles borderstyle, double width, double height)
        {
            double scale = GetBorderScale(borderstyle, width, height);
            return GHApp.SimpleFrameTopHorizontalBitmap.Height * scale;
        }
        public static double GetBorderHeight(BorderStyles borderstyle, double width, double height)
        {
            double scale = GetBorderScale(borderstyle, width, height);
            return GHApp.SimpleFrameLeftVerticalBitmap.Width * scale;
        }
        public static double GetBorderCornerWidth(BorderStyles borderstyle, double width, double height)
        {
            SKImage cornerbitmap, borderhorizontal, bordervertical;
            switch (borderstyle)
            {
                case BorderStyles.Simple:
                case BorderStyles.SimpleTransformTopLeft:
                case BorderStyles.SimpleTransformTopRight:
                case BorderStyles.SimpleStashTopRight:
                    borderhorizontal = GHApp.SimpleFrameTopHorizontalBitmap;
                    bordervertical = GHApp.SimpleFrameLeftVerticalBitmap;
                    cornerbitmap = GHApp.SimpleFrameTopLeftCornerBitmap;
                    break;
                case BorderStyles.Small:
                    borderhorizontal = GHApp.SimpleFrameTopHorizontalBitmap;
                    bordervertical = GHApp.SimpleFrameLeftVerticalBitmap;
                    cornerbitmap = GHApp.SimpleFrameSmallTopLeftCornerBitmap;
                    break;
                case BorderStyles.SimpleAlternative:
                case BorderStyles.SimpleAlternativeTransformTopLeft:
                case BorderStyles.SimpleAlternativeTransformTopRight:
                case BorderStyles.SimpleAlternativeStashTopRight:
                    borderhorizontal = GHApp.SimpleFrame2TopHorizontalBitmap;
                    bordervertical = GHApp.SimpleFrame2LeftVerticalBitmap;
                    cornerbitmap = GHApp.SimpleFrame2TopLeftCornerBitmap;
                    break;
                case BorderStyles.SmallAlternative:
                    borderhorizontal = GHApp.SimpleFrame2TopHorizontalBitmap;
                    bordervertical = GHApp.SimpleFrame2LeftVerticalBitmap;
                    cornerbitmap = GHApp.SimpleFrame2SmallTopLeftCornerBitmap;
                    break;
                default:
                    borderhorizontal = GHApp.SimpleFrameTopHorizontalBitmap;
                    bordervertical = GHApp.SimpleFrameLeftVerticalBitmap;
                    cornerbitmap = GHApp.SimpleFrameTopLeftCornerBitmap;
                    break;
            }

            double borderscalex = (width / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1, bordervertical.Width);
            double borderscaley = (height / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1, borderhorizontal.Height);
            double borderscale = Math.Max(0.10, Math.Min(10.0, Math.Sqrt(borderscalex * borderscaley)));

            return cornerbitmap.Width * borderscale;
        }

        /* mapRefreshSetting is the Map FPS setting: frames per second, or -1 for the default */
        public static uint GetMainCanvasAnimationInterval(int mapRefreshSetting)
        {
            return GetMainCanvasAnimationInterval(mapRefreshSetting, GHApp.RoundedReconciledRefreshRate);
        }

        public static uint GetMainCanvasAnimationInterval(int mapRefreshSetting, int roundedScreenRefreshRate)
        {
            return GHMapFps.GetIntervalMs(GetMainCanvasAnimationFrequency(mapRefreshSetting, roundedScreenRefreshRate));

            //return GHConstants.MainCanvasAnimationInterval;
        }

        public static int GetMainCanvasAnimationFrequency(int mapRefreshSetting)
        {
            return GetMainCanvasAnimationFrequency(mapRefreshSetting, GHApp.RoundedReconciledRefreshRate);
        }

        /* The setting when the refresh rate offers it, otherwise the default */
        public static int GetMainCanvasAnimationFrequency(int mapRefreshSetting, int roundedScreenRefreshRate)
        {
            return GHMapFps.GetEffectiveFps(mapRefreshSetting, GetEffectiveRefreshRate(roundedScreenRefreshRate), GHApp.UsePlatformRenderLoop);
        }

        public static int GetDefaultMapFPS()
        {
            int roundedScreenRefreshRate = GHApp.RoundedReconciledRefreshRate;
            bool platformLoop = GHApp.UsePlatformRenderLoop;
            return GetDefaultMapFPS(roundedScreenRefreshRate, platformLoop);
        }

        public static int GetDefaultMapFPS(int roundedScreenRefreshRate, bool platformLoop)
        {
            return GHMapFps.GetDefaultFps(GetEffectiveRefreshRate(roundedScreenRefreshRate), platformLoop);
        }

        /* The Map FPS values offered at a refresh rate, ascending */
        public static List<int> GetOfferedMapFPS(int roundedScreenRefreshRate)
        {
            return GHMapFps.GetOfferedFps(GetEffectiveRefreshRate(roundedScreenRefreshRate));
        }

        /* A Map FPS value as shown to the player, such as 37.5 for 38 at 75 Hz */
        public static string GetMapFPSText(int fps, int roundedScreenRefreshRate)
        {
            return GHMapFps.GetFpsText(fps, GetEffectiveRefreshRate(roundedScreenRefreshRate));
        }

#if GNH_AVALONIA
        private static int _isSteamDeckOled = -1; /* -1 until checked */

        /* A Steam Deck OLED (DMI Valve Galileo), whose panel runs at 90 Hz; the LCD model, Jupiter, runs at 60 Hz */
        private static bool IsSteamDeckOled
        {
            get
            {
                if (_isSteamDeckOled < 0)
                {
                    bool res = false;
                    try
                    {
                        res = string.Equals(Microsoft.Maui.Devices.DeviceInfo.Manufacturer, "Valve", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(Microsoft.Maui.Devices.DeviceInfo.Model, "Galileo", StringComparison.OrdinalIgnoreCase);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                    _isSteamDeckOled = res ? 1 : 0;
                }
                return _isSteamDeckOled == 1;
            }
        }
#endif

        /* The refresh rate the Map FPS values are derived from: snapped to a standard rate and at least 60,
           so that the 60 Hz values stay offered when the rate is misread low; on a Steam Deck OLED 90 unless
           clearly lower, since the Avalonia estimate can read above 90 there */
        public static int GetEffectiveRefreshRate(int roundedScreenRefreshRate)
        {
#if GNH_AVALONIA
            if (IsSteamDeckOled && roundedScreenRefreshRate >= 85)
                return 90;
#endif
            return Math.Max(60, GHMapFps.SnapRefreshRate(roundedScreenRefreshRate));
        }

        public static uint GetAuxiliaryCanvasAnimationInterval(int mapRefreshSetting)
        {
            uint interval = GHMapFps.GetIntervalMs(GetAuxiliaryCanvasAnimationFrequency(mapRefreshSetting));
            return Math.Min(16, interval); /* SkiaSharp may not support much better values */

            //if (GHApp.BatterySavingMode)
            //    return 16;

            //if (GHApp.DisplayRefreshRate >= 120.0f)
            //    return 8;
            //else if (GHApp.DisplayRefreshRate >= 90.0f)
            //    return 11;
            //else
            //    return 16;
        }

        public static int GetAuxiliaryCanvasAnimationFrequency(int mapRefreshSetting, int roundedScreenRefreshRate)
        {
            int mapFps = GetMainCanvasAnimationFrequency(mapRefreshSetting, roundedScreenRefreshRate);
            return GHMapFps.GetAuxiliaryFps(mapFps, GetEffectiveRefreshRate(roundedScreenRefreshRate), GHApp.UsePlatformRenderLoop);
        }

        public static int GetAuxiliaryCanvasAnimationFrequency(int mapRefreshSetting)
        {
            return GetAuxiliaryCanvasAnimationFrequency(mapRefreshSetting, GHApp.RoundedReconciledRefreshRate);
        }

        public static uint GetGeneralAnimationInterval()
        {
            return 16; /* SkiaSharp may not support much better values */
        }

        public static int GetGeneralAnimationFrequency()
        {
            return 60; /* SkiaSharp may not support much better values */
        }

        public static double GetWindowHideSecs()
        {
            return 0.05 + ((double)GHConstants.PollingInterval) / 1000 * GHConstants.WindowHideIntervals;
        }


        static float[,] _sparkleAnimation = new float[,]
        {
            { 0.01f, 0.25f },
            { 0.05f, 0.3f },
            { 0.1f, 0.35f },
            { 0.2f, 0.4f },
            { 0.3f, 0.45f },
            { 0.4f, 0.5f },
            { 0.5f, 0.55f },
            { 0.6f, 0.6f },
            { 0.7f, 0.65f },
            { 0.8f, 0.7f },
            { 0.9f, 0.75f },
            { 0.95f, 0.8f },
            { 0.99f, 0.85f },
            { 1.0f, 0.9f },
            { 0.99f, 0.85f },
            { 0.95f, 0.8f },
            { 0.9f, 0.75f },
            { 0.8f, 0.7f },
            { 0.7f, 0.65f },
            { 0.6f, 0.6f },
            { 0.5f, 0.55f },
            { 0.4f, 0.5f },
            { 0.3f, 0.45f },
            { 0.2f, 0.4f },
            { 0.1f, 0.35f },
            { 0.05f, 0.3f },
            { 0.01f, 0.25f },
            { 0.0f, 0.2f },
            { 0.0f, 0.2f },
        };

        public static void DrawSparkle(SKCanvas canvas, SKPaint paint, float x, float y, float size, long generalcounterdiff, bool recurring)
        {
            if (generalcounterdiff < 0)
                return;

            int numRows = _sparkleAnimation.GetLength(0);
            if (!recurring && generalcounterdiff >= numRows)
                return;

            float scale = size * _sparkleAnimation[generalcounterdiff % numRows, 0];
            if (scale <= 0.0f)
                return;

            SKColor oldColor = paint.Color;
            SKPaintStyle oldStyle = paint.Style;
            canvas.Save();
            try
            {
                canvas.Translate(x, y);
                canvas.Scale(scale);
                canvas.RotateDegrees((float)((generalcounterdiff * 10) % 360));
#if GNH_MAUI && !SKIASHARP_3119
                using (SKPathBuilder path = new SKPathBuilder())
#else
                using (SKPath path = new SKPath())
#endif
                {
                    path.MoveTo(-0.1f, -0.1f);
                    path.LineTo(0f, -1f);
                    path.LineTo(0.1f, -0.1f);
                    path.LineTo(1f, 0f);
                    path.LineTo(0.1f, 0.1f);
                    path.LineTo(0f, 1f);
                    path.LineTo(-0.1f, 0.1f);
                    path.LineTo(-1f, 0f);
                    path.LineTo(-0.1f, -0.1f);
                    path.Close();
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = SKColors.White.WithAlpha((byte)(255 * _sparkleAnimation[generalcounterdiff % numRows, 1]));
#if GNH_MAUI && !SKIASHARP_3119
                    using (var finalPath = path.Detach())
                        canvas.DrawPath(finalPath, paint);
#else
                    canvas.DrawPath(path, paint);
#endif
                }
            }
            finally
            {
                canvas.Restore();
            }
            paint.Style = oldStyle;
            paint.Color = oldColor;
        }

        private static SKPath _itemTwinklePath = null;

        /* Unit four-point star; built once, drawn scaled. Published atomically, so that two paint
           threads racing on the first call share one path and the loser's is disposed. */
        private static SKPath GetItemTwinklePath()
        {
            SKPath existing = System.Threading.Volatile.Read(ref _itemTwinklePath);
            if (existing != null)
                return existing;

            SKPath created;
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder path = new SKPathBuilder())
#else
            SKPath path = new SKPath();
#endif
            {
                path.MoveTo(-0.1f, -0.1f);
                path.LineTo(0f, -1f);
                path.LineTo(0.1f, -0.1f);
                path.LineTo(1f, 0f);
                path.LineTo(0.1f, 0.1f);
                path.LineTo(0f, 1f);
                path.LineTo(-0.1f, 0.1f);
                path.LineTo(-1f, 0f);
                path.LineTo(-0.1f, -0.1f);
                path.Close();
#if GNH_MAUI && !SKIASHARP_3119
                created = path.Detach();
#else
                created = path;
#endif
            }

            existing = System.Threading.Interlocked.CompareExchange(ref _itemTwinklePath, created, null);
            if (existing != null)
            {
                created.Dispose();
                return existing;
            }
            return created;
        }

        /* Draws an item twinkle centered at (x, y). The paint is the caller's dedicated white fill
           paint with no filter or shader; only its alpha is changed. Paint thread only. */
        public static void DrawItemTwinkle(SKCanvas canvas, SKPaint paint, float x, float y, float radius, float envelope, float rotationDegrees)
        {
            if (envelope <= 0f || radius <= 0f)
                return;

            SKPath star = GetItemTwinklePath();
            float r = radius * envelope;
            canvas.Save();
            try
            {
                canvas.Translate(x, y);
                canvas.RotateDegrees(rotationDegrees);

                canvas.Save();
                canvas.Scale(r);
                paint.Color = SKColors.White.WithAlpha((byte)(235f * envelope));
                canvas.DrawPath(star, paint);
                canvas.Restore();

                canvas.Save();
                canvas.RotateDegrees(45f);
                canvas.Scale(0.5f * r);
                paint.Color = SKColors.White.WithAlpha((byte)(150f * envelope));
                canvas.DrawPath(star, paint);
                canvas.Restore();

                paint.Color = SKColors.White.WithAlpha((byte)(255f * envelope));
                canvas.DrawCircle(0f, 0f, 0.12f * r, paint);
            }
            finally
            {
                canvas.Restore();
            }
        }

        private static List<SKPoint> sparkleList = new List<SKPoint>();

        public static void DrawRandomSparkles(SKCanvas canvas, SKPaint paint, float canvaswidth, float canvasheight, float scale, long generalcounter)
        {
            if (sparkleList.Count == 0)
            {
                Random random = new Random();
                for (int i = 0; i < 64; i++)
                {
                    sparkleList.Add(new SKPoint((float)random.NextDouble(), (float)random.NextDouble()));
                }
            }
            long df = 3;
            long ctr_diff = 0;
            float ssize = 10 * scale;
            float padding = ssize / 2;
            float width = canvaswidth - 2 * padding;
            float height = canvasheight - 2 * padding;
            for (int i = 0, cnt = sparkleList.Count; i < cnt; i++)
            {
                SKPoint point = sparkleList[i];
                DrawSparkle(canvas, paint, padding + point.X * width, padding + point.Y * height,  ssize, generalcounter - (ctr_diff += df), true);
            }
        }

        public static int LandscapeButtonsInRow(bool usingDesktopButtons, bool usingSimpleLayout)
        {
            return usingSimpleLayout ? PortraitButtonsInRow(usingDesktopButtons, usingSimpleLayout) : usingDesktopButtons ? 16 : 14;
        }
        public static int PortraitButtonsInRow(bool usingDesktopButtons, bool usingSimpleLayout)
        {
            return usingDesktopButtons ? 9 : 7;
        }

        public static void MaybeFixRects(ref SKRect source, ref SKRect dest, float targetscale, bool usingGL, bool fixRects, bool fixFiltering)
        {
            /* Requires only high quality filter to be on; can happen on GL and non-GL */
            if (fixFiltering && source.Height > 1.02f)
            {
                /* Note that many horizontal artifacts in menus may be caused by Improved Menu Images and its high quality filtering that expands beyond the source bitmap */
                source.Top += 0.51f;
                source.Bottom -= 0.51f;
                source.Left += 0.51f;
                source.Right -= 0.51f;
            }

            if ((usingGL || GHApp.IsWindows) && fixRects)
            {
                //if (targetscale <= 0)
                //    targetscale = 1.0f;

                if (!fixFiltering && source.Width > 0.02f)
                {
                    source.Left += 0.01f;
                    source.Right -= 0.01f;
                }
                if (!fixFiltering && source.Height > 0.02f)
                {
                    source.Top += 0.01f;
                    source.Bottom -= 0.01f;
                }

                dest.Right += 1.0f;
                dest.Bottom += 1.0f;
            }
        }

        /* rowWidthReduction narrows only the width the row's buttons are divided into, not the orientation test */
        public static bool UseTwoButtonRows(double width, double height, double buttonWidth, bool usingDesktopButtons, bool usingSimpleLayout, double rowWidthReduction = 0)
        {
            int buttonsPerRow = LandscapeButtonsInRow(usingDesktopButtons, usingSimpleLayout);
            double sideWidth = buttonWidth;
            bool useTwoRows = width <= height || sideWidth * buttonsPerRow + (buttonsPerRow - 1) * 6 > width - rowWidthReduction;
            return useTwoRows;
        }

//        public static void AdjustRootLayout(Layout layout)
//        {
//            /* Hopefully a temporary workaround for Maui Windows modal bug */
//#if WINDOWS
//            if (!GHApp.WindowedMode)
//                layout.Margin = new(0, -32, 0, 0);
//#endif
//        }

        public static void ChangeElementCursor(View layout, GameCursorType cursorType)
        {
#if WINDOWS
            Microsoft.UI.Input.InputCursor usedCursor = cursorType == GameCursorType.Normal ? GHApp.WindowsCursor : GHApp.WindowsInfoCursor;
            if (usedCursor == null || layout == null)
                return;

            MainThread.BeginInvokeOnMainThread(() => 
            {
                if (layout.Handler == null)
                    return;

                if (layout.Handler.PlatformView is Microsoft.UI.Xaml.UIElement)
                {
                    try
                    {
                        Microsoft.UI.Xaml.UIElement element = (Microsoft.UI.Xaml.UIElement)layout.Handler.PlatformView;
                        element.ChangeCursor(usedCursor);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            });
#elif GNH_AVALONIA
            Avalonia.Input.Cursor usedCursor = cursorType == GameCursorType.Normal ? GHApp.AvaloniaCursor : GHApp.AvaloniaInfoCursor;
            if (usedCursor == null || layout == null)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (layout.Handler?.PlatformView is Avalonia.Input.InputElement element)
                        element.Cursor = usedCursor;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            });
#endif
        }

        public static Color HoveringColorAdjustment(Color rawColor, bool darkMode)
        {
#if GNH_MAUI
            if (darkMode)
                return rawColor;
            else
                return new Color(rawColor.Red + (1.0f - rawColor.Red) * GHConstants.HoveringColorMultiplier, rawColor.Green + (1.0f - rawColor.Green) * GHConstants.HoveringColorMultiplier, rawColor.Blue + (1.0f - rawColor.Blue) * GHConstants.HoveringColorMultiplier, rawColor.Alpha);
#else
            if (darkMode)
                return rawColor;
            else
                return new Color(rawColor.R + (1.0 - rawColor.R) * GHConstants.HoveringColorMultiplier, rawColor.G + (1.0 - rawColor.G) * GHConstants.HoveringColorMultiplier, rawColor.B + (1.0 - rawColor.B) * GHConstants.HoveringColorMultiplier, rawColor.A);
#endif
        }

        public static Color NonHoveringColorAdjustment(Color rawColor, bool darkMode)
        {
#if GNH_MAUI
            if (darkMode)
                return new Color(rawColor.Red * GHConstants.NonHoveringColorMultiplier, rawColor.Green * GHConstants.NonHoveringColorMultiplier, rawColor.Blue * GHConstants.NonHoveringColorMultiplier, rawColor.Alpha);
            else
                return rawColor;
#else
            if (darkMode)
                return new Color(rawColor.R * GHConstants.NonHoveringColorMultiplier, rawColor.G * GHConstants.NonHoveringColorMultiplier, rawColor.B * GHConstants.NonHoveringColorMultiplier, rawColor.A);
            else
                return rawColor;
#endif
        }

        public static SKColor NonHoveringSKColorAdjustment(SKColor rawColor)
        {
            return new SKColor((byte)(rawColor.Red * GHConstants.NonHoveringColorMultiplier), (byte)(rawColor.Green * GHConstants.NonHoveringColorMultiplier), (byte)(rawColor.Blue * GHConstants.NonHoveringColorMultiplier), rawColor.Alpha);
        }

        public static bool MaybeSmallFontFamily(string fontFamily, float fontSize, out string smallerFontFamily)
        {
            if (fontSize <= 14.9f)
            {
                if (fontFamily == "Immortal")
                {
                    smallerFontFamily = "LatoRegular";
                    return true;
                }
                else if (fontFamily == "Underwood")
                {
                    smallerFontFamily = "DejaVuSansMono";
                    return true;
                }
            }
            smallerFontFamily = fontFamily;
            return false;
        }

        /* rowWidthReduction narrows only the width the row's buttons are divided into, not the orientation test */
        public static double CalculateButtonSideWidth(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, int stoneButtonRows, float inverseCanvasScale, float customScale, int noOfLandscapeButtonsInRow, int noOfPortraitButtonsInRow, bool isSmaller, bool showKeyboardShortcuts, double rowWidthReduction = 0)
        {
            double tmpSideWidth = UIUtils.CalculatePreliminaryButtonSideWidth(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale, noOfLandscapeButtonsInRow, noOfPortraitButtonsInRow, isSmaller, rowWidthReduction);
            if (noOfLandscapeButtonsInRow > 0 && noOfPortraitButtonsInRow > 0) /* Yes/no buttons are not limited by height */
                return tmpSideWidth;
            double tmpSideHeight = UIUtils.CalculatePreliminaryButtonSideHeight(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, stoneButtonRows, inverseCanvasScale, customScale, noOfLandscapeButtonsInRow, noOfPortraitButtonsInRow, isSmaller, showKeyboardShortcuts, rowWidthReduction);
            return Math.Min(tmpSideWidth, tmpSideHeight);
        }

        public static double CalculatePreliminaryButtonSideWidth(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, float inverseCanvasScale, float customScale, int noOfLandscapeButtonsInRow, int noOfPortraitButtonsInRow, bool isSmaller, double rowWidthReduction = 0)
        {
            bool isLandscape = canvasViewWidth > canvasViewHeight;
            double rowWidth = canvasViewWidth - rowWidthReduction;
            int bigRowNoOfButtons = noOfLandscapeButtonsInRow > 0 ? noOfLandscapeButtonsInRow : LandscapeButtonsInRow(usingDesktopButtons, usingSimpleCmdLayout);
            bool tooWide = customScale * (isSmaller ? 35.0 : 40.0) * bigRowNoOfButtons + (bigRowNoOfButtons - 1) * 6 > rowWidth;
            int noOfButtons = isLandscape && !tooWide ? bigRowNoOfButtons : noOfPortraitButtonsInRow > 0 ? noOfPortraitButtonsInRow : PortraitButtonsInRow(usingDesktopButtons, usingSimpleCmdLayout);
            double tmpsidewidth = Math.Min(customScale * (isSmaller ? 75.0 : 80.0), Math.Max(customScale * (isSmaller ? 35.0 : 40.0), (rowWidth - (noOfButtons - 1) * 6) / Math.Max(1, noOfButtons)));
            return tmpsidewidth;
        }

        public static double CalculatePreliminaryButtonSideHeight(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, int stoneButtonRows, float inverseCanvasScale, float customScale, int noOfLandscapeButtonsInRow, int noOfPortraitButtonsInRow, bool isSmaller, bool showKeyboardShortcuts, double rowWidthReduction = 0)
        {
            if(inverseCanvasScale == 0.0f)
                inverseCanvasScale = 1.0f;
            bool isLandscape = canvasViewWidth > canvasViewHeight;
            //bool isWideLandscape = canvasViewWidth > GHConstants.WideLandscapeThreshold * canvasViewHeight;
            int bigRowNoOfButtons = noOfLandscapeButtonsInRow > 0 ? noOfLandscapeButtonsInRow : LandscapeButtonsInRow(usingDesktopButtons, usingSimpleCmdLayout);
            bool tooWide = customScale * 40.0 * bigRowNoOfButtons + (bigRowNoOfButtons - 1) * 6 > canvasViewWidth - rowWidthReduction;
            int minNoOfContextButtonRows = 2;
            int noOfCommandRows = usingSimpleCmdLayout ? 1 : isLandscape && !tooWide ? 1 : 2;
            //float statusBarRowSizeRelativeToButtonWidth = 2 * (GHConstants.StatusBarBaseFontSize / 50.0f * inverseCanvasScale);
            float minNoOfLabeledButtonRows = minNoOfContextButtonRows + noOfCommandRows;
            int noOfVerticalSmallerButtons = stoneButtonRows; // usingSimpleCmdLayout ? (isWideLandscape ? 2 : isLandscape ? 3 : 4) : (isWideLandscape ? 2 : isLandscape ? 3 : 5);
            float labeledButtonFontSizeRelativeToButtonSize = GHConstants.ContextButtonBaseFontSize / 50f;
            double noOfButtonWidthsNeededForHeight = minNoOfLabeledButtonRows * (1.0f + labeledButtonFontSizeRelativeToButtonSize * (showKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1.0f))
                //+ statusBarRowSizeRelativeToButtonWidth
                + noOfVerticalSmallerButtons * 75f / 80f;
            double statusBarSize = CalculateStatusBarSkiaHeight(inverseCanvasScale, customScale, canvasViewWidth, canvasViewHeight) / inverseCanvasScale;
            double verticalMargins = 6 + /* Extra 6 just in case */
                /* Upper UI buttons */  (noOfVerticalSmallerButtons - 1) * 6 + 2 * 6 /* Bottom and top margins just in case */
                /* Bottom UI buttons */ + (noOfCommandRows - 1) * 6 + 2 * 6 /* Bottom and top margins just in case */
                /* Context button margins */ + (minNoOfContextButtonRows - 1) * GHConstants.ContextButtonSpacing
                /* Bottom margin for context buttons */ + (GHConstants.ContextButtonBottomStartMargin) / inverseCanvasScale;
            double verticalSpaceAvailable = canvasViewHeight - verticalMargins - statusBarSize - 1.0;
            double tmpsideheight = Math.Min(customScale * (isSmaller ? 75.0 : 80.0), Math.Max(customScale * (isSmaller ? 35.0 : 40.0), verticalSpaceAvailable / Math.Max(1, noOfButtonWidthsNeededForHeight)));
            return tmpsideheight;
        }

        private static float _cachedStatusBarHeight = -1;
        private static float _cachedTextScale = -1;
        private static GHSkiaFontPaint _statusBarMeasurePaint = null;

        public static float CalculateStatusBarSkiaHeight(float textScale)
        {
            if(_cachedStatusBarHeight > 0 && _cachedTextScale == textScale)
                return _cachedStatusBarHeight;

            if (_statusBarMeasurePaint == null)
                _statusBarMeasurePaint = new GHSkiaFontPaint();

            _statusBarMeasurePaint.Typeface = GHApp.LatoRegular;
            _statusBarMeasurePaint.TextSize = GHConstants.StatusBarBaseFontSize * textScale;
            float rowheight = _statusBarMeasurePaint.FontSpacing;
            float statusbarheight = rowheight * 2 + GHConstants.StatusBarVerticalMargin * 2 + GHConstants.StatusBarRowMargin;
            _cachedStatusBarHeight = statusbarheight;
            _cachedTextScale = textScale;
            return statusbarheight;
        }

        public static float CalculateStatusBarSkiaHeight(double canvasViewWidth, double canvasViewHeight)
        {
            return CalculateStatusBarSkiaHeight(CalculateTextScale() * CalculateStatusBarFontSizeMultiplier(canvasViewWidth, canvasViewHeight));
        }

        public static float CalculateStatusBarSkiaHeight(float inverseCanvasScale, float customScale, double canvasViewWidth, double canvasViewHeight)
        {
            return CalculateStatusBarSkiaHeight(CalculateTextScale(inverseCanvasScale, customScale) * CalculateStatusBarFontSizeMultiplier(canvasViewWidth, canvasViewHeight));
        }

        public static float CalculateTextScale(float inverseCanvasScale, float customScale)
        {
            return inverseCanvasScale * customScale;
        }
        public static float CalculateTextScale()
        {
            return GHApp.TotalScreenScale;
        }
        public static float CalculateStatusBarFontSizeMultiplier(double canvasViewWidth, double canvasViewHeight)
        {
            double relevantScale = canvasViewWidth / 360;
            return Math.Max(1.0f, Math.Min(GHConstants.StatusBarFontSizeMaxMultiplier, (float)relevantScale));
        }
        public static float CalculateMessageFontSizeMultiplier(double buttonWidth, double buttonHeight, float skiaStatusBarHeight, float messageFontSize, float skiaCanvasWidth, float skiaCanvasHeight, double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, float inverseCanvasScale, float customScale)
        {
            bool isLandscape = canvasViewWidth > canvasViewHeight;
            double relevantScale = canvasViewWidth / 480;
            if (relevantScale < 1.0f)
                return 1.0f;
            if (inverseCanvasScale == 0.0f)
                inverseCanvasScale = 1.0f;
            int bigRowNoOfButtons = isLandscape ? LandscapeButtonsInRow(usingDesktopButtons, usingSimpleCmdLayout) : PortraitButtonsInRow(usingDesktopButtons, usingSimpleCmdLayout);
            bool tooWide = customScale * 40.0 * bigRowNoOfButtons + (bigRowNoOfButtons - 1) * 6 > canvasViewWidth;
            int noOfCommandRows = usingSimpleCmdLayout ? 1 : isLandscape && !tooWide ? 1 : 2;
            float orbHeight = (float)buttonWidth * inverseCanvasScale + 5;
            float skillButtonHeight = (float)buttonHeight * inverseCanvasScale;
            float commandRowHeight = (float)buttonHeight * inverseCanvasScale;
            float freeSpace = skiaCanvasHeight - skiaStatusBarHeight - 2 * orbHeight - skillButtonHeight - noOfCommandRows * commandRowHeight + (noOfCommandRows - 1) * 6 * inverseCanvasScale;
            int requiredNumberOfTextRows = 9;
            float freeSpacePerTextRow = freeSpace / requiredNumberOfTextRows;
            float fontHeight = Math.Max(0.01f, messageFontSize * inverseCanvasScale);
            float possibleScaling = freeSpacePerTextRow / fontHeight;

            return Math.Max(1.0f, Math.Min(possibleScaling, Math.Min(GHConstants.WindowMessageFontSizeMaxMultiplier, (float)relevantScale)));
        }

        /* Markup: **bold**, *italic*, `code`, [[underlined gold]], {{bold blue}} */
        public static void SetMarkdownText(Label label, string markdown, bool isDarkMode)
        {
            if (label == null) return;
            if (string.IsNullOrEmpty(markdown))
            {
                label.Text = "";
                return;
            }

            string pattern = @"(\*\*(.*?)\*\*|\*(.*?)\*|`(.*?)`|\[\[(.*?)\]\]|\{\{(.*?)\}\})";
            var matches = Regex.Matches(markdown, pattern);
            if (matches == null || matches.Count == 0)
            {
                label.Text = markdown;
                return;
            }

            int currentIndex = 0;
            var formattedString = new FormattedString();
            foreach (Match match in matches)
            {
                if (match.Index > currentIndex)
                {
                    string unformatted = markdown.Substring(currentIndex, match.Index - currentIndex);
                    formattedString.Spans.Add(new Span { Text = unformatted });
                }

                if (match.Groups[1].Value.StartsWith("**"))
                {
                    formattedString.Spans.Add(new Span { Text = match.Groups[2].Value, FontAttributes = FontAttributes.Bold });
                }
                else if (match.Groups[1].Value.StartsWith("*"))
                {
                    formattedString.Spans.Add(new Span { Text = match.Groups[3].Value, FontAttributes = FontAttributes.Italic });
                }
                else if (match.Groups[1].Value.StartsWith("`"))
                {
                    formattedString.Spans.Add(new Span { Text = match.Groups[4].Value, FontFamily = "DejaVuSansMono", TextColor = isDarkMode ? GHColors.LighterGray : GHColors.DarkerGray });
                }
                else if (match.Groups[1].Value.StartsWith("[["))
                {
                    formattedString.Spans.Add(new Span { Text = match.Groups[5].Value, TextColor = GHColors.TitleGoldColor, TextDecorations = TextDecorations.Underline });
                }
                else if (match.Groups[1].Value.StartsWith("{{"))
                {
                    formattedString.Spans.Add(new Span { Text = match.Groups[6].Value, FontAttributes = FontAttributes.Bold, TextColor = isDarkMode ? GHColors.LightBlue : GHColors.DarkBlue });
                }

                currentIndex = match.Index + match.Length;
            }

            if (currentIndex < markdown.Length)
            {
                formattedString.Spans.Add(new Span { Text = markdown.Substring(currentIndex) });
            }

            label.FormattedText = formattedString;
        }

        /* Closes the picker's own dropdown list if it is open; true if it was. WinUI and Avalonia only */
        public static bool ClosePickerDropDown(Picker picker)
        {
#if GNH_AVALONIA
            Avalonia.Controls.ComboBox comboBox = picker?.Handler?.PlatformView as Avalonia.Controls.ComboBox;
            if (comboBox == null || !comboBox.IsDropDownOpen)
                return false;
            comboBox.IsDropDownOpen = false;
            return true;
#elif WINDOWS
            Microsoft.UI.Xaml.Controls.ComboBox comboBox = picker?.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.ComboBox;
            if (comboBox == null || !comboBox.IsDropDownOpen)
                return false;
            comboBox.IsDropDownOpen = false;
            return true;
#else
            return false;
#endif
        }

        public static void SetPageTheme(Page page, bool isDarkTheme)
        {
#if WINDOWS
            if (page != null)
            {
                var handler = page.Handler;
                if (handler != null && handler.PlatformView is Microsoft.UI.Xaml.FrameworkElement)
                    ((Microsoft.UI.Xaml.FrameworkElement)handler.PlatformView).RequestedTheme = isDarkTheme ? Microsoft.UI.Xaml.ElementTheme.Dark : Microsoft.UI.Xaml.ElementTheme.Light;
            }
#endif
        }

        public static void SetPageThemeOnHandler(Page page, bool isDarkTheme)
        {
#if WINDOWS
            if (page != null)
            {
                page.HandlerChanged += (sender, e) =>
                {
                    if (sender is Page senderPage)
                    {
                        SetPageThemeAndTransitions(senderPage, isDarkTheme);
                    }
                };
            }
#endif
        }

        public static void SetPageThemeAndTransitions(Page page, bool isDarkTheme)
        {
            if (page != null)
            {
                SetPageTheme(page, isDarkTheme);
#if WINDOWS
                if (!(page is MainPage))
                {
                    Microsoft.UI.Xaml.Controls.Panel p = page?.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Panel;
                    if (p != null)
                    {
                        p.Transitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection()
                        {
                            new Microsoft.UI.Xaml.Media.Animation.EntranceThemeTransition()
                        };
                    }
                }
#endif
            }
        }

        public static void SetViewCursorOnHandler(View layout, GameCursorType cursorType)
        {
#if WINDOWS || GNH_AVALONIA
            if (layout != null)
            {
                layout.HandlerChanged += (sender, e) =>
                {
                    ChangeElementCursor(layout, cursorType);
                };
            }
#endif
        }

#if WINDOWS
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _toolTipBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _toolTipBackgroundBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xE0, 0x2A, 0x2A, 0x2A));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _toolTipBorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x00, 0x00, 0x00));
        private static Microsoft.UI.Xaml.Media.FontFamily _toolTipFont = null;
        //private Microsoft.UI.Xaml.Media.FontFamily _toolTipFont = new Microsoft.UI.Xaml.Media.FontFamily("ms-appx:///Assets/Immortal-Regular.ttf#ImmortalDiablo");
        public static void SetStyledToolTip(View element, string text, Microsoft.UI.Xaml.Media.SolidColorBrush foreground)
        {
            element.HandlerChanged += (s, e) =>
            {
                if (element.Handler?.PlatformView is Microsoft.UI.Xaml.FrameworkElement nativeView)
                {
                    if (_toolTipFont == null)
                        _toolTipFont = new Microsoft.UI.Xaml.Media.FontFamily("ms-appx:///Assets/uwch.ttf#Underwood Champion");
                    var textBlock = new Microsoft.UI.Xaml.Controls.TextBlock
                    {
                        Text = text,
                        TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
                        Foreground = foreground,
                        FontFamily = _toolTipFont,
                        FontSize = 15
                    };
                    var toolTip = new Microsoft.UI.Xaml.Controls.ToolTip
                    {
                        Content = textBlock,
                        Background = _toolTipBackgroundBrush,
                        BorderBrush = _toolTipBorderBrush,
                        BorderThickness = new Microsoft.UI.Xaml.Thickness(1),
                        Padding = new Microsoft.UI.Xaml.Thickness(12)
                    };
                    Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(nativeView, toolTip);
                }
            };
        }
#elif GNH_AVALONIA
        /* Immutable brushes, since these statics may be initialized off the UI thread */
        private static readonly Avalonia.Media.IBrush _toolTipBrush = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromArgb(255, 255, 255, 255));
        private static readonly Avalonia.Media.IBrush _toolTipBackgroundBrush = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromArgb(0xE0, 0x2A, 0x2A, 0x2A));
        private static readonly Avalonia.Media.IBrush _toolTipBorderBrush = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromArgb(0xFF, 0x00, 0x00, 0x00));
        private static Avalonia.Media.FontFamily _toolTipFont = null;
        public static void SetStyledToolTip(View element, string text, Avalonia.Media.IBrush foreground)
        {
            element.HandlerChanged += (s, e) =>
            {
                if (element.Handler?.PlatformView is Avalonia.Controls.Control nativeView)
                {
                    /* Resolved through ACM's font manager, as for a MAUI FontFamily of "Underwood" */
                    if (_toolTipFont == null && element.Handler.MauiContext?.Services?.GetService(typeof(Microsoft.Maui.IFontManager)) is Microsoft.Maui.IFontManager fontManager)
                        _toolTipFont = Avalonia.Controls.Maui.FontManagerExtensions.GetFontFamily(fontManager, Microsoft.Maui.Font.OfSize("Underwood", 15));
                    var textBlock = new Avalonia.Controls.TextBlock
                    {
                        Text = text,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Foreground = foreground,
                        FontSize = 15
                    };
                    if (_toolTipFont != null)
                        textBlock.FontFamily = _toolTipFont;
                    var toolTip = new Avalonia.Controls.ToolTip
                    {
                        Content = textBlock,
                        Background = _toolTipBackgroundBrush,
                        BorderBrush = _toolTipBorderBrush,
                        BorderThickness = new Avalonia.Thickness(1),
                        Padding = new Avalonia.Thickness(12)
                    };
                    Avalonia.Point? lastPointer = null;
                    nativeView.AddHandler(Avalonia.Input.InputElement.PointerMovedEvent, (object sender, Avalonia.Input.PointerEventArgs pe) =>
                    {
                        lastPointer = pe.GetPosition(nativeView);
                    }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
                    Avalonia.Controls.ToolTip.SetPlacement(nativeView, Avalonia.Controls.PlacementMode.Custom);
                    Avalonia.Controls.ToolTip.SetCustomPopupPlacementCallback(nativeView, placement =>
                    {
                        PlaceToolTipAbovePointer(placement, nativeView, lastPointer);
                    });
                    Avalonia.Controls.ToolTip.SetTip(nativeView, toolTip);
                }
            };
        }

        /* Above the label at the pointer's x; where that does not fit, the vertical flip puts it 20 units below the
           pointer, as Avalonia's pointer placement does */
        private static void PlaceToolTipAbovePointer(Avalonia.Controls.Primitives.PopupPositioning.CustomPopupPlacement placement, Avalonia.Controls.Control target, Avalonia.Point? pointer)
        {
            const double pointerOffset = 20.0;
            Avalonia.Rect targetRect = placement.AnchorRectangle;
            Avalonia.Size targetSize = target.Bounds.Size;
            double scaleX = targetSize.Width > 0 ? targetRect.Width / targetSize.Width : 1.0;
            double scaleY = targetSize.Height > 0 ? targetRect.Height / targetSize.Height : 1.0;
            Avalonia.Point localPointer = pointer ?? new Avalonia.Point(0, targetSize.Height);
            double x = targetRect.X + localPointer.X * scaleX;
            double top = targetRect.Top;
            double bottom = Math.Max(top, targetRect.Y + (localPointer.Y + pointerOffset) * scaleY);
            placement.AnchorRectangle = new Avalonia.Rect(x, top, 1, bottom - top);
            placement.Anchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft;
            placement.Gravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.TopRight;
            placement.Offset = default(Avalonia.Point);
        }
#endif

        public static void SetStyledToolTip(View element, string text)
        {
#if WINDOWS || GNH_AVALONIA
            SetStyledToolTip(element, text, _toolTipBrush);
#endif
        }

        public static void SetCreateGHWindow(GHWindow ghwin)
        {
            if(ghwin == null)
                return;
            ghwin.Typeface = GHApp.LatoRegular;
            ghwin.TextColor = SKColors.White;
            ghwin.TextSize = GHConstants.WindowBaseFontSize;
            ghwin.BackgroundColor = SKColors.Transparent;
            switch (ghwin.WindowType)
            {
                case GHWinType.None:
                    break;
                case GHWinType.Message:
                    ghwin.TextSize = GHConstants.WindowMessageFontSize;
                    ghwin.Typeface = GHApp.DejaVuSansMonoTypeface;
                    ghwin.StrokeWidth = ghwin.TextSize / 4.0f;
                    ghwin.AutoPlacement = true;
                    break;
                case GHWinType.Status:
                    ghwin.TextSize = GHConstants.WindowStatusBarFontSize;
                    ghwin.Typeface = GHApp.LatoRegular;
                    ghwin.StrokeWidth = ghwin.TextSize / 4.0f;
                    ghwin.HasShadow = true;
                    ghwin.Left = 0;
                    ghwin.Top = 0;
                    break;
                case GHWinType.Map:
                    ghwin.TextSize = GHConstants.WindowStatusBarFontSize;
                    ghwin.Typeface = GHApp.LatoRegular;
                    ghwin.Left = 0;
                    ghwin.Top = 120;
                    break;
                case GHWinType.Menu:
                    ghwin.TextSize = GHConstants.WindowMenuFontSize;
                    ghwin.Typeface = GHApp.UnderwoodTypeface;
                    ghwin.Left = 0;
                    ghwin.Top = 150;
                    ghwin.CenterHorizontally = true;
                    break;
                case GHWinType.Text:
                    ghwin.TextSize = GHConstants.WindowMenuFontSize;
                    ghwin.Typeface = GHApp.UnderwoodTypeface;
                    ghwin.Left = 0;
                    ghwin.Top = 150;
                    ghwin.CenterHorizontally = true;
                    break;
                case GHWinType.Base:
                    break;
                case GHWinType.Here:
                    ghwin.TextSize = GHConstants.WindowMessageFontSize;
                    ghwin.Typeface = GHApp.DejaVuSansMonoTypeface;
                    ghwin.StrokeWidth = ghwin.TextSize / 4.0f;
                    ghwin.AutoPlacement = true;
                    break;
                case GHWinType.Inventory:
                    break;
                case GHWinType.Reserved_1:
                case GHWinType.Reserved_2:
                case GHWinType.Reserved_3:
                    break;
                case GHWinType.RIP:
                    break;
                case GHWinType.Keypad:
                    break;
                case GHWinType.Overview:
                    break;
                case GHWinType.Worn:
                    break;
            }
        }

        /// <summary>
        /// Checks whether the given URL points to a local or private network address.
        /// Used to determine whether SSL certificate validation should be bypassed
        /// (for development/testing with self-signed certificates).
        /// </summary>
        public static bool IsLocalUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            try
            {
                Uri uri = new Uri(url);
                string host = uri.Host;

                if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
                    return true;

                if (string.Equals(host, "::1", StringComparison.Ordinal))
                    return true;

                if (IPAddress.TryParse(host, out IPAddress ip))
                {
                    /* 127.0.0.0/8 */
                    byte[] bytes = ip.GetAddressBytes();
                    if (bytes.Length == 4)
                    {
                        if (bytes[0] == 127)
                            return true;
                        /* 10.0.0.0/8 */
                        if (bytes[0] == 10)
                            return true;
                        /* 172.16.0.0/12 */
                        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                            return true;
                        /* 192.168.0.0/16 */
                        if (bytes[0] == 192 && bytes[1] == 168)
                            return true;
                    }
                }

                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

#if DEBUG
        /* These two helpers can disable TLS certificate validation, so they are compiled
           into DEBUG builds only. Their sole caller -- the local Overseer development
           address in OverseerPage -- is DEBUG-only as well, and a release binary has no
           business carrying a certificate-validation bypass one call away from a request
           that sends the player's password. IsLocalUrl above stays outside the guard: the
           Android and iOS web view clients call it in release builds. */

        /// <summary>
        /// Creates an HttpClientHandler that bypasses SSL certificate validation
        /// for local/private URLs. Returns null for production URLs.
        /// </summary>
        public static HttpClientHandler CreateHttpClientHandlerForUrl(string url)
        {
            if (!IsLocalUrl(url))
                return null;

            return new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
            };
        }

        /// <summary>
        /// Creates an HttpClient appropriate for the given URL.
        /// For local/private URLs, SSL certificate validation is bypassed.
        /// </summary>
        public static HttpClient CreateHttpClientForUrl(string url, TimeSpan timeout)
        {
            HttpClientHandler handler = CreateHttpClientHandlerForUrl(url);
            HttpClient client;
            if (handler != null)
                client = new HttpClient(handler, disposeHandler: true);
            else
                client = new HttpClient();

            client.Timeout = timeout;
            return client;
        }
#endif


        public static void CleanUp()
        {
            try
            {
                GHSkiaFontPaint ghsfp = _statusBarMeasurePaint;
                if (ghsfp != null)
                {
                    _statusBarMeasurePaint = null;
                    ghsfp.Dispose();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }
    }

    public class TouchEntry
    {
        public SKPoint Location;
        public SKPoint OriginalLocation;
        public DateTime UpdateTime;
        public DateTime PressTime;

        public TouchEntry()
        {

        }
        public TouchEntry(SKPoint loc, DateTime time)
        {
            Location = loc;
            OriginalLocation = loc;
            UpdateTime = time;
            PressTime = time;
        }
    }

    public class TouchSpeedRecord
    {
        public float Distance;
        public float Duration;
        public DateTime TimeStamp;

        public TouchSpeedRecord(float distance, float duration, DateTime time)
        {
            Distance = float.IsNaN(distance) || float.IsInfinity(distance) ? 0.0f : distance;
            Duration = float.IsNaN(duration) || float.IsInfinity(duration) ? 0.0f : duration;
            TimeStamp = time;
        }
    }

#if WINDOWS || WINDOWS_AVALONIA

    public static class DisplaySettingsHelper
    {
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int CDS_UPDATEREGISTRY = 0x01;
        private const int CDS_TEST = 0x02;
        private const int CDS_FULLSCREEN = 0x04;
        private const int DISP_CHANGE_SUCCESSFUL = 0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct DEVMODE
        {
            private const int CCHDEVICENAME = 32;
            private const int CCHFORMNAME = 32;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
            public string dmDeviceName;

            public ushort dmSpecVersion;
            public ushort dmDriverVersion;
            public ushort dmSize;
            public ushort dmDriverExtra;
            public uint dmFields;

            public int dmPositionX;
            public int dmPositionY;
            public uint dmDisplayOrientation;
            public uint dmDisplayFixedOutput;

            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHFORMNAME)]
            public string dmFormName;

            public ushort dmLogPixels;
            public uint dmBitsPerPel;
            public uint dmPelsWidth;
            public uint dmPelsHeight;
            public uint dmDisplayFlags;
            public uint dmDisplayFrequency;
            public uint dmICMMethod;
            public uint dmICMIntent;
            public uint dmMediaType;
            public uint dmDitherType;
            public uint dmReserved1;
            public uint dmReserved2;
            public uint dmPanningWidth;
            public uint dmPanningHeight;
        }

        [DllImport("user32.dll")]
        private static extern int ChangeDisplaySettings(ref DEVMODE devMode, int flags);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        private static DEVMODE originalMode;

        public static void SaveOriginalResolution()
        {
            originalMode = GetDevMode(); // Store original mode to restore later
        }

        public static ScreenResolutionItem GetCurrentResolution()
        {
            return GetScreenResolution("Current", GetDevMode());
        }

        public static ScreenResolutionItem GetOriginalResolution()
        {
            return GetScreenResolution("Original", originalMode);
        }

        private static ScreenResolutionItem GetScreenResolution(string name, DEVMODE dm)
        {
            return new ScreenResolutionItem(name, dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency, 0);
        }

        public static void ChangeResolution(uint width, uint height, uint refreshRate)
        {
            DEVMODE dm = GetDevMode();

            dm.dmPelsWidth = width;
            dm.dmPelsHeight = height;
            dm.dmDisplayFrequency = refreshRate;
            dm.dmFields = 0x00080000 | 0x00100000 | 0x400000; // DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY

#if WINDOWS_AVALONIA
            /* A temporary mode, which Windows reverts when the process ends */
            int result = ChangeDisplaySettings(ref dm, CDS_FULLSCREEN);
#else
            int result = ChangeDisplaySettings(ref dm, CDS_UPDATEREGISTRY);
#endif
            if (result == DISP_CHANGE_SUCCESSFUL)
            {
                GHApp.CurrentScreenResolution = GetScreenResolution("Current", dm);
            }
            else
            {
                GHApp.MaybeWriteGHLog("Failed to change resolution");
            }
        }

        public static void RestoreResolution()
        {
            DEVMODE dm = originalMode;
            dm.dmFields = 0x00080000 | 0x00100000 | 0x400000; // DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY
            int result = ChangeDisplaySettings(ref dm, CDS_UPDATEREGISTRY);
            if (result == DISP_CHANGE_SUCCESSFUL)
            {
                GHApp.CurrentScreenResolution = GetScreenResolution("Current", dm);
            }
            else
            {
                GHApp.MaybeWriteGHLog("Failed to revert screen resolution");
            }
        }

        public static List<ScreenResolutionItem> GetSupportedScreenResolutions()
        {
            var resolutions = new List<ScreenResolutionItem>();
            var devMode = new DEVMODE();
            devMode.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            int i = 0;
            HashSet<string> seen = new HashSet<string>();

            try
            {
                while (EnumDisplaySettings(null, i, ref devMode))
                {
                    string displayName = $"{devMode.dmPelsWidth}x{devMode.dmPelsHeight} @ {devMode.dmDisplayFrequency}Hz";
                    string uniqueKey = $"{devMode.dmPelsWidth}x{devMode.dmPelsHeight}@{devMode.dmDisplayFrequency}";

                    // Avoid duplicate entries (some drivers report duplicates)
                    if (!seen.Contains(uniqueKey))
                    {
                        resolutions.Add(new ScreenResolutionItem(displayName, devMode.dmPelsWidth, devMode.dmPelsHeight, devMode.dmDisplayFrequency, 0));
                        seen.Add(uniqueKey);
                    }

                    i++;
                }
            }
            catch(Exception ex)
            {
                GHApp.MaybeWriteGHLog(ex.Message);
            }

            return resolutions;
        }

        private static DEVMODE GetDevMode()
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm))
                throw new InvalidOperationException("Cannot get display settings");
            return dm;
        }

    }
#endif

#if WINDOWS
    public static class WindowFocusHelper
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        public static bool IsAppWindowFocused(Microsoft.Maui.Controls.Window mauiWindow)
        {
            var nativeWindow = mauiWindow?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
            if (nativeWindow == null)
                return false;

            var hwnd = WindowNative.GetWindowHandle(nativeWindow);
            var foregroundHwnd = GetForegroundWindow();

            return hwnd == foregroundHwnd;
        }

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private static readonly uint _currentProcessId = (uint)Environment.ProcessId;

        /* True when the foreground window, including this app's own popups and dialogs, belongs to this process */
        public static bool IsOwnProcessForeground()
        {
            IntPtr foregroundHwnd = GetForegroundWindow();
            if (foregroundHwnd == IntPtr.Zero)
                return false;
            GetWindowThreadProcessId(foregroundHwnd, out uint processId);
            return processId == _currentProcessId;
        }

        public static string DescribeForeground(Microsoft.UI.Xaml.Window nativeWindow)
        {
            IntPtr foregroundHwnd = GetForegroundWindow();
            if (foregroundHwnd == IntPtr.Zero)
                return "none";
            if (nativeWindow != null && foregroundHwnd == WindowNative.GetWindowHandle(nativeWindow))
                return "main window";
            GetWindowThreadProcessId(foregroundHwnd, out uint processId);
            return processId == _currentProcessId ? "own process" : "other process";
        }
    }
#endif

}
