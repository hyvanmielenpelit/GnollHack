using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* The user interface bitmaps: backgrounds, buttons, frames, icons, the status and spell symbols, the cached
       images, and the special symbols that name them. The tile sheets are not here */
    public static partial class GHApp
    {
        private static long _usedBitmapBytes = 0L;
        public static ulong UsedBitmapBytes { get { return (ulong)Interlocked.CompareExchange(ref _usedBitmapBytes, 0L, 0L); } set { Interlocked.Exchange(ref _usedBitmapBytes, (long)value); } }
        public static void AddUsedBitmapBytes(long amount)
        {
            Interlocked.Add(ref _usedBitmapBytes, amount);
        }

        public static SKImage MenuBackgroundBitmap;
        public static SKImage OldPaperBackgroundBitmap;
        public static SKImage DarkMarbleBackgroundBitmap;
        public static SKImage LoadingScreenBackgroundBitmap;
        public static SKImage InventorySlotLightBitmap;
        public static SKImage InventorySlotDarkBitmap;
        public static SKImage[] InventoryIconBitmaps;
        public static SKImage ButtonNormalBitmap;
        public static SKImage ButtonSelectedBitmap;
        public static SKImage ButtonDisabledBitmap;

        public static SKImage SimpleFrameTopLeftCornerBitmap;
        public static SKImage SimpleFrameSmallTopLeftCornerBitmap;
        public static SKImage SimpleFrameTopHorizontalBitmap;
        public static SKImage SimpleFrameLeftVerticalBitmap;
        public static SKImage SimpleFrameTransformBitmap;
        public static SKImage SimpleFrameStashAllBitmap;
        public static SKImage SimpleFrameSelectAllBitmap;

        public static SKImage SimpleFrame2TopLeftCornerBitmap;
        public static SKImage SimpleFrame2SmallTopLeftCornerBitmap;
        public static SKImage SimpleFrame2TopHorizontalBitmap;
        public static SKImage SimpleFrame2LeftVerticalBitmap;
        public static SKImage SimpleFrame2TransformBitmap;
        public static SKImage SimpleFrame2StashAllBitmap;
        public static SKImage SimpleFrame2SelectAllBitmap;

        public static SKImage DarkModeSimpleFrameTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrameSmallTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrameTopHorizontalBitmap;
        public static SKImage DarkModeSimpleFrameLeftVerticalBitmap;
        public static SKImage DarkModeSimpleFrameTransformBitmap;
        public static SKImage DarkModeSimpleFrameStashAllBitmap;
        public static SKImage DarkModeSimpleFrameSelectAllBitmap;

        public static SKImage DarkModeSimpleFrame2TopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrame2SmallTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrame2TopHorizontalBitmap;
        public static SKImage DarkModeSimpleFrame2LeftVerticalBitmap;
        public static SKImage DarkModeSimpleFrame2TransformBitmap;
        public static SKImage DarkModeSimpleFrame2StashAllBitmap;
        public static SKImage DarkModeSimpleFrame2SelectAllBitmap;

        public static SKImage ScrollBitmap;
        public static SKImage YouBitmap;

        private static SKImage LoadEmbeddedResourceBitmap(string resourcePath)
        {
            SKImage res = null;
            try
            {
                using (Stream stream = _assembly.GetManifestResourceStream(resourcePath))
                {
                    SKBitmap bmp = SKBitmap.Decode(stream);
                    bmp.SetImmutable();
                    res = SKImage.FromBitmap(bmp);
                    if (res != null)
                        AddUsedBitmapBytes(res.Info.BytesSize64);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadEmbeddedResourceBitmap (" + resourcePath + "): " + ex.Message);
            }
            return res;
        }

        public static SKImage LoadEmbeddedAssetsBitmap(string bitmapName)
        {
            return LoadEmbeddedResourceBitmap(AppResourceName + ".Assets." + bitmapName);
        }

        public static void InitBaseButtonBitmaps()
        {
            ButtonNormalBitmap = LoadEmbeddedAssetsBitmap("button_normal.png");
            ButtonSelectedBitmap = LoadEmbeddedAssetsBitmap("button_selected.png");
            ButtonDisabledBitmap = LoadEmbeddedAssetsBitmap("button_disabled.png");
        }

        public static SKImage LoadEmbeddedUIBitmap(string bitmapName)
        {
            return LoadEmbeddedResourceBitmap(AppResourceName + ".Assets.UI." + bitmapName);
        }

        public static void InitGameBitmaps()
        {
            MenuBackgroundBitmap = LoadEmbeddedUIBitmap("menubackground.png");
            OldPaperBackgroundBitmap = LoadEmbeddedUIBitmap("background-oldpaper.png");
            DarkMarbleBackgroundBitmap = LoadEmbeddedUIBitmap("background-darkmarble.png");
            LoadingScreenBackgroundBitmap = LoadEmbeddedUIBitmap("background-loading-screen.png");

            InventorySlotLightBitmap = LoadEmbeddedUIBitmap("inventory-slot-light.png");
            InventorySlotDarkBitmap = LoadEmbeddedUIBitmap("inventory-slot-dark.png");

            InventoryIconBitmaps = new SKImage[(int)InventorySlotPictureIndices.NumPictureIndices];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.General] = LoadEmbeddedUIBitmap("inventory-icon-weapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.WeaponRight] = LoadEmbeddedUIBitmap("inventory-icon-weapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.WeaponLeft] = LoadEmbeddedUIBitmap("inventory-icon-weapon-left.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Shield] = LoadEmbeddedUIBitmap("inventory-icon-shield.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.SwapWeaponRight] = LoadEmbeddedUIBitmap("inventory-icon-swapweapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.SwapWeaponLeft] = LoadEmbeddedUIBitmap("inventory-icon-swapweapon-left.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Quiver] = LoadEmbeddedUIBitmap("inventory-icon-quiver.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Suit] = LoadEmbeddedUIBitmap("inventory-icon-suit.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Cloak] = LoadEmbeddedUIBitmap("inventory-icon-cloak.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Robe] = LoadEmbeddedUIBitmap("inventory-icon-robe.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Shirt] = LoadEmbeddedUIBitmap("inventory-icon-shirt.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Helmet] = LoadEmbeddedUIBitmap("inventory-icon-helmet.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Gloves] = LoadEmbeddedUIBitmap("inventory-icon-gloves.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Boots] = LoadEmbeddedUIBitmap("inventory-icon-boots.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Bracers] = LoadEmbeddedUIBitmap("inventory-icon-bracers.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Blindfold] = LoadEmbeddedUIBitmap("inventory-icon-blindfold.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Amulet] = LoadEmbeddedUIBitmap("inventory-icon-amulet.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.RingLeft] = LoadEmbeddedUIBitmap("inventory-icon-leftring.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.RingRight] = LoadEmbeddedUIBitmap("inventory-icon-rightring.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1] = LoadEmbeddedUIBitmap("inventory-icon-miscellaneous.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous2] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous3] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous4] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous5] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];

            SimpleFrameTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-topleft.png");
            SimpleFrameSmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-topleft-small.png");
            SimpleFrameTopHorizontalBitmap = LoadEmbeddedUIBitmap("frame-horizontal.png");
            SimpleFrameLeftVerticalBitmap = LoadEmbeddedUIBitmap("frame-vertical.png");
            SimpleFrameTransformBitmap = LoadEmbeddedUIBitmap("frame-transform.png");
            SimpleFrameStashAllBitmap = LoadEmbeddedUIBitmap("frame-stashall.png");
            SimpleFrameSelectAllBitmap = LoadEmbeddedUIBitmap("frame-selectall.png");

            SimpleFrame2TopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-topleft.png");
            SimpleFrame2SmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-topleft-small.png");
            SimpleFrame2TopHorizontalBitmap = LoadEmbeddedUIBitmap("frame2-horizontal.png");
            SimpleFrame2LeftVerticalBitmap = LoadEmbeddedUIBitmap("frame2-vertical.png");
            SimpleFrame2TransformBitmap = LoadEmbeddedUIBitmap("frame2-transform.png");
            SimpleFrame2StashAllBitmap = LoadEmbeddedUIBitmap("frame2-stashall.png");
            SimpleFrame2SelectAllBitmap = LoadEmbeddedUIBitmap("frame2-selectall.png");

            DarkModeSimpleFrameTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-darkmode-topleft.png");
            DarkModeSimpleFrameSmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-darkmode-topleft-small.png");
            DarkModeSimpleFrameTopHorizontalBitmap = LoadEmbeddedUIBitmap("frame-darkmode-horizontal.png");
            DarkModeSimpleFrameLeftVerticalBitmap = LoadEmbeddedUIBitmap("frame-darkmode-vertical.png");
            DarkModeSimpleFrameTransformBitmap = LoadEmbeddedUIBitmap("frame-darkmode-transform.png");
            DarkModeSimpleFrameStashAllBitmap = LoadEmbeddedUIBitmap("frame-darkmode-stashall.png");
            DarkModeSimpleFrameSelectAllBitmap = LoadEmbeddedUIBitmap("frame-darkmode-selectall.png");

            DarkModeSimpleFrame2TopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-topleft.png");
            DarkModeSimpleFrame2SmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-topleft-small.png");
            DarkModeSimpleFrame2TopHorizontalBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-horizontal.png");
            DarkModeSimpleFrame2LeftVerticalBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-vertical.png");
            DarkModeSimpleFrame2TransformBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-transform.png");
            DarkModeSimpleFrame2StashAllBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-stashall.png");
            DarkModeSimpleFrame2SelectAllBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-selectall.png");

            ScrollBitmap = LoadEmbeddedUIBitmap("scroll.png");
            YouBitmap = LoadEmbeddedUIBitmap("you.png");
        }

        private static SKImage _successBitmap;
        private static SKImage _manaBitmap;
        private static SKImage _cooldownBitmap;
        private static SKImage _castsBitmap;
        private static SKImage _addsBitmap;
        private static SKImage _foodBitmap;
        private static SKImage _goldBitmap;
        private static SKImage _recommendedBitmap;

        private static SKImage _spellAbjurationBitmap;
        private static SKImage _spellArcaneBitmap;
        private static SKImage _spellCelestialBitmap;
        private static SKImage _spellClericalBitmap;
        private static SKImage _spellConjurationBitmap;
        private static SKImage _spellDivinationBitmap;
        private static SKImage _spellEnchantmentBitmap;
        private static SKImage _spellHealingBitmap;
        private static SKImage _spellMovementBitmap;
        private static SKImage _spellNatureBitmap;
        private static SKImage _spellNecromancyBitmap;
        private static SKImage _spellTransmutationBitmap;

        public static void InitSymbolBitmaps()
        {
            _successBitmap = LoadEmbeddedUIBitmap("symbol-success.png");
            _manaBitmap = LoadEmbeddedUIBitmap("symbol-mana.png");
            _cooldownBitmap = LoadEmbeddedUIBitmap("symbol-cooldown.png");
            _castsBitmap = LoadEmbeddedUIBitmap("symbol-casts.png");
            _addsBitmap = LoadEmbeddedUIBitmap("symbol-adds.png");
            _foodBitmap = LoadEmbeddedUIBitmap("symbol-food.png");
            _goldBitmap = LoadEmbeddedUIBitmap("symbol-gold.png");
            _recommendedBitmap = LoadEmbeddedUIBitmap("symbol-recommended.png");

            _spellAbjurationBitmap = LoadEmbeddedUIBitmap("symbol-spell-abjuration.png");
            _spellArcaneBitmap = LoadEmbeddedUIBitmap("symbol-spell-arcane.png");
            _spellCelestialBitmap = LoadEmbeddedUIBitmap("symbol-spell-celestial.png");
            _spellClericalBitmap = LoadEmbeddedUIBitmap("symbol-spell-clerical.png");
            _spellConjurationBitmap = LoadEmbeddedUIBitmap("symbol-spell-conjuration.png");
            _spellDivinationBitmap = LoadEmbeddedUIBitmap("symbol-spell-divination.png");

            _spellEnchantmentBitmap = LoadEmbeddedUIBitmap("symbol-spell-enchantment.png");
            _spellHealingBitmap = LoadEmbeddedUIBitmap("symbol-spell-healing.png");
            _spellMovementBitmap = LoadEmbeddedUIBitmap("symbol-spell-movement.png");
            _spellNatureBitmap = LoadEmbeddedUIBitmap("symbol-spell-nature.png");
            _spellNecromancyBitmap = LoadEmbeddedUIBitmap("symbol-spell-necromancy.png");
            _spellTransmutationBitmap = LoadEmbeddedUIBitmap("symbol-spell-transmutation.png");
        }

        public static SKImage _logoBitmap;
        public static SKImage _skillBitmap;
        public static SKImage _polearmBitmap;
        public static SKImage _prevWepBitmap;
        public static SKImage _prevUnwieldBitmap;
        public static SKImage _monsterBitmap;
        public static SKImage _effectsBitmap;
        public static SKImage[] _arrowBitmap = new SKImage[9];
        public static SKImage _orbBorderBitmap;
        public static SKImage _orbFillBitmap;
        public static SKImage _orbFillBitmapRed;
        public static SKImage _orbFillBitmapBlue;
        public static SKImage _orbGlassBitmap;

        public static SKImage _batteryFrameBitmap;
        public static SKImage _batteryRedFrameBitmap;
        public static SKPath _batteryBoltPath; /* In the pixels of _batteryFrameBitmap */
        public static SKPath _batteryPlugPath; /* In the pixels of _batteryFrameBitmap */
        public static SKImage _diskBitmap;
        public static SKImage _diskYellowBitmap;
        public static SKImage _diskRedBitmap;
        public static SKImage _fpsBitmap;
        public static SKImage _memoryBitmap;
        public static SKImage _zoomBitmap;

        public static SKImage _statusWizardBitmap;
        public static SKImage _statusCasualBitmap;
        public static SKImage _statusCasualClassicBitmap;
        public static SKImage _statusModernBitmap;

        public static SKImage _statusDifficultyBitmap;
        public static SKImage _statusDifficultyVeryEasyBitmap;
        public static SKImage _statusDifficultyEasyBitmap;
        public static SKImage _statusDifficultyAverageBitmap;
        public static SKImage _statusDifficultyHardBitmap;
        public static SKImage _statusDifficultyExpertBitmap;
        public static SKImage _statusDifficultyMasterBitmap;
        public static SKImage _statusDifficultyGrandMasterBitmap;

        public static SKImage _statusXPLevelBitmap;
        public static SKImage _statusHDBitmap;
        public static SKImage _statusACBitmap;
        public static SKImage _statusMCBitmap;
        public static SKImage _statusMoveBitmap;
        public static SKImage _statusWeaponStyleBitmap;
        public static SKImage _statusQuiveredWeaponStyleBitmap;
        public static SKImage _statusEmptyHandedBitmap;

        public static SKImage _statusStrBitmap;
        public static SKImage _statusDexBitmap;
        public static SKImage _statusConBitmap;
        public static SKImage _statusIntBitmap;
        public static SKImage _statusWisBitmap;
        public static SKImage _statusChaBitmap;

        public static SKImage _statusAlignmentLawfulBitmap;
        public static SKImage _statusAlignmentNeutralBitmap;
        public static SKImage _statusAlignmentChaoticBitmap;
        public static SKImage _statusAlignmentUnknownBitmap;

        public static SKImage _statusScoreBitmap;
        public static SKImage _statusXPPointsBitmap;
        public static SKImage _statusGoldBitmap;
        public static SKImage _inventoryBitmap;
        public static SKImage _statusTurnsBitmap;
        public static SKImage _statusDungeonLevelBitmap;
        public static SKImage _statusSeparatorBitmap;
        public static SKImage _statusQuickWandBitmap;
        public static SKImage _statusQuickSpellBitmap;

        public static SKImage _searchBitmap;
        public static SKImage _waitBitmap;
        public static SKImage _damageBitmap;

        public static void InitializeArrowButtons()
        {
            _arrowBitmap[0] = LoadEmbeddedUIBitmap("arrow_left.png");
            _arrowBitmap[1] = LoadEmbeddedUIBitmap("arrow_up.png");
            _arrowBitmap[2] = LoadEmbeddedUIBitmap("arrow_right.png");
            _arrowBitmap[3] = LoadEmbeddedUIBitmap("arrow_down.png");
            _arrowBitmap[4] = LoadEmbeddedUIBitmap("arrow_upleft.png");
            _arrowBitmap[5] = LoadEmbeddedUIBitmap("no.png");
            _arrowBitmap[6] = LoadEmbeddedUIBitmap("arrow_upright.png");
            _arrowBitmap[7] = LoadEmbeddedUIBitmap("arrow_downright.png");
            _arrowBitmap[8] = LoadEmbeddedUIBitmap("arrow_downleft.png");
        }

        /* A lightning bolt centered in the level area of battery-frame.png (32 x 64) */
        private static SKPath BuildBatteryBoltPath()
        {
            return BuildPolygonPath(new SKPoint[]
            {
                new SKPoint(18.5f, 20f), new SKPoint(8f, 37.5f), new SKPoint(15f, 37.5f),
                new SKPoint(13.5f, 51f), new SKPoint(24f, 33.5f), new SKPoint(17f, 33.5f)
            });
        }

        /* A power plug centered in the level area of battery-frame.png: two prongs, a body and a cord */
        private static SKPath BuildBatteryPlugPath()
        {
            return BuildPolygonPath(new SKPoint[]
            {
                new SKPoint(10.5f, 21f), new SKPoint(13.5f, 21f), new SKPoint(13.5f, 29f),
                new SKPoint(18.5f, 29f), new SKPoint(18.5f, 21f), new SKPoint(21.5f, 21f),
                new SKPoint(21.5f, 29f), new SKPoint(24f, 29f), new SKPoint(24f, 37f),
                new SKPoint(20f, 42f), new SKPoint(17.75f, 42f), new SKPoint(17.75f, 50f),
                new SKPoint(14.25f, 50f), new SKPoint(14.25f, 42f), new SKPoint(12f, 42f),
                new SKPoint(8f, 37f), new SKPoint(8f, 29f), new SKPoint(10.5f, 29f)
            });
        }

        private static SKPath BuildPolygonPath(SKPoint[] points)
        {
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder builder = new SKPathBuilder())
            {
                builder.AddPoly(points, true);
                return builder.Snapshot();
            }
