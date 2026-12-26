using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* The Animation Speed setting; the numbers are saved */
    public enum GHAnimationSpeed
    {
        Normal = 0,
        Double = 1,
        Half = 2,
        Faster = 3,
        Slower = 4,
        Triple = 5,
        Quadruple = 6,
    }

    /* Map FPS choices derived from the display refresh rate: the rate itself, its half, and its
       exact divisions of at least MinimumFps, so that every map frame stays on screen for a whole
       number of refreshes. Half of an odd rate is stored rounded up: at 75 Hz, 38 stands for
       37.5 FPS. Free of UI types, so that the unit tests compile it. */
    public static class GHMapFps
    {
        public const int MinimumFps = 20;
        public const int HalvedDefaultMinimumHz = 69; /* the default divisor is at least 2 from this rate */
        public const int ThirdedDefaultMinimumHz = 144; /* the default divisor is at least 3 from this rate */
        public const int DefaultDivisorStepHz = 50; /* the default divisor rises by one per step from 200 Hz */
        public const int MaximumDefaultDivisor = 6;
        public const int TimerLoopDefaultMaxFps = 60;
        public const int UnknownRateFps = 60;
        public const int MaximumAuxiliaryFps = 95; /* leaves room for a 90 Hz screen that reports a little more */
        public const int MinimumAuxiliaryFps = 50; /* an exact division below this is too slow for menus */
        public const int FallbackAuxiliaryFps = 60;
        public const GHAnimationSpeed DefaultAnimationSpeed = GHAnimationSpeed.Normal;
        public const int NormalTileStepsPerSecond = 30; /* half the 60 steps of GUI animations, so that the engine's waits match them */
        public const int SingleFrameTileStepMaximumFps = 48; /* up to this rate a tile step lasts one frame */
        public const int EvenTileStepMinimumFps = 100; /* from this rate a tile step lasts an even number of frames */

        private static readonly int[] _standardRates = { 48, 50, 60, 72, 75, 90, 100, 120, 144, 165, 180, 200, 240, 300, 360 };

        /* A rate within 1.5 Hz of a standard rate is that rate: 59 and 61 are 60, 143 is 144 */
        public static int SnapRefreshRate(int roundedRefreshRate)
        {
            int i;
            for (i = 0; i < _standardRates.Length; i++)
            {
                if (Math.Abs(roundedRefreshRate - _standardRates[i]) * 2 <= 3)
                    return _standardRates[i];
            }
            return roundedRefreshRate;
        }

        /* 1 below HalvedDefaultMinimumHz, else refreshRate / DefaultDivisorStepHz, at least 2, or 3 from
           ThirdedDefaultMinimumHz, and at most MaximumDefaultDivisor */
        public static int GetDefaultDivisor(int refreshRate)
        {
            if (refreshRate < HalvedDefaultMinimumHz)
                return 1;
            int minimumDivisor = refreshRate < ThirdedDefaultMinimumHz ? 2 : 3;
            return Math.Max(minimumDivisor, Math.Min(MaximumDefaultDivisor, refreshRate / DefaultDivisorStepHz));
        }

        /* refreshRate / n, or 0 when it is not a whole number. Half of an odd rate counts, rounded up. */
        private static int GetDivision(int refreshRate, int n)
        {
            if (refreshRate % n == 0)
                return refreshRate / n;
            return n == 2 ? (refreshRate + 1) / 2 : 0;
        }

        /* Whether fps stands for half of an odd refresh rate, such as 38 for 37.5 at 75 Hz */
        private static bool IsHalfOfOddRate(int fps, int refreshRate)
        {
            return fps > MinimumFps && fps * 2 == refreshRate + 1;
        }

        /* The frame rate as shown to the player: 38 at 75 Hz is 37.5 */
        public static string GetFpsText(int fps, int refreshRate)
        {
            return IsHalfOfOddRate(fps, refreshRate) ? (fps - 1) + ".5" : fps.ToString();
        }

        /* The number of refreshes a frame stays on screen at fps: the nearest whole number, at least 1, so that a rate
           reported as 143 Hz paces like 144 Hz */
        public static int GetRefreshesPerFrame(int fps, int screenRefreshRate)
        {
            if (fps <= 0)
                return 1;
            return Math.Max(1, (screenRefreshRate + fps / 2) / fps);
        }

        /* Ascending: every division GetDivision(refreshRate, n) for n = 2, 3, ... with refreshRate / n >= MinimumFps, then
           the rate itself. A rate below MinimumFps offers only itself; 0 or less offers nothing. */
        public static List<int> GetOfferedFps(int refreshRate)
        {
            List<int> res = new List<int>();
            if (refreshRate <= 0)
                return res;

            int n;
            for (n = 2; refreshRate >= MinimumFps * n; n++)
            {
                int fps = GetDivision(refreshRate, n);
                if (fps > 0)
                    res.Add(fps);
            }
            res.Reverse();
            res.Add(refreshRate);
            return res;
        }

        /* The same rule as GetOfferedFps without allocating; called every frame */
        public static bool IsOffered(int fps, int refreshRate)
        {
            if (refreshRate <= 0 || fps <= 0)
                return false;
            if (fps == refreshRate)
                return true;
            return fps >= MinimumFps && fps < refreshRate
                && (refreshRate % fps == 0 || IsHalfOfOddRate(fps, refreshRate));
        }

        /* The frame rate of menus and text windows: the highest exact division of the refresh rate that is at most
           MaximumAuxiliaryFps, whatever the map frame rate; FallbackAuxiliaryFps when that is below MinimumAuxiliaryFps,
           as on a 175 Hz screen. The timer loop follows the map frame rate from FallbackAuxiliaryFps up instead. */
        public static int GetAuxiliaryFps(int mapFps, int refreshRate, bool platformLoop)
        {
            if (!platformLoop)
                return Math.Max(FallbackAuxiliaryFps, Math.Min(MaximumAuxiliaryFps, mapFps));

            int n;
            for (n = 1; refreshRate >= MinimumAuxiliaryFps * n; n++)
            {
                if (refreshRate % n == 0 && refreshRate / n <= MaximumAuxiliaryFps)
                    return refreshRate / n;
            }
            return FallbackAuxiliaryFps;
        }

        /* The highest offered division by GetDefaultDivisor(refreshRate) or more;
           without the platform render loop, also at most TimerLoopDefaultMaxFps. The lowest
           offered value when none qualifies; UnknownRateFps when the rate is 0 or less. */
        public static int GetDefaultFps(int refreshRate, bool platformLoop)
        {
            if (refreshRate <= 0)
                return UnknownRateFps;

            int divisor = GetDefaultDivisor(refreshRate);
            int lowest = refreshRate;
            int n;
            for (n = 1; n == 1 || refreshRate >= MinimumFps * n; n++)
            {
                int fps = GetDivision(refreshRate, n);
                if (fps == 0)
                    continue;
                if (n >= divisor && (platformLoop || fps <= TimerLoopDefaultMaxFps))
                    return fps;
                lowest = fps;
            }
            return lowest;
        }

        /* The stored setting (-1 = default) resolved against a refresh rate: the setting when it
           is offered, otherwise the default. An unknown rate keeps a positive setting, at most
           UnknownRateFps. */
        public static int GetEffectiveFps(int setting, int refreshRate, bool platformLoop)
        {
            if (refreshRate <= 0)
                return setting > 0 ? Math.Min(setting, UnknownRateFps) : UnknownRateFps;
            if (setting > 0 && IsOffered(setting, refreshRate))
                return setting;
            return GetDefaultFps(refreshRate, platformLoop);
        }

        /* General animation counter steps per frame at normal speed: 2 at 20 FPS or less, else one step per
           GetFramesPerTileStep frames */
        public static double GetTileAnimationFrameSpeed(int fps)
        {
            return GetTileAnimationFrameSpeed(fps, 1.0);
        }

        /* The same at an animation speed, from GetAnimationSpeedFactor; a step always lasts a whole number of frames */
        public static double GetTileAnimationFrameSpeed(int fps, double speedFactor)
        {
            if (fps <= MinimumFps)
                return 2.0 * speedFactor;
            return 1.0 / Math.Max(1.0, Math.Round(GetFramesPerTileStep(fps) / speedFactor));
        }

        /* One frame up to SingleFrameTileStepMaximumFps, so 45 and 48 steps a second at 45 and 48 FPS. Above it the number of
           frames that brings tile animations nearest to NormalTileStepsPerSecond, the smaller one of two equally near. From
           EvenTileStepMinimumFps the nearest even number, so that Double is always offered there. */
        private static int GetFramesPerTileStep(int fps)
        {
            if (fps <= SingleFrameTileStepMaximumFps)
                return 1;
            if (fps >= EvenTileStepMinimumFps)
                return 2 * GetNearestDivisor(fps, 2 * NormalTileStepsPerSecond);
            return GetNearestDivisor(fps, NormalTileStepsPerSecond);
        }

        /* fps / stepsPerSecond rounded to the nearest whole number, halves down, at least 1 */
        private static int GetNearestDivisor(int fps, int stepsPerSecond)
        {
            return Math.Max(1, (2 * fps + stepsPerSecond - 1) / (2 * stepsPerSecond));
        }

        /* How fast animations play at an Animation Speed setting, 1 for Normal, or 0 where the map frame rate does not offer
           it. Double, Triple and Quadruple need a number of frames per tile step that they divide. Faster and Slower change
           that number by one, and are offered where the result differs from Double and Half. */
        public static double GetAnimationSpeedFactor(GHAnimationSpeed speed, int fps)
        {
            if (speed == GHAnimationSpeed.Normal)
                return 1.0;
            if (speed == GHAnimationSpeed.Half)
                return 0.5;
            if (fps <= MinimumFps)
                return 0.0;

            int normalFrames = GetFramesPerTileStep(fps);
            int frames = 0;
            switch (speed)
            {
            case GHAnimationSpeed.Double:
                if (normalFrames % 2 == 0)
                    frames = normalFrames / 2;
                break;
            case GHAnimationSpeed.Triple:
                if (normalFrames % 3 == 0)
                    frames = normalFrames / 3;
                break;
            case GHAnimationSpeed.Quadruple:
                if (normalFrames % 4 == 0)
                    frames = normalFrames / 4;
                break;
            case GHAnimationSpeed.Faster:
                if (normalFrames >= 3)
                    frames = normalFrames - 1;
                break;
            case GHAnimationSpeed.Slower:
                if (normalFrames >= 2)
                    frames = normalFrames + 1;
                break;
            default:
                break;
            }
            return frames > 0 ? (double)normalFrames / frames : 0.0;
        }

        /* Main counter scale for GUI animations, which are designed at 60 FPS */
        public static double GetGuiAnimationMultiplier(int fps)
        {
            return fps > 0 ? 60.0 / fps : 1.0;
        }

        /* The default of the retired fixed-list Map FPS setting, reproduced to recognize it in a stored value */
        public static int GetLegacyDefaultFps(int roundedRefreshRate, bool platformLoop, bool isAvalonia)
        {
            if (isAvalonia && platformLoop && roundedRefreshRate >= 90 && roundedRefreshRate % 90 == 0)
                return 90;
            if (platformLoop && roundedRefreshRate >= 80 && roundedRefreshRate % 80 == 0)
                return 80;
            else if (platformLoop && roundedRefreshRate >= 72 && roundedRefreshRate % 72 == 0)
                return 72;
            else if (roundedRefreshRate >= 60)
                return 60;
            else if (roundedRefreshRate >= 40)
                return 40;
            else
                return 30;
        }

        /* The setting for a retired Map FPS enum index (-1 = default; the table is the retired enum order).
           The Settings page used to store the resolved default rather than -1, so the retired default level
           becomes -1 too: the value of GetLegacyDefaultFps at the refresh rate, or, while the rate is unknown
           (0 or less), any value that rule can give at 60 Hz or more -- 60, 72 and 80 with the platform render
           loop, and 90 with it on Avalonia. */
        public static int MigrateLegacyIndex(int legacyIndex, int roundedRefreshRate, bool platformLoop, bool isAvalonia)
        {
            int fps;
            switch (legacyIndex)
            {
                case 0: fps = 20; break;
                case 1: fps = 30; break;
                case 2: fps = 40; break;
                case 3: fps = 60; break;
                case 4: fps = 72; break;
                case 5: fps = 80; break;
                case 6: fps = 90; break;
                case 7: fps = 120; break;
                case 8: fps = 144; break;
                default: return -1;
            }
            bool wasDefaultLevel;
            if (roundedRefreshRate > 0)
                wasDefaultLevel = fps == GetLegacyDefaultFps(roundedRefreshRate, platformLoop, isAvalonia);
            else
                wasDefaultLevel = fps == 60 || (platformLoop && (fps == 72 || fps == 80 || (isAvalonia && fps == 90)));
            return wasDefaultLevel ? -1 : fps;
        }

        /* Timer interval in milliseconds; never longer than one frame at the given rate */
        public static uint GetIntervalMs(int fps)
        {
            return fps > 0 ? (uint)(1000 / fps) : 100U;
        }
    }
}
