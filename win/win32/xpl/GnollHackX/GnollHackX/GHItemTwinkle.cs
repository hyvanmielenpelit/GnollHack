using System;

#if GNH_MAUI
namespace GnollHackM
#else
namespace GnollHackX
#endif
{
    public struct TileOpacity
    {
        public bool Valid;
        public int Area;                          /* opaque pixels in the measured source rectangle */
        public short MinX, MinY, MaxX, MaxY;      /* opaque bounds, relative to that rectangle */
    }

    /* Item twinkle policy: which floor items twinkle, whether their drawn art is small enough,
       and the per-item schedule and envelope. Free of UI types, so that the unit tests compile it. */
    public static class GHItemTwinkle
    {
        public const int SlotTicks = 360;            /* the fast rhythm: 6 s slots of 60 Hz GUI ticks, gaps 3-9 s */
        public const int SlowSlotTicks = 720;        /* 12 s, gaps 6-18 s */
        public const int VerySlowSlotTicks = 1440;   /* 24 s, gaps 12-36 s */
        public const int RhythmNone = -1, RhythmFast = 0, RhythmSlow = 1, RhythmVerySlow = 2;
        public const int RhythmCount = 3;
        public const int CycleRhythmShift = 56;      /* a cycle carries its rhythm from this bit up */
        public const int DurationTicks = 24;         /* 0.4 s */
        public const float PeakFraction = 0.3f;
        public const int MaxTwinklesPerItem = 4;
        public const int CoinUnnoticedTwinkles = 2;  /* coins count as noticed after this many twinkles */
        public const int MaxActiveTwinkles = 4;      /* backstop; the spacing below already keeps it to one */
        public const int MinStartSpacingTicks = 30;  /* at most two new twinkles a second on screen */
        public const int CoinStartSpacingTicks = 120; /* at most one new very slow coin twinkle every 2 s on screen */
        public const long SmallCoinMaxQuantity = 2;  /* small coin art, when the tile cannot be measured */
        public const int NativeTileWidth = 64;
        public const int SmallMaxArea = 260, SmallMaxLength = 40;    /* native tile pixels */
        public const byte OpaqueAlpha = 64;

        /* True for the classes the engine creates with dknown 0: dknowns[] in src/mkobj.c, and coins,
           which are mergeable and so start at 0 too */
        public static bool DknownIsMeaningful(sbyte oclass)
        {
            switch ((obj_class_types)oclass)
            {
                case obj_class_types.COIN_CLASS:
                case obj_class_types.WAND_CLASS:
                case obj_class_types.RING_CLASS:
                case obj_class_types.POTION_CLASS:
                case obj_class_types.ARMOR_CLASS:
                case obj_class_types.MISCELLANEOUS_CLASS:
                case obj_class_types.REAGENT_CLASS:
                case obj_class_types.SCROLL_CLASS:
                case obj_class_types.GEM_CLASS:
                case obj_class_types.SPBOOK_CLASS:
                case obj_class_types.WEAPON_CLASS:
                case obj_class_types.TOOL_CLASS:
                case obj_class_types.FOOD_CLASS:
                    return true;
                default:
                    return false;
            }
        }

        /* Gemstone, glass, crystal or hard crystal; gray stones, rocks and pebbles are mineral and ores
           are metal */
        private static bool IsGemLikeMaterial(byte material)
        {
            switch ((obj_material_types)material)
            {
                case obj_material_types.MAT_GLASS:
                case obj_material_types.MAT_CRYSTAL:
                case obj_material_types.MAT_HARD_CRYSTAL:
                case obj_material_types.MAT_GEMSTONE:
                    return true;
                default:
                    return false;
            }
        }

        /* Precious metals and crystal; an item's material shows in how it looks */
        public static bool IsAlwaysTwinkleMaterial(byte material)
        {
            switch ((obj_material_types)material)
            {
                case obj_material_types.MAT_GOLD:
                case obj_material_types.MAT_PLATINUM:
                case obj_material_types.MAT_ORICHALCUM:
                case obj_material_types.MAT_MITHRIL:
                case obj_material_types.MAT_ADAMANTIUM:
                case obj_material_types.MAT_CRYSTAL:
                case obj_material_types.MAT_HARD_CRYSTAL:
                    return true;
                default:
                    return false;
            }
        }

        /* Elemental, mythic or exceptional; the same fields the map's item property marks show */
        public static bool IsSpecialQuality(byte elementalEnchantment, byte mythicPrefix, byte mythicSuffix, byte exceptionality)
        {
            return elementalEnchantment != 0 || mythicPrefix != 0 || mythicSuffix != 0 || exceptionality != 0;
        }

        /* Food, reagents, rocks, balls, chains and venom never twinkle, whatever their material or
           quality. Neither do gem-class items of any other material than a gem's or an always-twinkle
           one: rocks, gray stones, pebbles and nuggets of base metal ore */
        public static bool IsNeverTwinkle(sbyte oclass, byte material)
        {
            switch ((obj_class_types)oclass)
            {
                case obj_class_types.FOOD_CLASS:
                case obj_class_types.REAGENT_CLASS:
                case obj_class_types.ROCK_CLASS:
                case obj_class_types.BALL_CLASS:
                case obj_class_types.CHAIN_CLASS:
                case obj_class_types.VENOM_CLASS:
                    return true;
                case obj_class_types.GEM_CLASS:
                    return !IsGemLikeMaterial(material) && !IsAlwaysTwinkleMaterial(material);
                default:
                    return false;
            }
        }

        public static bool IsAlwaysTwinkle(sbyte oclass, byte material)
        {
            return IsAlwaysTwinkle(oclass, material, false);
        }

        /* Wands, rings, amulets, coins, gems, nuggets of precious ore and special items twinkle whatever
           their dknown, more slowly once known */
        public static bool IsAlwaysTwinkle(sbyte oclass, byte material, bool special)
        {
            if (IsNeverTwinkle(oclass, material))
                return false;
            if (special)
                return true;

            switch ((obj_class_types)oclass)
            {
                case obj_class_types.WAND_CLASS:
                case obj_class_types.RING_CLASS:
                case obj_class_types.AMULET_CLASS:
                case obj_class_types.COIN_CLASS:
                /* Only gems and nuggets of precious ore are left of the gem class */
                case obj_class_types.GEM_CLASS:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsEligible(sbyte oclass, byte material, bool hallucinated, bool dknown, bool isUChainOrUBall)
        {
            return IsEligible(oclass, material, hallucinated, dknown, isUChainOrUBall, false);
        }

        public static bool IsEligible(sbyte oclass, byte material, bool hallucinated, bool dknown, bool isUChainOrUBall, bool special)
        {
            if (hallucinated || isUChainOrUBall || IsNeverTwinkle(oclass, material))
                return false;
            return IsAlwaysTwinkle(oclass, material, special) || IsOrdinaryEligible(oclass, material, dknown);
        }

        /* Twinkles without being an always-twinkle item, when its art is small: not examined, and of a class
           that twinkles by itself */
        public static bool IsOrdinaryEligible(sbyte oclass, byte material, bool dknown)
        {
            if (IsNeverTwinkle(oclass, material))
                return false;
            if (dknown && DknownIsMeaningful(oclass))
                return false;

            switch ((obj_class_types)oclass)
            {
                /* Weapons twinkle only as always-twinkle items, so thrown and trap missiles stay quiet */
                case obj_class_types.WEAPON_CLASS:
                case obj_class_types.COIN_CLASS:
                case obj_class_types.ILLOBJ_CLASS:
                case obj_class_types.RANDOM_CLASS:
                    return false;
                default:
                    return true;
            }
        }

        /* Small by class, used only when a tile sheet's pixels cannot be read */
        public static bool IsFallbackSmall(sbyte oclass)
        {
            switch ((obj_class_types)oclass)
            {
                case obj_class_types.RING_CLASS:
                case obj_class_types.AMULET_CLASS:
                case obj_class_types.WAND_CLASS:
                case obj_class_types.GEM_CLASS:
                    return true;
                default:
                    return false;
            }
        }

        /* Coin art by quantity, used only when a tile sheet's pixels cannot be read */
        public static bool IsCoinQuantitySmall(long quantity)
        {
            return quantity <= SmallCoinMaxQuantity;
        }

        /* Coin twinkles on the very slow rhythm share the coin budget; an unnoticed coin's first twinkles do not */
        public static bool IsInCoinBudget(bool coin, int rhythm)
        {
            return coin && rhythm == RhythmVerySlow;
        }

        /* Twinkles shown before an item counts as noticed: fewer for coins, which can fill whole rooms */
        public static int GetUnnoticedTwinkleLimit(bool coin)
        {
            return coin ? CoinUnnoticedTwinkles : MaxTwinklesPerItem;
        }

        /* The rhythm of an eligible floor item. Noticed means GetUnnoticedTwinkleLimit twinkles shown, its
           square stood on, or dknown. Unnoticed coins twinkle fast with small art and slowly with large art;
           items that twinkle without being always-twinkle items twinkle fast until noticed; other always-twinkle
           items twinkle slowly; noticed coins and noticed always-only items twinkle very slowly. */
        public static int GetRhythm(bool always, bool ordinary, bool coin, bool small, bool noticed)
        {
            if (coin)
            {
                if (noticed)
                    return RhythmVerySlow;
                return small ? RhythmFast : RhythmSlow;
            }
            if (ordinary && small)
            {
                if (!noticed)
                    return RhythmFast;
                return always ? RhythmSlow : RhythmNone;
            }
            if (!always)
                return RhythmNone;
            return noticed ? RhythmVerySlow : RhythmSlow;
        }

        public static int GetSlotTicks(int rhythm)
        {
            switch (rhythm)
            {
                case RhythmFast:
                    return SlotTicks;
                case RhythmSlow:
                    return SlowSlotTicks;
                case RhythmVerySlow:
                    return VerySlowSlotTicks;
                default:
                    return SlotTicks;
            }
        }

        public static int GetCycleRhythm(long cycle)
        {
            return (int)(cycle >> CycleRhythmShift);
        }

        /* Area and longest side of the opaque art, in native tile pixels */
        public static bool IsSmallSize(float nativeArea, float nativeLength)
        {
            return nativeArea <= SmallMaxArea && nativeLength <= SmallMaxLength;
        }

        /* Counts the pixels of a rectangle of a 32-bit pixel buffer whose alpha byte is at offset 3
           (Rgba8888 and Bgra8888) with alpha at least OpaqueAlpha, and their bounds */
        public static unsafe TileOpacity MeasureOpaque(byte* pixels, int rowBytes, int x0, int y0, int width, int height)
        {
            TileOpacity res = new TileOpacity();
            int area = 0;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            int x, y;
            for (y = 0; y < height; y++)
            {
                byte* row = pixels + (long)(y0 + y) * rowBytes + (long)x0 * 4;
                for (x = 0; x < width; x++)
                {
                    if (row[x * 4 + 3] >= OpaqueAlpha)
                    {
                        area++;
                        if (x < minX)
                            minX = x;
                        if (x > maxX)
                            maxX = x;
                        if (y < minY)
                            minY = y;
                        if (y > maxY)
                            maxY = y;
                    }
                }
            }

            if (area > 0)
            {
                res.Valid = true;
                res.Area = area;
                res.MinX = (short)minX;
                res.MinY = (short)minY;
                res.MaxX = (short)maxX;
                res.MaxY = (short)maxY;
            }
            return res;
        }

        /* The object id, or the map position for an object without one */
        public static uint GetKey(uint oid, int x, int y)
        {
            if (oid != 0)
                return oid;
            return 0x80000000u | ((uint)x << 8) | (uint)y;
        }

        public static uint Hash(uint a, uint b)
        {
            unchecked
            {
                uint x = a ^ (b * 0x9e3779b9u);
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }
        }

        /* One twinkle per slot of the fast rhythm, starting within the first half of the slot; the slots of
           different keys are offset from each other */
        public static bool TryGetActiveTwinkle(uint key, long tick, out long cycle, out int phaseTick)
        {
            return TryGetActiveTwinkle(key, tick, RhythmFast, out cycle, out phaseTick);
        }

        /* The same for any rhythm, whose slot's first half holds the start; the cycle carries the rhythm */
        public static bool TryGetActiveTwinkle(uint key, long tick, int rhythm, out long cycle, out int phaseTick)
        {
            int slotTicks = GetSlotTicks(rhythm);
            int jitterTicks = slotTicks / 2;
            long shifted = tick + Hash(key, (uint)rhythm + 1u) % (uint)slotTicks;
            long slotCycle = shifted / slotTicks;
            int start = (int)(Hash(key, (uint)slotCycle) % (uint)jitterTicks);
            phaseTick = (int)(shifted % slotTicks) - start;
            cycle = slotCycle | ((long)rhythm << CycleRhythmShift);
            return phaseTick >= 0 && phaseTick < DurationTicks;
        }

        /* Counts twinkles up to MaxTwinklesPerItem and stays there */
        public static byte IncrementCount(byte count)
        {
            return count < MaxTwinklesPerItem ? (byte)(count + 1) : (byte)MaxTwinklesPerItem;
        }

        /* True within the first ticks of a twinkle: at least two, and at least one frame's worth */
        public static bool IsAdmissionPhase(int phaseTick, double ticksPerFrame)
        {
            return phaseTick <= Math.Max(2, (int)Math.Ceiling(ticksPerFrame));
        }

        /* Rises quadratically to 1 at PeakFraction of the duration, then falls quadratically to 0 */
        public static float GetEnvelope(int phaseTick)
        {
            if (phaseTick < 0 || phaseTick >= DurationTicks)
                return 0f;

            float u = (phaseTick + 0.5f) / DurationTicks;
            float value;
            if (u < PeakFraction)
            {
                float a = 1f - u / PeakFraction;
                value = 1f - a * a;
            }
            else
            {
                float b = (u - PeakFraction) / (1f - PeakFraction);
                value = 1f - b * b;
            }
            return Math.Min(Math.Max(value, 0f), 1f);
        }

        public static float GetRotationDegrees(int phaseTick)
        {
            return -20f + 40f * phaseTick / (DurationTicks - 1);
        }

        /* Fractions of the opaque bounds, toward the upper right, jittered by up to 0.12 per cycle */
        public static void GetAnchor(uint key, long cycle, out float fx, out float fy)
        {
            uint h = Hash(key, (uint)cycle ^ 0x5bd1e995u);
            float j1 = ((h & 0xFFFFu) / 65535f - 0.5f) * 0.24f;
            float j2 = ((h >> 16) / 65535f - 0.5f) * 0.24f;
            fx = 0.62f + j1;
            fy = 0.30f + j2;
        }

        public static float GetPeakRadius(float opaqueWidth, float tileWidth)
        {
            return Math.Min(Math.Max(0.6f * opaqueWidth, 0.16f * tileWidth), 0.30f * tileWidth);
        }
    }
}