#else
            SKPath path = new SKPath();
            path.AddPoly(points, true);
            return path;
#endif
        }

        public static void InitializeUIBitmaps()
        {
            _orbBorderBitmap = LoadEmbeddedUIBitmap("orb_border.png");
            _orbFillBitmap = LoadEmbeddedUIBitmap("orb_fill.png");

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White.WithAlpha(204);

                var redbitmap = new SKBitmap(_orbFillBitmap.Width, _orbFillBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            -1.0f, 0,     0,    0, 255f,
                            0,     1.0f,  0,    0, 0,
                            0,     0,     1.0f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_orbFillBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _orbFillBitmapRed = SKImage.FromBitmap(redbitmap);

                var bluebitmap = new SKBitmap(_orbFillBitmap.Width, _orbFillBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var bluecanvas = new SKCanvas(bluebitmap))
                {
                    bluecanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,      0,    0,   0,
                            0,     1.0f,   0,    0,   0,
                            0,     0,     -1.0f, 0,   255f,
                            0,     0,     0,     1,   0
                        });

                    bluecanvas.DrawImage(_orbFillBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                bluebitmap.SetImmutable();
                _orbFillBitmapBlue = SKImage.FromBitmap(bluebitmap);
            }

            _orbGlassBitmap = LoadEmbeddedUIBitmap("orb_glass.png");
            _batteryFrameBitmap = LoadEmbeddedUIBitmap("battery-frame.png");
            if (_batteryBoltPath == null)
                _batteryBoltPath = BuildBatteryBoltPath();
            if (_batteryPlugPath == null)
                _batteryPlugPath = BuildBatteryPlugPath();
            _diskBitmap = LoadEmbeddedUIBitmap("disk.png");
            _fpsBitmap = LoadEmbeddedUIBitmap("fps.png");
            _memoryBitmap = LoadEmbeddedUIBitmap("memory.png");
            _zoomBitmap = LoadEmbeddedUIBitmap("zoom.png");

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var redbitmap = new SKBitmap(_batteryFrameBitmap.Width, _batteryFrameBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     0.0f,  0,    0, 0,
                            0,     0,     0.0f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_batteryFrameBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _batteryRedFrameBitmap = SKImage.FromBitmap(redbitmap);
            }

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var redbitmap = new SKBitmap(_diskBitmap.Width, _diskBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     0.25f,  0,    0, 0,
                            0,     0,     0.25f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_diskBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _diskRedBitmap = SKImage.FromBitmap(redbitmap);
            }

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var yellowbitmap = new SKBitmap(_diskBitmap.Width, _diskBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var yellowcanvas = new SKCanvas(yellowbitmap))
                {
                    yellowcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     1.0f,  0,    0, 0,
                            0,     0,     0.25f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    yellowcanvas.DrawImage(_diskBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                yellowbitmap.SetImmutable();
                _diskYellowBitmap = SKImage.FromBitmap(yellowbitmap);
            }

            _statusWizardBitmap = LoadEmbeddedUIBitmap("status-wizard-mode.png");
            _statusCasualBitmap = LoadEmbeddedUIBitmap("status-casual-mode.png");
            _statusCasualBitmap = LoadEmbeddedUIBitmap("status-casual-mode.png");
            _statusCasualClassicBitmap = LoadEmbeddedUIBitmap("status-casual-classic-mode.png");
            _statusModernBitmap = LoadEmbeddedUIBitmap("status-modern-mode.png");

            _statusDifficultyBitmap = LoadEmbeddedUIBitmap("status-difficulty.png");
            _statusDifficultyVeryEasyBitmap = LoadEmbeddedUIBitmap("status-difficulty-very-easy.png");
            _statusDifficultyEasyBitmap = LoadEmbeddedUIBitmap("status-difficulty-easy.png");
            _statusDifficultyAverageBitmap = LoadEmbeddedUIBitmap("status-difficulty-average.png");
            _statusDifficultyHardBitmap = LoadEmbeddedUIBitmap("status-difficulty-hard.png");
            _statusDifficultyExpertBitmap = LoadEmbeddedUIBitmap("status-difficulty-expert.png");
            _statusDifficultyMasterBitmap = LoadEmbeddedUIBitmap("status-difficulty-master.png");
            _statusDifficultyGrandMasterBitmap = LoadEmbeddedUIBitmap("status-difficulty-grand-master.png");

            _statusXPLevelBitmap = LoadEmbeddedUIBitmap("status-xp-level.png");
            _statusHDBitmap = LoadEmbeddedUIBitmap("status-hd.png");
            _statusACBitmap = LoadEmbeddedUIBitmap("status-ac.png");
            _statusMCBitmap = LoadEmbeddedUIBitmap("status-mc.png");
            _statusMoveBitmap = LoadEmbeddedUIBitmap("status-move.png");
            _statusWeaponStyleBitmap = LoadEmbeddedUIBitmap("status-weapon-style.png");
            _statusQuiveredWeaponStyleBitmap = LoadEmbeddedUIBitmap("status-quivered-weapon-style.png");
            _statusEmptyHandedBitmap = LoadEmbeddedUIBitmap("status-empty-handed.png");

            _statusStrBitmap = LoadEmbeddedUIBitmap("status-stats-str.png");
            _statusDexBitmap = LoadEmbeddedUIBitmap("status-stats-dex.png");
            _statusConBitmap = LoadEmbeddedUIBitmap("status-stats-con.png");
            _statusIntBitmap = LoadEmbeddedUIBitmap("status-stats-int.png");
            _statusWisBitmap = LoadEmbeddedUIBitmap("status-stats-wis.png");
            _statusChaBitmap = LoadEmbeddedUIBitmap("status-stats-cha.png");

            _statusAlignmentLawfulBitmap = LoadEmbeddedUIBitmap("status-align-lawful.png");
            _statusAlignmentNeutralBitmap = LoadEmbeddedUIBitmap("status-align-neutral.png");
            _statusAlignmentChaoticBitmap = LoadEmbeddedUIBitmap("status-align-chaotic.png");
            _statusAlignmentUnknownBitmap = LoadEmbeddedUIBitmap("status-align-unknown.png");

            _statusXPPointsBitmap = LoadEmbeddedUIBitmap("status-xp-points.png");
            _statusScoreBitmap = LoadEmbeddedUIBitmap("status-score.png");
            _statusGoldBitmap = LoadEmbeddedUIBitmap("status-gold.png");
            _inventoryBitmap = LoadEmbeddedUIBitmap("inventory.png");
            _statusTurnsBitmap = LoadEmbeddedUIBitmap("status-turns.png");
            _statusDungeonLevelBitmap = LoadEmbeddedUIBitmap("status-dungeon-level.png");
            _statusQuickWandBitmap = LoadEmbeddedUIBitmap("status-quick-wand.png");
            _statusQuickSpellBitmap = LoadEmbeddedUIBitmap("status-quick-spell.png");
            _statusSeparatorBitmap = LoadEmbeddedUIBitmap("status-separator.png");

            _searchBitmap = LoadEmbeddedUIBitmap("search.png");
            _waitBitmap = LoadEmbeddedUIBitmap("wait.png");
            _damageBitmap = LoadEmbeddedUIBitmap("symbol-damage.png");
            _statusSeparatorBitmap = LoadEmbeddedUIBitmap("status-separator.png");
        }

        public static SKImage GetSpecialSymbol(string str, out SKRect source_rect)
        {
            source_rect = new SKRect();
            if (str == null || str.Length < 4 || str[0] != '&') //!str.StartsWith('&'))
                return null;

            SKImage bitmap = null;
            string trimmedStr = str.Trim();
            int strLength = trimmedStr.Length;
            //if (!_specialSymbolMap.TryGetValue(trimmedStr, out bitmap))
            //{
            //    bitmap = null;
            //}
            switch (strLength)
            {
                case 9:
                    if (trimmedStr == "&success;")
                    {
                        bitmap = _successBitmap;
                    }
                    break;
                case 8:
                    if (trimmedStr == "&damage;")
                    {
                        bitmap = _damageBitmap;
                    }
                    break;
                case 7:
                    if (trimmedStr == "&casts;")
                    {
                        bitmap = _castsBitmap;
                    }
                    else if (trimmedStr == "&spabj;")
                    {
                        bitmap = _spellAbjurationBitmap;
                    }
                    else if (trimmedStr == "&sparc;")
                    {
                        bitmap = _spellArcaneBitmap;
                    }
                    else if (trimmedStr == "&spcel;")
                    {
                        bitmap = _spellCelestialBitmap;
                    }
                    else if (trimmedStr == "&spcle;")
                    {
                        bitmap = _spellClericalBitmap;
                    }
                    else if (trimmedStr == "&spcon;")
                    {
                        bitmap = _spellConjurationBitmap;
                    }
                    else if (trimmedStr == "&spdiv;")
                    {
                        bitmap = _spellDivinationBitmap;
                    }
                    else if (trimmedStr == "&spenc;")
                    {
                        bitmap = _spellEnchantmentBitmap;
                    }
                    else if (trimmedStr == "&sphea;")
                    {
                        bitmap = _spellHealingBitmap;
                    }
                    else if (trimmedStr == "&spmov;")
                    {
                        bitmap = _spellMovementBitmap;
                    }
                    else if (trimmedStr == "&spnat;")
                    {
                        bitmap = _spellNatureBitmap;
                    }
                    else if (trimmedStr == "&spnec;")
                    {
                        bitmap = _spellNecromancyBitmap;
                    }
                    else if (trimmedStr == "&sptra;")
                    {
                        bitmap = _spellTransmutationBitmap;
                    }
                    break;
                case 6:
                    if (trimmedStr == "&mana;")
                    {
                        bitmap = _manaBitmap;
                    }
                    else if (trimmedStr == "&cool;")
                    {
                        bitmap = _cooldownBitmap;
                    }
                    else if (trimmedStr == "&adds;")
                    {
                        bitmap = _addsBitmap;
                    }
                    else if (trimmedStr == "&food;")
                    {
                        bitmap = _foodBitmap;
                    }
                    else if (trimmedStr == "&gold;")
                    {
                        bitmap = _goldBitmap;
                    }
                    break;
                case 5:
                    if (trimmedStr == "&rec;")
                    {
                        bitmap = _recommendedBitmap;
                    }
                    break;
                case 4:
                    if (trimmedStr == "&AC;")
                    {
                        bitmap = _statusACBitmap;
                    }
                    else if (trimmedStr == "&MC;")
                    {
                        bitmap = _statusMCBitmap;
                    }
                    break;
                default:
                    break;
            }

            if (bitmap != null)
            {
                source_rect.Right = bitmap.Width;
                source_rect.Bottom = bitmap.Height;
            }
            return bitmap;
        }

        public static SKImage GetSpecialSymbol(ReadOnlySpan<char> span, out SKRect source_rect)
        {
            source_rect = new SKRect();
            if (span.IsEmpty || span.Length < 4 || span[0] != '&')
                return null;

            SKImage bitmap = null;
            ReadOnlySpan<char> trimmedSpan = span.Trim();
            int spanLength = trimmedSpan.Length;
            switch (spanLength)
            {
                case 9:
                    if (trimmedSpan.SequenceEqual("&success;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _successBitmap;
                    }
                    break;
                case 8:
                    if (trimmedSpan.SequenceEqual("&damage;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _damageBitmap;
                    }
                    break;
                case 7:
                    if (trimmedSpan.SequenceEqual("&casts;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _castsBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spabj;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellAbjurationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sparc;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellArcaneBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcel;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellCelestialBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcle;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellClericalBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcon;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellConjurationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spdiv;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellDivinationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spenc;"
#if !GNH_MAUI
                .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellEnchantmentBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sphea;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellHealingBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spmov;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellMovementBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spnat;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellNatureBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spnec;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellNecromancyBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sptra;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellTransmutationBitmap;
                    }
                    break;
                case 6:
                    if (trimmedSpan.SequenceEqual("&mana;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _manaBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&cool;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _cooldownBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&adds;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _addsBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&food;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _foodBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&gold;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _goldBitmap;
                    }
                    break;
                case 5:
                    if (trimmedSpan.SequenceEqual("&rec;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _recommendedBitmap;
                    }
                    break;
                case 4:
                    if (trimmedSpan.SequenceEqual("&AC;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _statusACBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&MC;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _statusMCBitmap;
                    }
                    break;
                default:
                    break;
            }

            if (bitmap != null)
            {
                source_rect.Right = bitmap.Width;
                source_rect.Bottom = bitmap.Height;
            }
            return bitmap;
        }

        static readonly ConcurrentDictionary<string, SKImage> _cachedBitmaps = new ConcurrentDictionary<string, SKImage>();

        public static void InitBaseCachedBitmaps()
        {
            try
            {
                _cachedBitmaps.Clear();
                string[] cachedBitmaps = new string[]
                {
                AppResourceName + ".Assets.UI.missing_icon.png",
                AppResourceName + ".Assets.FMOD-Logo-192-White.png",
                AppResourceName + ".Assets.gnollhack-logo-test-2.png",
                AppResourceName + ".Assets.gnollhack-icon-v2-512.png",
                AppResourceName + ".Assets.button_normal.png",
                AppResourceName + ".Assets.button_disabled.png",
                AppResourceName + ".Assets.button_selected.png",
                };
                foreach (string imagePath in cachedBitmaps)
                {
                    using (Stream stream = _assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage res = SKImage.FromBitmap(newBitmap);
                            _cachedBitmaps.TryAdd("resource://" + imagePath, res);
                            if (res != null)
                                AddUsedBitmapBytes(res.Info.BytesSize64);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static void InitAdditionalCachedBitmaps()
        {
            try
            {
                string[] cachedBitmaps = new string[]
                {
                AppResourceName + ".Assets.UI.yes.png",
                AppResourceName + ".Assets.UI.yestoall.png",
                AppResourceName + ".Assets.UI.no.png",
                AppResourceName + ".Assets.UI.cancel.png",
                AppResourceName + ".Assets.UI.inventory.png",
                AppResourceName + ".Assets.UI.leftring.png",
                AppResourceName + ".Assets.UI.rightring.png",
                AppResourceName + ".Assets.UI.load.png",
                AppResourceName + ".Assets.UI.name.png",
                AppResourceName + ".Assets.UI.dropmany.png",
                AppResourceName + ".Assets.UI.page-previous.png",
                AppResourceName + ".Assets.UI.page-next.png",
                AppResourceName + ".Assets.UI.stone-look-off.png",
                AppResourceName + ".Assets.UI.stone-look-on.png",
                AppResourceName + ".Assets.UI.stone-autocenter-off.png",
                AppResourceName + ".Assets.UI.stone-autocenter-on.png",
                AppResourceName + ".Assets.UI.stone-minimap-off.png",
                AppResourceName + ".Assets.UI.stone-minimap-on.png",
                AppResourceName + ".Assets.UI.stone-travel-off.png",
                AppResourceName + ".Assets.UI.stone-travel-on.png",
                AppResourceName + ".Assets.UI.stone-altmap-off.png",
                AppResourceName + ".Assets.UI.stone-altmap-on.png",
                AppResourceName + ".Assets.UI.stairs-down.png",
                AppResourceName + ".Assets.UI.stairs-up.png",
                AppResourceName + ".Assets.UI.chat.png",
                AppResourceName + ".Assets.UI.pickup.png",
                AppResourceName + ".Assets.UI.eat.png",
                AppResourceName + ".Assets.UI.pray.png",
                AppResourceName + ".Assets.UI.offer.png",
                AppResourceName + ".Assets.UI.loot.png",
                AppResourceName + ".Assets.UI.lastitem.png",
                AppResourceName + ".Assets.UI.conduct.png",
                AppResourceName + ".Assets.UI.manual.png",
                AppResourceName + ".Assets.UI.delphi.png",
                AppResourceName + ".Assets.UI.oracle.png",
                AppResourceName + ".Assets.UI.chronicle.png",
                AppResourceName + ".Assets.UI.music.png",
                AppResourceName + ".Assets.UI.you.png",
                AppResourceName + ".Assets.tombstone.png",
                AppResourceName + ".Assets.UI.achievement-page.png",
                AppResourceName + ".Assets.UI.achievement-category.png",
                AppResourceName + ".Assets.UI.achievement-gained.png",
                AppResourceName + ".Assets.UI.achievement-locked.png",
                };
                foreach (string imagePath in cachedBitmaps)
                {
                    using (Stream stream = _assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage res = SKImage.FromBitmap(newBitmap);
                            _cachedBitmaps.TryAdd("resource://" + imagePath, res);
                            if (res != null)
                                AddUsedBitmapBytes(res.Info.BytesSize64);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static SKImage GetCachedImageSourceBitmap(string sourcePath, bool addToCache)
        {
            if (sourcePath == null || sourcePath == "")
                return null;

            try
            {
                SKImage bitmap;
                if (!_cachedBitmaps.TryGetValue(sourcePath, out bitmap))
                {
                    string imagePath = sourcePath.Length > 11 && sourcePath.Substring(0, 11) == "resource://" ? sourcePath.Substring(11) : sourcePath;
                    Assembly assembly = typeof(App).GetTypeInfo().Assembly;
                    using (Stream stream = assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage newImage = SKImage.FromBitmap(newBitmap);
                            if (addToCache)
                                _cachedBitmaps.TryAdd(sourcePath, newImage);
                            if (newImage != null)
                                AddUsedBitmapBytes(newImage.Info.BytesSize64);

                            return newImage;
                        }
                    }
                }
                else
                    return bitmap;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            return null;
        }
    }
}
