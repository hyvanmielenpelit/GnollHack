using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    /* Autodraws: DrawAutoDraw and its helpers, which draw a tile's computed parts such as wall ends, the contents
       of bookshelves, jars and weapon racks, candles, long worms and the ball and chain, with the cache of drawn
       bitmaps and the bitmap they are drawn into. */
    public partial class GamePage
    {
        private SKBitmap _paintBitmap = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);

        private bool IsNoWallEndAutoDraw(int x, int y)
        {
            if (!GHUtils.isok(x, y))
                return true;

            ref LayerInfo layers = ref _mapData[x, y].Layers;
            int floorGlyph;
            unsafe
            {
                floorGlyph = layers.layer_gui_glyphs[(int)layer_types.LAYER_FLOOR];
            }
            if (floorGlyph == GHApp.UnexploredGlyph || floorGlyph == GHApp.NoGlyph)
                return true;

            if ((layers.layer_flags & (ulong)LayerFlags.LFLAGS_NO_WALL_END_AUTODRAW) != 0)
                return true;

            return false;
        }

        /* Bit-packed cache key: autodraw[8] | fillPct[7] | stage[2] = 17 bits */
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ComputeAutodrawCacheKey(int autodraw, double fillPercentage, int stage)
        {
            return (autodraw << 9)
                 | ((int)(fillPercentage * 100) << 2)
                 | (stage & 0x3);
        }

        /* Guards _savedAutoDrawBitmaps and _paintBitmap, which the map, menu and glyph image paints use from
           different threads. Paints only TryEnter it and fall back to a bitmap of their own; only
           DisposePaintResources, on the UI thread, waits for it. Held until a cached bitmap has been drawn. */
        private readonly object _saveAutoDrawLock = new object();
        /* Set when a memory-warning clear found the lock busy; the next holder clears the cache */
        private int _autoDrawClearRequested = 0;
        Dictionary<int, SKBitmap> _savedAutoDrawBitmaps = new Dictionary<int, SKBitmap>();

        /* Caller holds _saveAutoDrawLock */
        private void ClearAutoDrawCache()
        {
            foreach (SKBitmap bmp in _savedAutoDrawBitmaps.Values)
                bmp?.Dispose();
            _savedAutoDrawBitmaps.Clear();
        }

        public void DrawAutoDraw(int autodraw, SKCanvas canvas, bool delayedDraw, SKPaint paint, ObjectDataItem otmp_round,
            int layer_idx, int mapx, int mapy,
            bool tileflag_halfsize, bool tileflag_normalobjmissile, bool tileflag_fullsizeditem,
            float tx, float ty, float width, float height,
            float scale, float targetscale, float scaled_x_padding, float scaled_y_padding, float scaled_tile_height,
            bool is_inventory, bool drawwallends, bool usingGL, bool highFilterQuality, bool fixRects, bool fixFiltering)
        {
            ref MapData currentCell = ref _mapData[mapx, mapy];
            ref LayerInfo currentLayerInfo = ref currentCell.Layers;

            if (delayedDraw)
            {
                _drawCommands.Add(new GHDrawCommand(canvas.TotalMatrix, paint.Color, paint.ColorFilter, mapx, mapy, new AutoDrawParameterDefinition(autodraw, otmp_round, layer_idx,
                     tileflag_halfsize, tileflag_normalobjmissile, tileflag_fullsizeditem,
                     tx, ty, width, height, scale, targetscale, scaled_x_padding, scaled_y_padding, scaled_tile_height,
                     is_inventory, drawwallends)));
                return;
            }

            /******************/
            /* AUTODRAW START */
            /******************/
            if (GHApp._autodraws != null && autodraw != 0)
            {
                float opaqueness = 1;
                int sheet_idx = 0;
                float extra_y_padding = 0;
                if (!is_inventory)
                {
                    if (tileflag_normalobjmissile)
                    {
                        if (!tileflag_fullsizeditem)
                            extra_y_padding += (height - scaled_tile_height) / 2;
                    }
                    else if (tileflag_halfsize)
                    {
                        extra_y_padding += height / 2;
                    }
                }

                if (drawwallends && GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_REPLACE_WALL_ENDS)
                {
                    Span<int> corner_x = stackalloc int[2] { 0, 0 };
                    Span<int> corner_y = stackalloc int[2] { 0, 0 };
                    for (byte dir = 0; dir < 4; dir++)
                    {
                        byte dir_bit = (byte)(1 << dir);
                        if ((GHApp._autodraws[autodraw].flags & dir_bit) != 0)
                        {
                            int rx = 0;
                            int ry = 0;
                            switch (dir)
                            {
                                case 0:
                                    rx = mapx - 1;
                                    ry = mapy;
                                    corner_x[0] = mapx;
                                    corner_y[0] = mapy - 1;
                                    corner_x[1] = mapx;
                                    corner_y[1] = mapy + 1;
                                    break;
                                case 1:
                                    rx = mapx + 1;
                                    ry = mapy;
                                    corner_x[0] = mapx;
                                    corner_y[0] = mapy - 1;
                                    corner_x[1] = mapx;
                                    corner_y[1] = mapy + 1;
                                    break;
                                case 2:
                                    rx = mapx;
                                    ry = mapy - 1;
                                    corner_x[0] = mapx - 1;
                                    corner_y[0] = mapy;
                                    corner_x[1] = mapx + 1;
                                    corner_y[1] = mapy;
                                    break;
                                case 3:
                                    rx = mapx;
                                    ry = mapy + 1;
                                    corner_x[0] = mapx - 1;
                                    corner_y[0] = mapy;
                                    corner_x[1] = mapx + 1;
                                    corner_y[1] = mapy;
                                    break;
                                default:
                                    break;
                            }

                            if (IsNoWallEndAutoDraw(rx, ry)) // NO_WALL_END_AUTODRAW(rx, ry))
                            {
                                /* No action */
                            }
                            else
                            {
                                for (int corner = 0; corner <= 1; corner++)
                                {
                                    int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                                    int atile = GHApp.Glyph2Tile[source_glyph];
                                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                    int at_x, at_y;
                                    GHApp.TileSheetXY(atile, out at_x, out at_y);

                                    SKRect source_rt = new SKRect();
                                    switch (dir)
                                    {
                                        case 0: /* left */
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner])) // NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph2; /* S_vwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            source_rt.Left = at_x;
                                            source_rt.Right = source_rt.Left + 12;
                                            if (corner == 0)
                                            {
                                                source_rt.Top = at_y;
                                                source_rt.Bottom = at_y + 18;
                                            }
                                            else
                                            {
                                                source_rt.Top = at_y + 18;
                                                source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            }
                                            break;
                                        case 1: /* right */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph2; /* S_vwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            source_rt.Right = at_x + GHConstants.TileWidth;
                                            source_rt.Left = source_rt.Right - 12;
                                            if (corner == 0)
                                            {
                                                source_rt.Top = at_y;
                                                source_rt.Bottom = at_y + 18;
                                            }
                                            else
                                            {
                                                source_rt.Top = at_y + 18;
                                                source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            }
                                            break;
                                        case 2: /* up */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph3; /* S_hwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            if (corner == 0)
                                            {
                                                source_rt.Left = at_x;
                                                source_rt.Right = at_x + GHConstants.TileWidth / 2;
                                            }
                                            else
                                            {
                                                source_rt.Left = at_x + GHConstants.TileWidth / 2;
                                                source_rt.Right = at_x + GHConstants.TileWidth;
                                            }
                                            source_rt.Top = at_y;
                                            source_rt.Bottom = source_rt.Top + 12;
                                            break;
                                        case 3: /* down */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph3; /* S_hwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            if (corner == 0)
                                            {
                                                source_rt.Left = at_x;
                                                source_rt.Right = at_x + GHConstants.TileWidth / 2;
                                            }
                                            else
                                            {
                                                source_rt.Left = at_x + GHConstants.TileWidth / 2;
                                                source_rt.Right = at_x + GHConstants.TileWidth;
                                            }
                                            source_rt.Top = at_y + 12;
                                            source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            break;
                                        default:
                                            break;
                                    }

                                    SKRect target_rt = new SKRect();
                                    target_rt.Left = tx + (targetscale * (float)(source_rt.Left - at_x));
                                    target_rt.Right = tx + (targetscale * (float)(source_rt.Right - at_x));
                                    target_rt.Top = ty + (targetscale * (float)(source_rt.Top - at_y));
                                    target_rt.Bottom = ty + (targetscale * (float)(source_rt.Bottom - at_y));
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                    canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                        new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                        paint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                }
                            }
                        }
                    }
                }
                else if (
                    ((GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CHAIN || GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_BALL) 
                      && (otmp_round == null || otmp_round.OtypData.is_uchain != 0 || otmp_round.OtypData.is_uball != 0) /* Currently a small kludge to ensure that the autodraw applies only to uchain and uball */
                    )
                    /*|| autodraw_u_punished*/)
                {
                    DrawChain(canvas, paint, ref currentLayerInfo, autodraw, false, width, height, ty, tx, scale, targetscale, usingGL, highFilterQuality, fixRects, fixFiltering);
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_LONG_WORM)
                {
                    /* Long worm here */

                    int source_glyph_seg_end = GHApp._autodraws[autodraw].source_glyph;
                    int source_glyph_seg_dir_out = GHApp._autodraws[autodraw].source_glyph2;
                    int source_glyph_seg_dir_in = GHApp._autodraws[autodraw].source_glyph2 + 4;
                    int source_glyph_seg_layer = GHApp._autodraws[autodraw].source_glyph3;
                    int drawing_tail = GHApp._autodraws[autodraw].flags;
                    int wdir_out = currentLayerInfo.wsegdir;
                    int wdir_in = currentLayerInfo.reverse_prev_wsegdir;
                    bool is_head = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_HEAD) != 0;
                    bool is_tailend = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_TAILEND) != 0;
                    for (int wlayer = 0; wlayer < 5; wlayer++)
                    {
                        int source_glyph = GHApp.NoGlyph;
                        bool hflip_seg = false;
                        bool vflip_seg = false;
                        switch (wlayer)
                        {
                            case 0:
                            case 2:
                            case 4:
                                if (is_head || is_tailend)
                                    continue;
                                source_glyph = source_glyph_seg_layer + wlayer / 2;
                                break;
                            case 1:
                                source_glyph = is_tailend ? GHApp.NoGlyph : is_head ? source_glyph_seg_end : source_glyph_seg_dir_in;
                                break;
                            case 3:
                                source_glyph = is_tailend ? source_glyph_seg_end : is_head ? GHApp.NoGlyph : source_glyph_seg_dir_out;
                                break;
                            default:
                                break;
                        }

                        if (source_glyph != GHApp.NoGlyph)
                        {
                            int wdir = (wlayer == 1 ? wdir_in : wlayer == 3 ? wdir_out : 0);
                            switch (wdir)
                            {
                                case 1:
                                    source_glyph += 2;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 2:
                                    source_glyph += 0;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 3:
                                    source_glyph += 3;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 4:
                                    source_glyph += 1;
                                    hflip_seg = true;
                                    vflip_seg = false;
                                    break;
                                case 5:
                                    source_glyph += 3;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 6:
                                    source_glyph += 0;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 7:
                                    source_glyph += 2;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 8:
                                    source_glyph += 1;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                default:
                                    break;
                            }

                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            int worm_source_x = at_x;
                            int worm_source_y = at_y;
                            int worm_source_width = GHConstants.TileWidth;
                            int worm_source_height = GHConstants.TileHeight;
                            SKRect sourcerect = new SKRect(worm_source_x, worm_source_y, worm_source_x + worm_source_width, worm_source_y + worm_source_height);

                            float target_x = tx;
                            float target_y = ty;
                            float target_width = ((float)worm_source_width * targetscale);
                            float target_height = ((float)worm_source_height * targetscale);
                            SKRect targetrect;
                            targetrect = new SKRect(0, 0, target_width, target_height);

                            canvas.Save();
                            try
                            {
                                canvas.Translate(target_x + (hflip_seg ? width : 0), target_y + (vflip_seg ? height : 0));
                                canvas.Scale(hflip_seg ? -1 : 1, vflip_seg ? -1 : 1, 0, 0);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_BOOKSHELF_CONTENTS && otmp_round != null && otmp_round.HasContainedObjs)
                {
                    int num_shelves = 4;
                    int y_to_first_shelf = 49;
                    int shelf_start = 8;
                    int shelf_width = 50;
                    int shelf_height = 10;
                    int shelf_border_height = 2;
                    int shelf_item_width = 5;
                    int src_book_x = 0;
                    int src_book_y = 0;
                    int src_scroll_x = 5;
                    int src_scroll_y = 0;
                    int cnt = 0;
                    int items_per_row = shelf_width / shelf_item_width;
                    foreach (ObjectDataItem contained_obj in otmp_round.ContainedObjsEnumerable)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (contained_obj.ObjData.oclass == (int)obj_class_types.SPBOOK_CLASS)
                        {
                            src_x = src_book_x;
                            src_y = src_book_y;
                        }
                        else if (contained_obj.ObjData.oclass == (int)obj_class_types.SCROLL_CLASS)
                        {
                            src_x = src_scroll_x;
                            src_y = src_scroll_y;
                        }
                        else
                            continue;

                        for (int item_idx = 0; item_idx < contained_obj.ObjData.quan; item_idx++)
                        {
                            int item_row = cnt / items_per_row;
                            int item_xpos = cnt % items_per_row;

                            if (item_row >= num_shelves)
                                break;

                            dest_y = (y_to_first_shelf + item_row * (shelf_height + shelf_border_height)) * scale * targetscale;
                            dest_x = (shelf_start + item_xpos * shelf_item_width) * scale * targetscale;

                            int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            SKRect source_rt = new SKRect();
                            source_rt.Left = at_x + src_x;
                            source_rt.Right = source_rt.Left + shelf_item_width;
                            source_rt.Top = at_y + src_y;
                            source_rt.Bottom = source_rt.Top + shelf_height;

                            float target_x = tx + dest_x;
                            float target_y = ty + dest_y;
                            float target_width = targetscale * scale * source_rt.Width;
                            float target_height = targetscale * scale * source_rt.Height;
                            SKRect target_rt;
                            target_rt = new SKRect(0, 0, target_width, target_height);

                            canvas.Save();
                            try
                            {
                                canvas.Translate(target_x, target_y);
                                canvas.Scale(1, 1, 0, 0);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                            cnt++;
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_WEAPON_RACK_CONTENTS && otmp_round != null && otmp_round.HasContainedObjs)
                {
                    int y_to_rack_top = 31;
                    int rack_start = 0; /* Assume weapons are drawn reasonably well in the center */
                    int rack_width = 48;
                    int rack_height = GHConstants.TileHeight - y_to_rack_top;
                    int rack_item_spacing = 6;
                    int cnt = 0;
                    foreach (ObjectDataItem contained_obj in otmp_round.ContainedObjsEnumerable)
                    {
                        int source_glyph = Math.Abs(contained_obj.ObjData.gui_glyph);
                        if (source_glyph <= 0 || source_glyph == GHApp.NoGlyph)
                            continue;
                        bool has_floor_tile = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HAS_FLOOR_TILE) != 0; // artidx > 0 ? has_artifact_floor_tile(artidx) : has_obj_floor_tile(contained_obj);
                        bool is_height_clipping = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HEIGHT_IS_CLIPPING) != 0;
                        bool fullsizeditem = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FULL_SIZED_ITEM) != 0;
                        int cobj_height = contained_obj.OtypData.tile_height; // artidx ? artilist[artidx].tile_floor_height : OBJ_TILE_HEIGHT(contained_obj->otyp);
                        int artidx = contained_obj.ObjData.oartifact;
                        float dest_x = 0, dest_y = 0;
                        int src_x = 0, src_y = fullsizeditem || has_floor_tile ? 0 : GHConstants.TileHeight / 2;
                        int item_width = has_floor_tile || is_height_clipping ? GHConstants.TileHeight / 2 : cobj_height > 0 ? cobj_height : GHConstants.TileHeight / 2;
                        int item_height = has_floor_tile || is_height_clipping ? GHConstants.TileWidth : (item_width * GHConstants.TileWidth) / (GHConstants.TileHeight / 2);
                        int padding = (GHConstants.TileHeight / 2 - item_width) / 2;
                        int vertical_padding = (GHConstants.TileWidth - item_height) / 2;
                        if (contained_obj.ObjData.oclass != (int)obj_class_types.WEAPON_CLASS)
                            continue;

                        int item_xpos = cnt / 2 * rack_item_spacing;
                        if (item_xpos >= rack_width / 2)
                            break;

                        dest_y = (y_to_rack_top + vertical_padding) * scale * targetscale;
                        dest_x = (cnt % 2 == 0 ? rack_start + item_xpos + padding : GHConstants.TileWidth - item_width - rack_start - item_xpos - padding) * scale * targetscale;

                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + (fullsizeditem ? GHConstants.TileHeight : GHConstants.TileHeight / 2);

                        float original_width = source_rt.Right - source_rt.Left;
                        float original_height = source_rt.Bottom - source_rt.Top;
                        float rotated_width = original_height;
                        float rotated_height = original_width;

                        float content_scale = fullsizeditem || has_floor_tile || is_height_clipping ? 1.0f : item_width / 48.0f;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * content_scale * original_width; //(float)item_width;
                        float target_height = targetscale * scale * content_scale * original_height; //((float)item_width * rotated_height) / rotated_width;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            canvas.RotateDegrees(-90);
                            canvas.Translate(-target_width, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                        cnt++;
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CANDELABRUM_CANDLES && (otmp_round != null || layer_idx == (int)layer_types.LAYER_MISSILE))
                {
                    float y_start = scaled_y_padding + extra_y_padding;
                    float x_start = scaled_x_padding;
                    int x_padding = 13;
                    int item_width = 6;
                    int item_height = 13;
                    int src_unlit_x = 0;
                    int src_unlit_y = 10;
                    int src_lit_x = 6 * (1 + (int)GHApp._autodraws[autodraw].flags);
                    int src_lit_y = 10;
                    short missile_special_quality = currentLayerInfo.missile_special_quality;
                    bool missile_lamplit = (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_LIT) != 0;

                    for (int cidx = 0; cidx < Math.Min((short)7, otmp_round != null ? otmp_round.ObjData.special_quality : missile_special_quality); cidx++)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (otmp_round != null ? otmp_round.LampLit : missile_lamplit)
                        {
                            src_x = src_lit_x;
                            src_y = src_lit_y;
                        }
                        else
                        {
                            src_x = src_unlit_x;
                            src_y = src_unlit_y;
                        }

                        int item_xpos = cidx;

                        dest_y = y_start;
                        dest_x = x_start + ((float)(x_padding + item_xpos * item_width) * scale * targetscale);

                        int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + item_width;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + item_height;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * source_rt.Width;
                        float target_height = targetscale * scale * source_rt.Height;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_LARGE_FIVE_BRANCHED_CANDELABRUM_CANDLES && (otmp_round != null || layer_idx == (int)layer_types.LAYER_MISSILE))
                {
                    float y_start = scaled_y_padding;
                    float x_start = scaled_x_padding;
                    int item_width = 9;
                    int item_height = 31;
                    int src_unlit_x = 0;
                    int src_unlit_y = 0;
                    int src_lit_x = 9 * (1 + (int)GHApp._autodraws[autodraw].flags);
                    int src_lit_y = 0;
                    int cnt = 0;
                    short missile_special_quality = currentLayerInfo.missile_special_quality;
                    bool missile_lamplit = (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_LIT) != 0;

                    for (int cidx = 0; cidx < (otmp_round != null ? Math.Min((short)otmp_round.OtypData.special_quality, otmp_round.ObjData.special_quality) : missile_special_quality); cidx++)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (otmp_round != null ? otmp_round.LampLit : missile_lamplit)
                        {
                            src_x = src_lit_x;
                            src_y = src_lit_y;
                        }
                        else
                        {
                            src_x = src_unlit_x;
                            src_y = src_unlit_y;
                        }

                        switch (cidx)
                        {
                            case 0:
                                dest_x = x_start + ((float)(29) * scale * targetscale);
                                dest_y = y_start + ((float)(0) * scale * targetscale);
                                break;
                            case 1:
                                dest_x = x_start + ((float)(18) * scale * targetscale);
                                dest_y = y_start + ((float)(4) * scale * targetscale);
                                break;
                            case 2:
                                dest_x = x_start + ((float)(40) * scale * targetscale);
                                dest_y = y_start + ((float)(3) * scale * targetscale);
                                break;
                            case 3:
                                dest_x = x_start + ((float)(8) * scale * targetscale);
                                dest_y = y_start + ((float)(14) * scale * targetscale);
                                break;
                            case 4:
                                dest_x = x_start + ((float)(50) * scale * targetscale);
                                dest_y = y_start + ((float)(15) * scale * targetscale);
                                break;
                            default:
                                break;
                        }

                        int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + item_width;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + item_height;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * source_rt.Width;
                        float target_height = targetscale * scale * source_rt.Height;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                        cnt++;
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_JAR_CONTENTS && otmp_round != null)
                {
                    short max_charge = otmp_round.OtypData.max_charges;
                    double fill_percentage = (max_charge > 0 ? (double)otmp_round.ObjData.charges / (double)max_charge : 0.0);
                    if (fill_percentage >= 0.0)
                    {
                        bool cacheLockTaken = false;
                        SKBitmap ownScratch = null;
                        try
                        {
#if GNH_FORCE_AUTODRAW_FALLBACK
                            cacheLockTaken = false;
#else
                            Monitor.TryEnter(_saveAutoDrawLock, ref cacheLockTaken);
#endif
                            /* Without the lock, or after cleanup, this jar is drawn through its own bitmap and not cached */
                            bool useCache = cacheLockTaken && Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) == 0;
                            if (useCache && Interlocked.Exchange(ref _autoDrawClearRequested, 0) != 0)
                                ClearAutoDrawCache();
                            SKBitmap scratch = useCache ? _paintBitmap : (ownScratch = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight));

                            SKRect source_rt = new SKRect();
                            SKRect target_rt = new SKRect();
                            float jar_width = GHConstants.TileWidth;
                            float jar_height = GHConstants.TileHeight / 2;

                            float dest_x, dest_y;
                            dest_x = tx + scaled_x_padding;
                            dest_y = ty + scaled_y_padding + extra_y_padding;

                            /* First, background */
                            int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            int source_glyph2 = GHApp._autodraws[autodraw].source_glyph2;
                            int atile2 = GHApp.Glyph2Tile[source_glyph2];
                            int a2_sheet_idx = GHApp.TileSheetIdx(atile2);
                            //int a2t_x = GHApp.TileSheetX(atile2, a2_sheet_idx);
                            //int a2t_y = GHApp.TileSheetY(atile2, a2_sheet_idx);
                            int a2t_x, a2t_y;
                            GHApp.TileSheetXY(atile2, out a2t_x, out a2t_y);

                            source_rt.Left = at_x;
                            source_rt.Right = source_rt.Left + jar_width;
                            source_rt.Top = at_y;
                            source_rt.Bottom = source_rt.Top + jar_height;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height * scale * targetscale;

                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }

                            /* Color */
                            ulong draw_color = GHApp._autodraws[autodraw].parameter1;
                            byte blue = (byte)(draw_color & 0xFFUL);
                            byte green = (byte)((draw_color & 0xFF00UL) >> 8);
                            byte red = (byte)((draw_color & 0xFF0000UL) >> 16);
                            SKColor fillcolor = new SKColor(red, green, blue);

                            double semi_transparency;
                            SKBlendMode oldbm;
                            SKColorFilter oldcf;
                            if (fill_percentage > 0.0)
                            {
                                /* Second, contents */
                                source_rt.Left = at_x;
                                source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                                source_rt.Top = at_y + GHConstants.TileHeight / 2;
                                source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;
                                float source_width = source_rt.Right - source_rt.Left;
                                float source_height = source_rt.Bottom - source_rt.Top;

                                target_rt.Left = 0;
                                target_rt.Right = source_width;
                                target_rt.Top = 0;
                                target_rt.Bottom = source_height;

                                /* Draw to the scratch bitmap */
                                semi_transparency = 0.0;

                                int cachekey = ComputeAutodrawCacheKey(autodraw, fill_percentage, 0);
                                SKBitmap usedContentsBitmap = null;
                                SKBitmap cachedBitmap = null;
                                bool getsuccessful1;
                                getsuccessful1 = useCache && _savedAutoDrawBitmaps.TryGetValue(cachekey, out cachedBitmap);
                                if (getsuccessful1 && cachedBitmap != null)
                                {
                                    usedContentsBitmap = cachedBitmap;
                                }
                                else
                                {
                                    oldbm = paint.BlendMode;
                                    /* The intermediate is cached without darkening or highlighting; the cache key
                                       carries neither, and the filter is applied when it is drawn to the canvas. */
                                    oldcf = paint.ColorFilter;
                                    paint.ColorFilter = null;
                                    using (SKCanvas _paintCanvas = new SKCanvas(scratch))
                                    {
                                        _paintCanvas.Clear(SKColors.Transparent);
                                        paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                        _paintCanvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                            paint);
                                        if ((GHApp._autodraws[autodraw].parameter3 & 1) != 0)
                                        {
                                            paint.BlendMode = SKBlendMode.Modulate;
                                            paint.Color = fillcolor;
                                            _paintCanvas.DrawRect(target_rt, paint);
                                        }
                                    }
                                    paint.BlendMode = oldbm;
                                    paint.ColorFilter = oldcf;
                                    paint.Color = SKColors.Black;
                                    bool containskey1;
                                    containskey1 = !useCache || _savedAutoDrawBitmaps.ContainsKey(cachekey);
                                    if (!containskey1)
                                    {
                                        SKBitmap newbmp = null;
                                        try
                                        {
                                            newbmp = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);
                                            scratch.CopyTo(newbmp);
                                            newbmp.SetImmutable();
                                            usedContentsBitmap = newbmp;
                                            if (_savedAutoDrawBitmaps.Count >= GHConstants.MaxBitmapCacheSize)
                                            {
                                                ClearAutoDrawCache(); /* Clear the whole dictionary for the sake of ease; should almost never happen normally anyway */
                                            }
                                            _savedAutoDrawBitmaps.Add(cachekey, newbmp);
                                            newbmp = null; /* Ownership transferred to cache */
                                        }
                                        catch (Exception ex)
                                        {
                                            newbmp?.Dispose();
                                            Debug.WriteLine(ex.Message);
                                            usedContentsBitmap = scratch;
                                        }
                                    }
                                    else
                                        usedContentsBitmap = scratch;
                                }

                                /* Bottom contents */
                                int bottom_x = 20; // 21;
                                int bottom_y = 40; // 38;
                                int bottom_width = 23; // 21;
                                int bottom_height = 7; // 10;

                                int bottom_tx = 20; // 21;
                                int bottom_ty = 38; // 35;

                                source_rt.Left = bottom_x;
                                source_rt.Right = source_rt.Left + bottom_width;
                                source_rt.Top = bottom_y;
                                source_rt.Bottom = source_rt.Top + bottom_height;

                                target_rt.Left = bottom_tx * scale * targetscale;
                                target_rt.Right = (bottom_tx + bottom_width) * scale * targetscale;
                                target_rt.Top = bottom_ty * scale * targetscale;
                                target_rt.Bottom = (bottom_ty + bottom_height) * scale * targetscale;

                                semi_transparency = 0.0;
                                paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                canvas.Save();
                                try
                                {
                                    canvas.Translate(dest_x, dest_y);
                                    canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                        , SKSamplingOptions.Default
    #endif
                                        , paint);
                                }
                                finally
                                {
                                    canvas.Restore();
                                }

                                /* Middle contents */
                                int full_y = 17; // 11;
                                int empty_y = 38; // 35;
                                int fill_pixel_top = (int)((double)(empty_y - full_y) * (1.0 - fill_percentage)) + full_y;
                                int fill_pixels = empty_y - fill_pixel_top;
                                if (fill_pixels > 0)
                                {
                                    int middle_x = 18; // 21;
                                    int middle_y = 15; // 15;
                                    int middle_width = 27; //  21;
                                    int middle_height = 22; // 17;

                                    int middle_tx = 18; // 21;
                                    int middle_ty = fill_pixel_top + 4;
                                    int middle_twidth = middle_width;
                                    int middle_theight = fill_pixels + 1;

                                    source_rt.Left = middle_x;
                                    source_rt.Right = source_rt.Left + middle_width;
                                    source_rt.Top = middle_y;
                                    source_rt.Bottom = source_rt.Top + middle_height;

                                    target_rt.Left = middle_tx * scale * targetscale;
                                    target_rt.Right = (middle_tx + middle_twidth) * scale * targetscale;
                                    target_rt.Top = middle_ty * scale * targetscale;
                                    target_rt.Bottom = (middle_ty + middle_theight) * scale * targetscale;

                                    semi_transparency = 0.2;
                                    paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(dest_x, dest_y);
                                        canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                            , SKSamplingOptions.Default
    #endif
                                            , paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }

                                    /* Top contents */
                                    int top_x = 18; // 21;
                                    int top_y = 4; // 0;
                                    int top_width = 27; // 21;
                                    int top_height = 8; // 8;

                                    float top_tx_full = 17; // 21;
                                    float top_tx_empty = bottom_tx; // 21;
                                    float top_tx = top_tx_empty + (float)(top_tx_full - top_tx_empty) * (float)fill_percentage;

                                    float top_twidth_full = top_width;
                                    float top_twidth_empty = bottom_width; ;
                                    float top_twidth = top_twidth_empty + (float)(top_twidth_full - top_twidth_empty) * (float)fill_percentage;

                                    float top_ty = fill_pixel_top;
                                    float top_theight_full = top_height;
                                    float top_theight_empty = bottom_height;
                                    float top_theight = top_theight_empty + (float)(top_theight_full - top_theight_empty) * (float)fill_percentage;

                                    source_rt.Left = top_x;
                                    source_rt.Right = source_rt.Left + top_width;
                                    source_rt.Top = top_y;
                                    source_rt.Bottom = source_rt.Top + top_height;

                                    target_rt.Left = top_tx * scale * targetscale;
                                    target_rt.Right = (top_tx + top_twidth) * scale * targetscale;
                                    target_rt.Top = top_ty * scale * targetscale;
                                    target_rt.Bottom = (top_ty + top_theight) * scale * targetscale;

                                    semi_transparency = 0.0;
                                    paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(dest_x, dest_y);
                                        canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                            , SKSamplingOptions.Default
    #endif
                                            , paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }

                            /* Third, transparent foreground */
                            source_rt.Left = a2t_x;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = a2t_y;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = GHConstants.TileWidth * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = GHConstants.TileHeight / 2 * scale * targetscale;

                            /* Draw */
                            semi_transparency = 0.70;
                            paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a2_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }

                            /* Fourth, opaque foreground */
                            paint.Color = SKColors.Black;

                            source_rt.Left = a2t_x;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = a2t_y + GHConstants.TileHeight / 2;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height;

                            /* Draw to the scratch bitmap */
                            int cachekey2 = ComputeAutodrawCacheKey(autodraw, fill_percentage, 1);
                            SKBitmap usedForegroundBitmap;
                            SKBitmap cachedFGBitmap = null;
                            bool getsuccessful2;
                            getsuccessful2 = useCache && _savedAutoDrawBitmaps.TryGetValue(cachekey2, out cachedFGBitmap);
                            if (getsuccessful2 && cachedFGBitmap != null)
                            {
                                usedForegroundBitmap = cachedFGBitmap;
                            }
                            else
                            {
                                oldbm = paint.BlendMode;
                                /* The intermediate is cached without darkening or highlighting; the cache key
                                   carries neither, and the filter is applied when it is drawn to the canvas. */
                                oldcf = paint.ColorFilter;
                                paint.ColorFilter = null;
                                draw_color = GHApp._autodraws[autodraw].parameter2;
                                blue = (byte)(draw_color & 0xFFUL);
                                green = (byte)((draw_color & 0xFF00UL) >> 8);
                                red = (byte)((draw_color & 0xFF0000UL) >> 16);
                                SKColor capcolor = new SKColor(red, green, blue);
                                using (SKCanvas _paintCanvas = new SKCanvas(scratch))
                                {
                                    _paintCanvas.Clear(SKColors.Transparent);
                                    _paintCanvas.DrawImage(TileMap[a2_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                        new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                        paint);
                                    paint.Color = capcolor;
                                    paint.BlendMode = SKBlendMode.Modulate;
                                    _paintCanvas.DrawRect(target_rt, paint);
                                }
                                paint.BlendMode = oldbm;
                                paint.ColorFilter = oldcf;
                                paint.Color = SKColors.Black;
                                bool containskey2;
                                containskey2 = !useCache || _savedAutoDrawBitmaps.ContainsKey(cachekey2);
                                if (!containskey2)
                                {
                                    SKBitmap newbmp = null;
                                    try
                                    {
                                        newbmp = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);
                                        scratch.CopyTo(newbmp);
                                        newbmp.SetImmutable();
                                        usedForegroundBitmap = newbmp;
                                        if (_savedAutoDrawBitmaps.Count >= GHConstants.MaxBitmapCacheSize)
                                        {
                                            ClearAutoDrawCache(); /* Clear the whole dictionary for the sake of ease; should almost never happen normally anyway */
                                        }
                                        _savedAutoDrawBitmaps.Add(cachekey2, newbmp);
                                        newbmp = null; /* Ownership transferred to cache */
                                    }
                                    catch (Exception ex)
                                    {
                                        newbmp?.Dispose();
                                        Debug.WriteLine(ex.Message);
                                        usedForegroundBitmap = scratch;
                                    }
                                }
                                else
                                    usedForegroundBitmap = scratch;
                            }

                            source_rt.Left = 0;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = 0;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height * scale * targetscale;

                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                canvas.DrawBitmap(usedForegroundBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                    , SKSamplingOptions.Default
    #endif
                                    , paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                        }
                        finally
                        {
                            if (cacheLockTaken)
                                Monitor.Exit(_saveAutoDrawLock);
                            ownScratch?.Dispose();
                        }
                    }
                    paint.Color = SKColors.Black;
                }

                /*
                * AUTODRAW END
                */
            }

            /* Item property marks */
            if (((layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT) && otmp_round != null &&
            (otmp_round.Poisoned || otmp_round.ElementalEnchantment > 0 || otmp_round.MythicPrefix > 0 || otmp_round.MythicSuffix > 0 || otmp_round.Eroded != 0 || otmp_round.Eroded2 != 0 || otmp_round.Exceptionality > 0))
            ||
            ((layer_idx == (int)layer_types.LAYER_MISSILE) &&
                (currentLayerInfo.missile_poisoned != 0 || currentLayerInfo.missile_elemental_enchantment > 0
                    || currentLayerInfo.missile_eroded != 0 || currentLayerInfo.missile_eroded2 != 0 ||
                    currentLayerInfo.missile_exceptionality > 0 || currentLayerInfo.missile_mythic_prefix > 0 || currentLayerInfo.missile_mythic_suffix > 0))
            )
            {
                float y_start = scaled_y_padding;
                if (!is_inventory)
                {
                    if (tileflag_halfsize)
                    {
                        y_start += height / 2;
                    }
                    else
                    {
                        if (tileflag_normalobjmissile && !tileflag_fullsizeditem)
                            y_start += height / 4;
                        else
                            y_start += 0;
                    }
                }
                float x_start = scaled_x_padding;
                int mark_width = 8;
                int marks_per_row = GHConstants.TileWidth / mark_width;
                int mark_height = 24;
                int src_x = 0;
                int src_y = 0;
                int cnt = 0;
                bool poisoned = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_poisoned != 0 : otmp_round.Poisoned);
                byte elemental_enchantment = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_elemental_enchantment : otmp_round.ElementalEnchantment);
                byte exceptionality = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_exceptionality : otmp_round.Exceptionality);
                byte mythic_prefix = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_mythic_prefix : otmp_round.MythicPrefix);
                byte mythic_suffix = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_mythic_suffix : otmp_round.MythicSuffix);
                byte eroded = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_eroded : otmp_round.Eroded);
                byte eroded2 = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_eroded2 : otmp_round.Eroded2);
                bool corrodeable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_CORRODEABLE) != 0 : otmp_round.OtypData.corrodeable != 0);
                bool rottable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_ROTTABLE) != 0 : otmp_round.OtypData.rottable != 0);
                bool flammable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_FLAMMABLE) != 0 : otmp_round.OtypData.flammable != 0);
                bool rustprone = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_RUSTPRONE) != 0 : otmp_round.OtypData.rustprone != 0);
                bool poisonable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_POISONABLE) != 0 : otmp_round.OtypData.poisonable != 0);
                float dest_x = 0, dest_y = 0;

                for (item_property_mark_types ipm_idx = 0; ipm_idx < item_property_mark_types.MAX_ITEM_PROPERTY_MARKS; ipm_idx++)
                {
                    if (cnt >= 8)
                        break;

                    switch (ipm_idx)
                    {
                        case item_property_mark_types.ITEM_PROPERTY_MARK_POISONED:
                            if (!(poisoned && poisonable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_DEATH_MAGICAL:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.DEATH_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_FLAMING:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.FIRE_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_FREEZING:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.COLD_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ELECTRIFIED:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.LIGHTNING_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_EXCEPTIONAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_EXCEPTIONAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ELITE:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_ELITE)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_CELESTIAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_CELESTIAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_PRIMORDIAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_PRIMORDIAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_INFERNAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_INFERNAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_MYTHIC:
                            if ((mythic_prefix == 0 && mythic_suffix == 0) || (mythic_prefix > 0 && mythic_suffix > 0))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_LEGENDARY:
                            if (mythic_prefix == 0 || mythic_suffix == 0)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_CORRODED:
                            if (!(eroded2 == 1 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ROTTED:
                            if (!(eroded2 == 1 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_BURNT:
                            if (!(eroded == 1 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_RUSTY:
                            if (!(eroded == 1 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_CORRODED:
                            if (!(eroded2 == 2 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_ROTTED:
                            if (!(eroded2 == 2 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_BURNT:
                            if (!(eroded == 2 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_RUSTY:
                            if (!(eroded == 2 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_CORRODED:
                            if (!(eroded2 == 3 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_ROTTED:
                            if (!(eroded2 == 3 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_BURNT:
                            if (!(eroded == 3 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_RUSTY:
                            if (!(eroded == 3 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.MAX_ITEM_PROPERTY_MARKS:
                        default:
                            continue;
                    }

                    int src_tile = (int)game_ui_tile_types.ITEM_PROPERTY_MARKS + (int)ipm_idx / GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS;
                    src_x = (((int)ipm_idx % GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS) % marks_per_row) * mark_width;
                    src_y = (((int)ipm_idx % GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS) / marks_per_row) * mark_height;
                    dest_x = 0;
                    dest_y = 0;

                    int item_xpos = ((int)GHConstants.TileWidth) / 2 - mark_width + (cnt % 2 != 0 ? 1 : -1) * ((cnt + 1) / 2) * mark_width;

                    dest_y = y_start + scaled_tile_height / 2 - (targetscale * scale * (float)(mark_height / 2));
                    dest_x = x_start + (targetscale * scale * (float)item_xpos);

                    int source_glyph = src_tile + GHApp.UITileOff;
                    int atile = GHApp.Glyph2Tile[source_glyph];
                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                    int at_x, at_y;
                    GHApp.TileSheetXY(atile, out at_x, out at_y);

                    SKRect source_rt = new SKRect();
                    source_rt.Left = at_x + src_x;
                    source_rt.Right = source_rt.Left + mark_width;
                    source_rt.Top = at_y + src_y;
                    source_rt.Bottom = source_rt.Top + mark_height;

                    SKRect target_rt = new SKRect();

                    target_rt.Left = tx + dest_x;
                    target_rt.Right = target_rt.Left + targetscale * scale * source_rt.Width;
                    target_rt.Top = ty + dest_y;
                    target_rt.Bottom = target_rt.Top + targetscale * scale * source_rt.Height;

                    StartProfiling(GHProfilingStyle.Bitmap);
                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                    canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt
#if GNH_MAUI
                        , new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest)
#endif
                    );
                    StopProfiling(GHProfilingStyle.Bitmap);

                    cnt++;
                }
            }
        }

        private void DrawChain(SKCanvas canvas, SKPaint paint, ref LayerInfo currentLayerInfo, int autodraw, bool autodraw_u_punished, float width, float height, float ty, float tx, float scale, float targetscale, bool usingGL, bool highFilterQuality, bool fixRects, bool fixFiltering)
        {
            int u_x = _local_ux;
            int u_y = _local_uy;
            if (_uChain != null && _uBall != null && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
            {
                int chain_x = _uChain.OtypData.obj_loc_x;
                int chain_y = _uChain.OtypData.obj_loc_y;
                int ball_x = _uBall.OtypData.obj_loc_x;
                int ball_y = _uBall.OtypData.obj_loc_y;
                if (GHUtils.isok(u_x, u_y) && GHUtils.isok(chain_x, chain_y) && GHUtils.isok(ball_x, ball_y))
                {
                    bool is_chain = (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CHAIN);
                    int chain_u_dx = (int)(u_x - chain_x);
                    int chain_u_dy = (int)(u_y - chain_y);
                    int chain_ball_dx = (int)(ball_x - chain_x);
                    int chain_ball_dy = (int)(ball_y - chain_y);
                    int u_ball_dx = (int)(u_x - chain_x);
                    int u_ball_dy = (int)(u_y - chain_y);

                    int source_glyph = autodraw_u_punished || autodraw == 0 ? (int)game_ui_tile_types.ITEM_AUTODRAW_GRAPHICS + GHApp.UITileOff : GHApp._autodraws[autodraw].source_glyph;
                    int dir_idx = GHApp._autodraws[autodraw].flags;
                    int atile = GHApp.Glyph2Tile[source_glyph];
                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                    int at_x, at_y;
                    GHApp.TileSheetXY(atile, out at_x, out at_y);
                    float adscale = scale * targetscale;
                    if (adscale == 0f)
                        adscale = 1f;

                    for (int n = 0; n < 2; n++)
                    {
                        int relevant_dx = autodraw_u_punished ? Math.Sign(n == 0 ? -chain_u_dx : 0) : is_chain ? Math.Sign(n == 0 ? chain_u_dx : chain_ball_dx) : Math.Sign(n == 0 ? 0 : -chain_ball_dx);
                        int relevant_dy = autodraw_u_punished ? Math.Sign(n == 0 ? -chain_u_dy : 0) : is_chain ? Math.Sign(n == 0 ? chain_u_dy : chain_ball_dy) : Math.Sign(n == 0 ? 1 : -chain_ball_dy);
                        bool hflip_link = !((relevant_dx > 0) != (relevant_dy > 0));
                        bool vflip_link = false;
                        int link_source_width = 16;
                        int link_source_height = 16;
                        float link_diff_x = relevant_dx != 0 && relevant_dy != 0 ? 5.35f : 10.0f;
                        float link_diff_y = relevant_dx != 0 && relevant_dy != 0 ? link_diff_x * 1.5f : 10.0f;
                        int mid_x = GHConstants.TileWidth / 2;
                        int mid_y = GHConstants.TileHeight / 2;
                        int dist_x = relevant_dx > 0 ? GHConstants.TileWidth - mid_x : mid_x;
                        int dist_y = relevant_dy > 0 ? GHConstants.TileHeight - mid_y : mid_y;
                        int ball_scale_additional_dist_y = (int)((float)(GHConstants.TileHeight / 2) * (1.0f - scale));
                        int ball_additional_scale_links = (int)Math.Ceiling((float)ball_scale_additional_dist_y / (float)(link_source_height / 2));
                        int links = 2 + 1 + ball_additional_scale_links + (int)Math.Min((float)(dist_y - link_source_height / 2) / link_diff_y, (float)(dist_x - link_source_width / 2) / link_diff_x);

                        if (!is_chain && !autodraw_u_punished && n == 0 && links > 1)
                            links = 1 + ball_additional_scale_links;
                        else if (autodraw_u_punished && n == 1 && links > 1)
                            links = 1;

                        if (dir_idx == 0)
                        {
                            if (relevant_dx != 0 || relevant_dy != 0)
                            {
                                for (int m = 0; m < links; m++)
                                {
                                    bool used_hflip_link = hflip_link;
                                    if (m >= links && (relevant_dx < 0 || relevant_dy < 0))
                                        used_hflip_link = !((-relevant_dx > 0) != (-relevant_dy > 0));

                                    int source_width = link_source_width;
                                    int source_height = link_source_height;
                                    int within_tile_source_x = relevant_dx != 0 && relevant_dy != 0 ? 32 : relevant_dy != 0 ? 16 : 0;
                                    int within_tile_source_y = 23 + ((m % 2) == 1 ? link_source_height : 0);
                                    float target_left_added = width / 2 - ((float)source_width * adscale / 2.0f) + (((float)relevant_dx * link_diff_x * (float)m) * adscale);
                                    float target_top_added = height / 2 - ((float)source_height * adscale / 2.0f) + (((float)relevant_dy * link_diff_y * (float)m) * adscale);
                                    if (target_left_added < 0)
                                    {
                                        /* Cut off from left ==> Move source x right and reduce width to fix, flipped: just reduce width */
                                        if (!used_hflip_link)
                                            within_tile_source_x += (int)((float)-target_left_added / adscale);

                                        source_width -= (int)(-target_left_added / adscale);
                                        if (source_width <= 0)
                                            continue;
                                        target_left_added = 0;
                                    }
                                    if (target_top_added < 0)
                                    {
                                        within_tile_source_y += (int)((float)-target_top_added / adscale);
                                        source_height -= (int)((float)-target_top_added / adscale);
                                        if (source_height <= 0)
                                            continue;
                                        target_top_added = 0;
                                    }
                                    float target_x = tx + target_left_added;
                                    float target_y = ty + target_top_added;
                                    float target_width = ((float)source_width * adscale);
                                    float target_height = ((float)source_height * adscale);
                                    if (target_x + target_width > tx + width)
                                    {
                                        /* Cut off from right ==>Just reduce width to fix, flipped: Move source x right and reduce width to fix */
                                        int source_diff = (int)((target_x + target_width - (tx + width)) / adscale);
                                        if (used_hflip_link)
                                            within_tile_source_x += source_diff;

                                        source_width -= source_diff;
                                        if (source_width <= 0)
                                            continue;
                                        target_width -= (target_x + target_width - (tx + width));
                                    }
                                    if (target_y + target_height > (ty + height))
                                    {
                                        int source_diff = (int)((target_y + target_height - (ty + height)) / adscale);
                                        source_height -= source_diff;
                                        if (source_height <= 0)
                                            continue;
                                        target_height -= (target_y + target_height - (ty + height));
                                    }

                                    int source_x = at_x + within_tile_source_x;
                                    int source_y = at_y + within_tile_source_y;
                                    SKRect sourcerect = new SKRect(source_x, source_y, source_x + source_width, source_y + source_height);
                                    SKRect targetrect = new SKRect(0, 0, target_width, target_height);
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(target_x + (hflip_link ? target_width : 0), target_y + (vflip_link ? target_height : 0));
                                        canvas.Scale(hflip_link ? -1 : 1, vflip_link ? -1 : 1, 0, 0);
                                        UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                        canvas.DrawImage(TileMap[a_sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                            paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }
                        }
                        else if (dir_idx > 0)
                        {
                            if (relevant_dx != 0 && relevant_dy != 0)
                            {
                                int added_source_x = 0, added_source_y = 0;
                                float added_target_x = 0, added_target_y = 0;
                                bool draw_link = false;

                                if (relevant_dx < 0 && relevant_dy < 0)
                                {
                                    if (dir_idx == 2)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 3)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = 0;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx > 0 && relevant_dy < 0)
                                {
                                    if (dir_idx == 4)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = 0;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 3)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx < 0 && relevant_dy > 0)
                                {
                                    if (dir_idx == 2)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 1)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = 0;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx > 0 && relevant_dy > 0)
                                {
                                    if (dir_idx == 4)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = 0;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 1)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                }
                                if (draw_link)
                                {
                                    int source_width = 8;
                                    int source_height = 8;
                                    int within_tile_source_x = 32 + added_source_x;
                                    int within_tile_source_y = 23 + ((links + 1 % 2) == 1 ? link_source_height : 0) + added_source_y;
                                    float target_x = tx + ((float)(added_target_x) * adscale);
                                    float target_y = ty + ((float)(added_target_y) * adscale);
                                    float target_width = ((float)source_width * adscale);
                                    float target_height = ((float)source_height * adscale);
                                    int source_x = at_x + within_tile_source_x;
                                    int source_y = at_y + within_tile_source_y;

                                    SKRect sourcerect = new SKRect(source_x, source_y, source_x + source_width, source_y + source_height);
                                    SKRect targetrect = new SKRect(0, 0, target_width, target_height);
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(target_x + (hflip_link ? target_width : 0), target_y + (vflip_link ? target_height : 0));
                                        canvas.Scale(hflip_link ? -1 : 1, vflip_link ? -1 : 1, 0, 0);
                                        UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                        canvas.DrawImage(TileMap[a_sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                            paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
