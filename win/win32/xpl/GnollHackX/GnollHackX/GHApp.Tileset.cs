using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Tileset: the glyph-to-tile tables and tile definitions, and the tile sheets with their memory */
    public static partial class GHApp
    {
        /* The decoded tile sheets' share of UsedBitmapBytes */
        private static long _tileSheetBytes = 0L;
        public static long TileSheetBytes { get { return Interlocked.Read(ref _tileSheetBytes); } }

        public static bool AreTileSheetsLoaded
        {
            get { return _tileMap[0] != null && _tileMap[1] != null && _tileMap[2] != null; }
        }

        /* Main thread only, after every canvas that draws the sheets has stopped painting */
        public static void ReleaseTileSheets()
        {
            SKImage[] images = new SKImage[3];
            int i;
            for (i = 0; i < images.Length; i++)
            {
                images[i] = _tileMap[i];
                _tileMap[i] = null;
            }

            long released = 0L;
            for (i = 0; i < images.Length; i++)
            {
                SKImage image = images[i];
                if (image == null)
                    continue;
                long bytes = image.Info.BytesSize64;
                AddUsedBitmapBytes(-bytes);
                Interlocked.Add(ref _tileSheetBytes, -bytes);
                released += bytes;
                try
                {
                    image.Dispose();
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("ReleaseTileSheets: " + ex.Message);
                }
            }
            AddSentryBreadcrumb("Tile sheets released: " + (released / (1024L * 1024L)) + " MB", GHConstants.SentryGnollHackGeneralCategoryName);
        }

        private async static Task<SKImage> LoadTilesetFromPlatformAssetsAsync(string tilesetName)
        {
            SKImage res = null;
            try
            {
                using (Stream stream = await GHApp.PlatformService.GetPlatformAssetsStreamAsync(GHConstants.AssetsTilesetDirectory, tilesetName))
                {
                    /* A decoded tile sheet is tens of megabytes; decoding it on the UI thread causes ANRs */
                    res = await Task.Run(() =>
                    {
                        /* The image shares the immutable bitmap's pixels, so they outlive the wrapper */
                        using (SKBitmap bmp = SKBitmap.Decode(stream))
                        {
                            bmp.SetImmutable();
                            return SKImage.FromBitmap(bmp);
                        }
                    });
                    if (res != null)
                    {
                        AddUsedBitmapBytes(res.Info.BytesSize64);
                        Interlocked.Add(ref _tileSheetBytes, res.Info.BytesSize64);
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadTilesetFromPlatformAssetsAsync (" + tilesetName + "): " + ex.Message);
            }
            return res;
        }

        public async static Task<SKImage> LoadTilesetAsync(string bitmapName)
        {
            return await LoadTilesetFromPlatformAssetsAsync(bitmapName);
        }

        //public static SKImage LoadTileset(string bitmapName)
        //{
        //    return LoadTilesetFromPlatformAssets(bitmapName);
        //}


        public static bool StartGameDataSet = false;
        public static readonly object Glyph2TileLock = new object();
        public static int[] Glyph2Tile;
        public static byte[] GlyphTileFlags;
        public static short[] Tile2Animation;
        public static short[] Tile2Enlargement;
        public static short[] Tile2Autodraw;
        public static int[] AnimationOffsets;
        public static int[] EnlargementOffsets;
        public static int[] ReplacementOffsets;
        public static int Glyph2TileSize;
        public static SKImage[] _tileMap = new SKImage[GHConstants.MaxTileSheets];
        public static int UsedTileSheets;
        public static int TotalTiles;
        public static int UnexploredGlyph;
        public static int NoGlyph;
        public static int AnimationOff;
        public static int EnlargementOff;
        public static int ReplacementOff;
        public static int GeneralTileOff;
        public static int HitTileOff;
        public static int UITileOff;
        public static int SpellTileOff;
        public static int SkillTileOff;
        public static int CommandTileOff;
        public static int BuffTileOff;
        public static int CursorOff;

        public static int NumberOfGlyphs
        {
            get
            {
                lock (Glyph2TileLock)
                {
                    if (Glyph2Tile == null)
                        return 0;
                    return Glyph2Tile.Length;
                }
            }
        }

        //public static int[] _tilesPerRow = new int[GHConstants.MaxTileSheets];
        //public static int[] TilesPerRow { get { return _tilesPerRow; } }
        public static int[] DummyTilesPerRow = new int[GHConstants.MaxTileSheets];

        public static List<AnimationDefinition> _animationDefs = null;
        public static List<EnlargementDefinition> _enlargementDefs = null;
        public static List<ReplacementDefinition> _replacementDefs = null;
        public static List<AutoDrawDefinition> _autodraws = null;

        public static List<AnimationDefinition> Animations { get { return _animationDefs; } }
        public static List<EnlargementDefinition> Enlargements { get { return _enlargementDefs; } }
        public static List<ReplacementDefinition> Replacements { get { return _replacementDefs; } }
        public static List<AutoDrawDefinition> Autodraws { get { return _autodraws; } }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetIdx(int ntile)
        {
            return ntile < GHConstants.NumberOfTilesPerSheet ? 0 : Math.Min(UsedTileSheets - 1, Math.Max(0, ntile >> GHConstants.PowerOf2ForNumberOfTilesPerSheet));
            //return ntile >> GHConstants.PowerOf2ForNumberOfTilesPerSheet;
            //return ntile < GHConstants.NumberOfTilesPerSheet ? 0 : (Math.Min(UsedTileSheets - 1, Math.Max(0, (ntile / GHConstants.NumberOfTilesPerSheet))));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetX(int ntile, int tileSheetIdx)
        {
            return (((ntile < GHConstants.NumberOfTilesPerSheet ? ntile : ntile % GHConstants.NumberOfTilesPerSheet) % GHConstants.MaxTileSheetWidthInTiles /* _tilesPerRow[tileSheetIdx] */) * GHConstants.TileWidth);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetY(int ntile, int tileSheetIdx)
        {
            return (((ntile < GHConstants.NumberOfTilesPerSheet ? ntile : ntile % GHConstants.NumberOfTilesPerSheet) / GHConstants.MaxTileSheetWidthInTiles /* _tilesPerRow[tileSheetIdx] */) * GHConstants.TileHeight);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void TileSheetXY(int ntile, out int x, out int y)
        {
            //int tileNumberWithinSheet = ntile < GHConstants.NumberOfTilesPerSheet ? ntile : (ntile & (GHConstants.NumberOfTilesPerSheet - 1)); // ntile % GHConstants.NumberOfTilesPerSheet;
            //int tilesPerRowInSheet = GHConstants.MaxTileSheetWidthInTiles; // _tilesPerRow[tileSheetIdx];
            //int row = tileNumberWithinSheet >> GHConstants.PowerOf2ForMaxTileSheetWidthInTiles; // tileNumberWithinSheet / tilesPerRowInSheet;
            int tileNumberWithinSheet = (ntile & (GHConstants.NumberOfTilesPerSheet - 1)); // ntile % GHConstants.NumberOfTilesPerSheet;
            x = (tileNumberWithinSheet & (GHConstants.MaxTileSheetWidthInTiles - 1)) * GHConstants.TileWidth;
            y = (tileNumberWithinSheet >> GHConstants.PowerOf2ForMaxTileSheetWidthInTiles) * GHConstants.TileHeight;
            //x = (tileNumberWithinSheet - row * GHConstants.MaxTileSheetWidthInTiles) * GHConstants.TileWidth;
            //x = (tileNumberWithinSheet % tilesPerRowInSheet) * GHConstants.TileWidth;
        }
    }
}
