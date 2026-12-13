using SkiaSharp;
using System;
using System.Collections.Generic;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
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
        private struct ItemTwinkleCandidate { public uint Key; public int MapX, MapY; public SKRect Opaque; public long Cycle; public int Phase; public bool IsNew; public byte Count; public bool InCoinBudget; }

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
        private long _lastCoinTwinkleStartTick = long.MinValue / 2;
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
            _lastCoinTwinkleStartTick = long.MinValue / 2;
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

            if (_itemTwinkleCandidateCount >= _itemTwinkleCandidates.Length)
                return;

            SKRect dest = spriteRecord.Dest;
            SKRect source = spriteRecord.Source;
            if (dest.Width <= 0 || dest.Height <= 0 || source.Width <= 0 || source.Height <= 0 || width <= 0)
                return;

            uint key = GHItemTwinkle.GetKey(top.ObjData.o_id, mapx, mapy);
            bool always = top.TwinkleAlways;
            bool coin = top.ObjData.oclass == (sbyte)obj_class_types.COIN_CLASS;
            /* For art that cannot be measured: coins by quantity, other items by class */
            bool fallbackSmall = coin
                ? GHItemTwinkle.IsCoinQuantitySmall(top.ObjData.quan)
                : GHItemTwinkle.IsFallbackSmall(top.ObjData.oclass);
            bool small;
            SKRect opaque;
            TileOpacity opacity;
            if (!GetTileOpacity(spriteRecord.Sheet, source, out opacity))
            {
                small = fallbackSmall;
                opaque = dest;
            }
            else if (!opacity.Valid)
            {
                if (!always)
                    return;
                small = fallbackSmall;
                opaque = dest;
            }
            else
            {
                float s = dest.Width * GHItemTwinkle.NativeTileWidth / (width * source.Width);
                int opaqueW = opacity.MaxX - opacity.MinX + 1;
                int opaqueH = opacity.MaxY - opacity.MinY + 1;
                small = GHItemTwinkle.IsSmallSize(opacity.Area * s * s, Math.Max(opaqueW, opaqueH) * s);
                float kx = dest.Width / source.Width;
                float ky = dest.Height / source.Height;
                float oLeft = spriteRecord.HFlip ? dest.Right - (opacity.MaxX + 1) * kx : dest.Left + opacity.MinX * kx;
                float oTop = spriteRecord.VFlip ? dest.Bottom - (opacity.MaxY + 1) * ky : dest.Top + opacity.MinY * ky;
                opaque = new SKRect(oLeft, oTop, oLeft + opaqueW * kx, oTop + opaqueH * ky);
            }

            ItemTwinkleState st;
            GetItemTwinkleState(key, out st);
            long cycle = 0;
            int phase = 0;
            /* A twinkle being drawn finishes on the rhythm it started on */
            bool continuing = st.Drawing
                && GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, GHItemTwinkle.GetCycleRhythm(st.Cycle), out cycle, out phase)
                && cycle == st.Cycle;
            if (!continuing)
            {
                bool noticed = top.TwinkleKnown || st.Count >= GHItemTwinkle.GetUnnoticedTwinkleLimit(coin);
                int rhythm = GHItemTwinkle.GetRhythm(always, top.TwinkleOrdinary, coin, small, noticed);
                if (rhythm == GHItemTwinkle.RhythmNone
                    || !GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, rhythm, out cycle, out phase))
                    return;
                /* Shown or turned away in this cycle already */
                if (st.Cycle == cycle)
                    return;
            }

            ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[_itemTwinkleCandidateCount++];
            c.Key = key;
            c.MapX = mapx;
            c.MapY = mapy;
            c.Opaque = opaque;
            c.Cycle = cycle;
            c.Phase = phase;
            c.IsNew = !continuing;
            c.Count = st.Count;
            c.InCoinBudget = GHItemTwinkle.IsInCoinBudget(coin, GHItemTwinkle.GetCycleRhythm(cycle));
        }

        private void DrawItemTwinkles(SKCanvas canvas, long twinkleTick, float width, double ticksPerFrame)
        {
            int cnt = _itemTwinkleCandidateCount;
            if (cnt == 0)
                return;

            int active = 0;
            int nearest = -1;
            int nearestDistance = int.MaxValue;
            int nearestCoin = -1;
            int nearestCoinDistance = int.MaxValue;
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
                    if (c.InCoinBudget)
                    {
                        if (d < nearestCoinDistance)
                        {
                            nearestCoinDistance = d;
                            nearestCoin = i;
                        }
                    }
                    else if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = i;
                    }
                }
            }

            /* A very slow coin twinkle starts only when no other item is due, and within the coin budget */
            bool coinStart = false;
            if (nearest < 0 && nearestCoin >= 0
                && twinkleTick - _lastCoinTwinkleStartTick >= GHItemTwinkle.CoinStartSpacingTicks)
            {
                nearest = nearestCoin;
                coinStart = true;
            }

            int admitted = -1;
            if (nearest >= 0 && active < GHItemTwinkle.MaxActiveTwinkles
                && twinkleTick - _lastItemTwinkleStartTick >= GHItemTwinkle.MinStartSpacingTicks)
            {
                admitted = nearest;
                _lastItemTwinkleStartTick = twinkleTick;
                if (coinStart)
                    _lastCoinTwinkleStartTick = twinkleTick;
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
