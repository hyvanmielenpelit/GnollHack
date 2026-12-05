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
    /* Item twinkles: choosing which items on the map twinkle, keeping their state between frames, and drawing
       the twinkles. */
    public partial class GamePage
    {
        /* Item twinkles; everything below is used on the map's paint thread only */
        private struct ItemTwinkleState { public long Cycle; public byte Count; public bool Drawing; }
        private struct ItemSpriteRecord { public ObjectDataItem Item; public bool HFlip, VFlip; public int Sheet; public SKRect Source; public SKRect Dest; }
        private struct ItemTwinkleCandidate { public uint Key; public int MapX, MapY; public SKRect Opaque; public long Cycle; public int Phase; public bool IsNew; public byte Count; }

        private readonly Dictionary<uint, ItemTwinkleState> _itemTwinkleStates = new Dictionary<uint, ItemTwinkleState>(1024);
        private readonly Dictionary<long, TileOpacity> _itemTileOpacity = new Dictionary<long, TileOpacity>(512);
        private readonly ItemTwinkleCandidate[] _itemTwinkleCandidates = new ItemTwinkleCandidate[128];
        private readonly List<uint> _itemTwinkleEvictKeys = new List<uint>(256);
        private readonly SKImage[] _itemPixmapSources = new SKImage[GHConstants.MaxTileSheets];
        private readonly SKPixmap[] _itemPixmaps = new SKPixmap[GHConstants.MaxTileSheets];
        private readonly bool[] _itemPixmapUsable = new bool[GHConstants.MaxTileSheets];
        private SKPaint _itemTwinklePaint = null;
        private int _itemTwinkleCandidateCount = 0;
        private GHGame _itemTwinkleGame = null;
        private long _itemTwinkleLastMainCounter = -1;
        private double _itemTwinkleClock = 0;
        private long _lastItemTwinkleStartTick = long.MinValue / 2;
        private int _itemAckX = -1, _itemAckY = -1, _itemAckCount = -1;
        private ObjectDataItem _itemAckTop = null;

        private const int ItemTwinkleStateLimit = 8192;

        private void ResetItemTwinkleGameState(GHGame curGame)
        {
            _itemTwinkleStates.Clear();
            _itemTwinkleGame = curGame;
            _itemTwinkleLastMainCounter = -1;
            _itemTwinkleClock = 0;
            _lastItemTwinkleStartTick = long.MinValue / 2;
            _itemAckX = -1;
            _itemAckY = -1;
            _itemAckCount = -1;
            _itemAckTop = null;
        }

        private void TrimItemTwinkleStates()
        {
            if (_itemTwinkleStates.Count <= ItemTwinkleStateLimit)
                return;

            /* Acknowledged and spent items stay; the rest restart their budgets */
            _itemTwinkleEvictKeys.Clear();
            foreach (KeyValuePair<uint, ItemTwinkleState> kvp in _itemTwinkleStates)
            {
                if (kvp.Value.Count < GHItemTwinkle.MaxTwinklesPerItem)
                    _itemTwinkleEvictKeys.Add(kvp.Key);
            }
            for (int i = 0; i < _itemTwinkleEvictKeys.Count; i++)
                _itemTwinkleStates.Remove(_itemTwinkleEvictKeys[i]);
            _itemTwinkleEvictKeys.Clear();
            if (_itemTwinkleStates.Count > ItemTwinkleStateLimit)
                _itemTwinkleStates.Clear();
        }

        /* A missing entry is a fresh item, never cycle 0 */
        private void GetItemTwinkleState(uint key, out ItemTwinkleState st)
        {
            if (!_itemTwinkleStates.TryGetValue(key, out st))
            {
                st.Cycle = -1;
                st.Count = 0;
                st.Drawing = false;
            }
        }

        /* False when the sheet's pixels cannot be read; otherwise the cached or new measurement */
        private bool GetTileOpacity(int sheet, SKRect source, out TileOpacity result)
        {
            result = default(TileOpacity);
            if (sheet < 0 || sheet >= GHConstants.MaxTileSheets)
                return false;

            SKImage img = TileMap[sheet];
            if (!ReferenceEquals(img, _itemPixmapSources[sheet]))
            {
                if (_itemPixmaps[sheet] != null)
                    _itemPixmaps[sheet].Dispose();
                SKPixmap pixmap = img?.PeekPixels();
                _itemPixmaps[sheet] = pixmap;
                _itemPixmapSources[sheet] = img;
                _itemPixmapUsable[sheet] = pixmap != null
                    && (pixmap.ColorType == SKColorType.Rgba8888 || pixmap.ColorType == SKColorType.Bgra8888);
                _itemTileOpacity.Clear();
            }
            if (!_itemPixmapUsable[sheet])
                return false;

            int left = (int)source.Left, top = (int)source.Top, srcWidth = (int)source.Width, srcHeight = (int)source.Height;
            long key = ((long)sheet << 48) | ((long)left << 28) | ((long)top << 8) | (long)(srcHeight & 0xFF);
            if (_itemTileOpacity.TryGetValue(key, out result))
                return true;

            SKPixmap pm = _itemPixmaps[sheet];
            if (left < 0 || top < 0 || srcWidth <= 0 || srcHeight <= 0 || left + srcWidth > pm.Width || top + srcHeight > pm.Height)
            {
                result = default(TileOpacity);
            }
            else
            {
                unsafe
                {
                    result = GHItemTwinkle.MeasureOpaque((byte*)pm.GetPixels(), pm.RowBytes, left, top, srcWidth, srcHeight);
                }
            }
            _itemTileOpacity[key] = result;
            return true;
        }

        private void CollectItemTwinkleCandidate(int mapx, int mapy, ref LayerInfo currentLayerInfo, ObjectData currentObjCell, ref ItemSpriteRecord spriteRecord,
            bool itemTwinkles, bool zoomMiniMode, long twinkleTick, float width)
        {
            ulong layerFlags = currentLayerInfo.layer_flags;
            if ((layerFlags & (ulong)LayerFlags.LFLAGS_CAN_SEE) == 0
                || (layerFlags & (ulong)(LayerFlags.LFLAGS_SHOWING_MEMORY | LayerFlags.LFLAGS_SHOWING_DETECTION)) != 0)
                return;

            List<ObjectDataItem> list = currentObjCell == null ? null : currentObjCell.FloorObjectList;
            if (list == null || list.Count == 0)
                return;

            ObjectDataItem top = list[0];
            if ((layerFlags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
            {
                /* A resent square has new items, so an unchanged top item means an unchanged pile */
                if (mapx == _itemAckX && mapy == _itemAckY && list.Count == _itemAckCount && ReferenceEquals(top, _itemAckTop))
                    return;

                ItemTwinkleState ack = new ItemTwinkleState { Cycle = -1, Count = GHItemTwinkle.MaxTwinklesPerItem, Drawing = false };
                for (int i = 0, cnt = list.Count; i < cnt; i++)
                {
                    ObjectDataItem item = list[i];
                    if (item != null && item.TwinkleEligible)
                        _itemTwinkleStates[GHItemTwinkle.GetKey(item.ObjData.o_id, mapx, mapy)] = ack;
                }
                _itemAckX = mapx;
                _itemAckY = mapy;
                _itemAckCount = list.Count;
                _itemAckTop = top;
                return;
            }

            if (!itemTwinkles || zoomMiniMode)
                return;

            unsafe
            {
                if (currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_MONSTER] != GHApp.NoGlyph)
                    return;
            }

            if (top == null || !top.TwinkleEligible || !ReferenceEquals(spriteRecord.Item, top))
                return;

            uint key = GHItemTwinkle.GetKey(top.ObjData.o_id, mapx, mapy);
            bool always = top.TwinkleAlways;
            long cycle;
            int phase;
            ItemTwinkleState st;
            bool continuing;
            if (always && top.TwinkleKnown)
            {
                /* Known always-twinkle items stay on the slow rhythm */
                if (!GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
                    return;
                GetItemTwinkleState(key, out st);
                continuing = st.Drawing && st.Cycle == cycle;
            }
            else if (GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, false, out cycle, out phase))
            {
                GetItemTwinkleState(key, out st);
                continuing = st.Drawing && st.Cycle == cycle;
                if (st.Count >= GHItemTwinkle.MaxTwinklesPerItem && !continuing)
                {
                    /* Spent or stood on: an always-twinkle item continues slowly, others stop */
                    if (!always || !GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
                        return;
                    continuing = st.Drawing && st.Cycle == cycle;
                }
            }
            else if (always && GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
            {
                GetItemTwinkleState(key, out st);
                if (st.Count < GHItemTwinkle.MaxTwinklesPerItem)
                    return;
                continuing = st.Drawing && st.Cycle == cycle;
            }
            else
            {
                return;
            }
            if (st.Cycle == cycle && !st.Drawing)
                return;

            if (_itemTwinkleCandidateCount >= _itemTwinkleCandidates.Length)
                return;

            SKRect dest = spriteRecord.Dest;
            SKRect source = spriteRecord.Source;
            if (dest.Width <= 0 || dest.Height <= 0 || source.Width <= 0 || source.Height <= 0 || width <= 0)
                return;

            bool small;
            SKRect opaque;
            TileOpacity opacity;
            if (!GetTileOpacity(spriteRecord.Sheet, source, out opacity))
            {
                small = always || GHItemTwinkle.IsFallbackSmall(top.ObjData.oclass);
                opaque = dest;
            }
            else if (!opacity.Valid)
            {
                if (!always)
                    return;
                small = true;
                opaque = dest;
            }
            else
            {
                float s = dest.Width * GHItemTwinkle.NativeTileWidth / (width * source.Width);
                int opaqueW = opacity.MaxX - opacity.MinX + 1;
                int opaqueH = opacity.MaxY - opacity.MinY + 1;
                /* Always-twinkle items skip the size rule */
                small = always || GHItemTwinkle.IsSmallSize(opacity.Area * s * s, Math.Max(opaqueW, opaqueH) * s);
                float kx = dest.Width / source.Width;
                float ky = dest.Height / source.Height;
                float oLeft = spriteRecord.HFlip ? dest.Right - (opacity.MaxX + 1) * kx : dest.Left + opacity.MinX * kx;
                float oTop = spriteRecord.VFlip ? dest.Bottom - (opacity.MaxY + 1) * ky : dest.Top + opacity.MinY * ky;
                opaque = new SKRect(oLeft, oTop, oLeft + opaqueW * kx, oTop + opaqueH * ky);
            }

            if (!small)
                return;

            ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[_itemTwinkleCandidateCount++];
            c.Key = key;
            c.MapX = mapx;
            c.MapY = mapy;
            c.Opaque = opaque;
            c.Cycle = cycle;
            c.Phase = phase;
            c.IsNew = !continuing;
            c.Count = st.Count;
        }

        private void DrawItemTwinkles(SKCanvas canvas, long twinkleTick, float width, double ticksPerFrame)
        {
            int cnt = _itemTwinkleCandidateCount;
            if (cnt == 0)
                return;

            int active = 0;
            int nearest = -1;
            int nearestDistance = int.MaxValue;
            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (!c.IsNew)
                {
                    active++;
                }
                else if (GHItemTwinkle.IsAdmissionPhase(c.Phase, ticksPerFrame))
                {
                    int d = Math.Max(Math.Abs(c.MapX - _local_ux), Math.Abs(c.MapY - _local_uy));
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = i;
                    }
                }
            }

            int admitted = -1;
            if (nearest >= 0 && active < GHItemTwinkle.MaxActiveTwinkles
                && twinkleTick - _lastItemTwinkleStartTick >= GHItemTwinkle.MinStartSpacingTicks)
            {
                admitted = nearest;
                _lastItemTwinkleStartTick = twinkleTick;
            }

            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (!c.IsNew)
                    continue;
                /* A new candidate that is not admitted waits for its next slot */
                bool isAdmitted = i == admitted;
                _itemTwinkleStates[c.Key] = new ItemTwinkleState
                {
                    Cycle = c.Cycle,
                    Drawing = isAdmitted,
                    Count = isAdmitted ? GHItemTwinkle.IncrementCount(c.Count) : c.Count,
                };
                if (isAdmitted)
                    c.IsNew = false;
            }

            if (_itemTwinklePaint == null)
            {
                _itemTwinklePaint = new SKPaint();
                _itemTwinklePaint.Color = SKColors.White;
                _itemTwinklePaint.Style = SKPaintStyle.Fill;
                _itemTwinklePaint.BlendMode = SKBlendMode.SrcOver;
                _itemTwinklePaint.IsAntialias = true;
            }

            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (c.IsNew)
                    continue;
                float fx, fy;
                GHItemTwinkle.GetAnchor(c.Key, c.Cycle, out fx, out fy);
                SKRect r = c.Opaque;
                UIUtils.DrawItemTwinkle(canvas, _itemTwinklePaint, r.Left + fx * r.Width, r.Top + fy * r.Height,
                    GHItemTwinkle.GetPeakRadius(r.Width, width), GHItemTwinkle.GetEnvelope(c.Phase),
                    GHItemTwinkle.GetRotationDegrees(c.Phase));
            }
        }
    }
}
