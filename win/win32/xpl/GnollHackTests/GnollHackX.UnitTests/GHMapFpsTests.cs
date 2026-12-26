using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHMapFps: refresh-rate snapping, the offered Map FPS values, the default divisor
       and default, resolving a stored setting, and the animation factors, which must equal the
       per-rate values the game used before the Map FPS setting became an integer. */
    public class GHMapFpsTests
    {
        [Theory]
        [InlineData(30, new int[] { 30 })]
        [InlineData(48, new int[] { 24, 48 })]
        [InlineData(50, new int[] { 25, 50 })]
        [InlineData(60, new int[] { 20, 30, 60 })]
        [InlineData(72, new int[] { 24, 36, 72 })]
        [InlineData(75, new int[] { 25, 38, 75 })]
        [InlineData(80, new int[] { 20, 40, 80 })]
        [InlineData(90, new int[] { 30, 45, 90 })]
        [InlineData(100, new int[] { 20, 25, 50, 100 })]
        [InlineData(120, new int[] { 20, 24, 30, 40, 60, 120 })]
        [InlineData(144, new int[] { 24, 36, 48, 72, 144 })]
        [InlineData(150, new int[] { 25, 30, 50, 75, 150 })]
        [InlineData(165, new int[] { 33, 55, 83, 165 })]
        [InlineData(180, new int[] { 20, 30, 36, 45, 60, 90, 180 })]
        [InlineData(200, new int[] { 20, 25, 40, 50, 100, 200 })]
        [InlineData(240, new int[] { 20, 24, 30, 40, 48, 60, 80, 120, 240 })]
        [InlineData(250, new int[] { 25, 50, 125, 250 })]
        [InlineData(280, new int[] { 20, 28, 35, 40, 56, 70, 140, 280 })]
        [InlineData(300, new int[] { 20, 25, 30, 50, 60, 75, 100, 150, 300 })]
        [InlineData(360, new int[] { 20, 24, 30, 36, 40, 45, 60, 72, 90, 120, 180, 360 })]
        [InlineData(15, new int[] { 15 })]
        [InlineData(0, new int[] { })]
        public void GetOfferedFps_ListsTheRateAndItsDivisions(int refreshRate, int[] expected)
        {
            Assert.Equal(new List<int>(expected), GHMapFps.GetOfferedFps(refreshRate));
        }

        [Fact]
        public void IsOffered_AgreesWithGetOfferedFps()
        {
            int rate, fps;
            for (rate = 1; rate <= 500; rate++)
            {
                List<int> offered = GHMapFps.GetOfferedFps(rate);
                for (fps = 1; fps <= 500; fps++)
                    Assert.True(offered.Contains(fps) == GHMapFps.IsOffered(fps, rate), "rate " + rate + ", fps " + fps);
            }
        }

        [Theory]
        [InlineData(59, 60)]
        [InlineData(61, 60)]
        [InlineData(119, 120)]
        [InlineData(143, 144)]
        [InlineData(89, 90)]
        [InlineData(359, 360)]
        [InlineData(95, 95)]
        [InlineData(85, 85)]
        [InlineData(0, 0)]
        public void SnapRefreshRate_SnapsNearStandardRates(int rate, int expected)
        {
            Assert.Equal(expected, GHMapFps.SnapRefreshRate(rate));
        }

        [Theory]
        [InlineData(60, 1)]
        [InlineData(68, 1)]
        [InlineData(69, 2)]
        [InlineData(72, 2)]
        [InlineData(75, 2)]
        [InlineData(90, 2)]
        [InlineData(99, 2)]
        [InlineData(100, 2)]
        [InlineData(143, 2)]
        [InlineData(144, 3)]
        [InlineData(149, 3)]
        [InlineData(150, 3)]
        [InlineData(199, 3)]
        [InlineData(200, 4)]
        [InlineData(249, 4)]
        [InlineData(250, 5)]
        [InlineData(299, 5)]
        [InlineData(300, 6)]
        [InlineData(480, 6)]
        public void GetDefaultDivisor_HalvesFrom69ThirdsFrom144AndStepsEvery50HzFrom200(int rate, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetDefaultDivisor(rate));
        }

        [Theory]
        [InlineData(30, 30, 30)]
        [InlineData(48, 48, 48)]
        [InlineData(60, 60, 60)]
        [InlineData(68, 68, 34)]
        [InlineData(69, 35, 35)]
        [InlineData(72, 36, 36)]
        [InlineData(75, 38, 38)]
        [InlineData(80, 40, 40)]
        [InlineData(85, 43, 43)]
        [InlineData(90, 45, 45)]
        [InlineData(99, 50, 50)]
        [InlineData(100, 50, 50)]
        [InlineData(101, 51, 51)]
        [InlineData(120, 60, 60)]
        [InlineData(144, 48, 48)]
        [InlineData(150, 50, 50)]
        [InlineData(165, 55, 55)]
        [InlineData(175, 35, 35)]
        [InlineData(180, 60, 60)]
        [InlineData(200, 50, 50)]
        [InlineData(240, 60, 60)]
        [InlineData(250, 50, 50)]
        [InlineData(280, 56, 56)]
        [InlineData(300, 50, 50)]
        [InlineData(360, 60, 60)]
        [InlineData(0, 60, 60)]
        public void GetDefaultFps_FollowsTheDivisorAndTheTimerLoopCap(int rate, int withPlatformLoop, int withoutPlatformLoop)
        {
            Assert.Equal(withPlatformLoop, GHMapFps.GetDefaultFps(rate, true));
            Assert.Equal(withoutPlatformLoop, GHMapFps.GetDefaultFps(rate, false));
        }

        [Fact]
        public void GetDefaultFps_IsAlwaysOffered()
        {
            int rate;
            for (rate = 1; rate <= 500; rate++)
            {
                Assert.True(GHMapFps.IsOffered(GHMapFps.GetDefaultFps(rate, true), rate), "platform loop, rate " + rate);
                Assert.True(GHMapFps.IsOffered(GHMapFps.GetDefaultFps(rate, false), rate), "timer loop, rate " + rate);
            }
        }

        [Theory]
        [InlineData(38, 75, "37.5")]
        [InlineData(43, 85, "42.5")]
        [InlineData(83, 165, "82.5")]
        [InlineData(25, 75, "25")]
        [InlineData(75, 75, "75")]
        [InlineData(36, 72, "36")]
        [InlineData(38, 76, "38")]
        [InlineData(60, 0, "60")]
        public void GetFpsText_ShowsHalvesOfOddRates(int fps, int rate, string expected)
        {
            Assert.Equal(expected, GHMapFps.GetFpsText(fps, rate));
        }

        [Theory]
        [InlineData(60, 60, 1)]
        [InlineData(60, 57, 1)]
        [InlineData(60, 0, 1)]
        [InlineData(0, 60, 1)]
        [InlineData(36, 72, 2)]
        [InlineData(38, 75, 2)]
        [InlineData(38, 74, 2)]
        [InlineData(45, 91, 2)]
        [InlineData(48, 144, 3)]
        [InlineData(48, 143, 3)]
        [InlineData(55, 164, 3)]
        [InlineData(60, 239, 4)]
        [InlineData(60, 175, 3)]
        public void GetRefreshesPerFrame_IsTheNearestWholeNumber(int fps, int screenRate, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetRefreshesPerFrame(fps, screenRate));
        }

        /* A screen that reports one hertz more or less than its nominal rate is paced like the nominal rate */
        [Fact]
        public void GetRefreshesPerFrame_IgnoresAOneHertzMisreport()
        {
            foreach (int rate in new[] { 60, 72, 75, 90, 100, 120, 144, 165, 180, 200, 240, 300, 360 })
            {
                foreach (int fps in GHMapFps.GetOfferedFps(rate))
                {
                    int expected = GHMapFps.GetRefreshesPerFrame(fps, rate);
                    Assert.True(System.Math.Abs((double)rate / expected - fps) <= 0.5, "rate " + rate + ", fps " + fps);
                    Assert.Equal(expected, GHMapFps.GetRefreshesPerFrame(fps, rate - 1));
                    Assert.Equal(expected, GHMapFps.GetRefreshesPerFrame(fps, rate + 1));
                }
            }
        }

        [Theory]
        [InlineData(45, 90, 45)]
        [InlineData(60, 144, 48)]
        [InlineData(48, 144, 48)]
        [InlineData(72, 144, 72)]
        [InlineData(-1, 144, 48)]
        [InlineData(-1, 90, 45)]
        [InlineData(-1, 72, 36)]
        [InlineData(72, 72, 72)]
        [InlineData(-1, 75, 38)]
        [InlineData(38, 75, 38)]
        [InlineData(75, 75, 75)]
        [InlineData(38, 144, 48)]
        [InlineData(1000, 60, 60)]
        [InlineData(90, 0, 60)]
        [InlineData(30, 0, 30)]
        [InlineData(-1, 0, 60)]
        public void GetEffectiveFps_KeepsOfferedSettingsOnly(int setting, int rate, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetEffectiveFps(setting, rate, true));
        }

        /* Tile animations take about 30 steps a second, except at 20 FPS and from 36 to 48 FPS; GUI animations are scaled to 60 FPS */
        [Theory]
        [InlineData(20, 2.0, 3.0)]
        [InlineData(30, 1.0, 2.0)]
        [InlineData(36, 1.0, 5.0 / 3.0)]
        [InlineData(38, 1.0, 60.0 / 38.0)]
        [InlineData(40, 1.0, 1.5)]
        [InlineData(60, 0.5, 1.0)]
        [InlineData(72, 0.5, 5.0 / 6.0)]
        [InlineData(80, 1.0 / 3.0, 0.75)]
        [InlineData(90, 1.0 / 3.0, 2.0 / 3.0)]
        [InlineData(120, 1.0 / 4.0, 0.5)]
        [InlineData(144, 1.0 / 4.0, 5.0 / 12.0)]
        [InlineData(180, 1.0 / 6.0, 1.0 / 3.0)]
        [InlineData(45, 1.0, 4.0 / 3.0)]
        [InlineData(48, 1.0, 1.25)]
        [InlineData(50, 0.5, 1.2)]
        public void AnimationFactors_MatchThePerRateValues(int fps, double tileFrameSpeed, double guiMultiplier)
        {
            Assert.Equal(tileFrameSpeed, GHMapFps.GetTileAnimationFrameSpeed(fps), 10);
            Assert.Equal(guiMultiplier, GHMapFps.GetGuiAnimationMultiplier(fps), 10);
        }

        /* Frames per tile step at each speed; 0 where not offered */
        [Theory]
        [InlineData(30, 0, 0, 0, 0, 1, 0, 2)]
        [InlineData(36, 0, 0, 0, 0, 1, 0, 2)]
        [InlineData(38, 0, 0, 0, 0, 1, 0, 2)]
        [InlineData(45, 0, 0, 0, 0, 1, 0, 2)]
        [InlineData(48, 0, 0, 0, 0, 1, 0, 2)]
        [InlineData(50, 0, 0, 1, 0, 2, 3, 4)]
        [InlineData(60, 0, 0, 1, 0, 2, 3, 4)]
        [InlineData(72, 0, 0, 1, 0, 2, 3, 4)]
        [InlineData(75, 0, 0, 1, 0, 2, 3, 4)]
        [InlineData(90, 0, 1, 0, 2, 3, 4, 6)]
        [InlineData(100, 1, 0, 2, 3, 4, 5, 8)]
        [InlineData(120, 1, 0, 2, 3, 4, 5, 8)]
        [InlineData(144, 1, 0, 2, 3, 4, 5, 8)]
        [InlineData(165, 0, 2, 3, 5, 6, 7, 12)]
        [InlineData(180, 0, 2, 3, 5, 6, 7, 12)]
        [InlineData(200, 0, 2, 3, 5, 6, 7, 12)]
        [InlineData(240, 2, 0, 4, 7, 8, 9, 16)]
        public void AnimationSpeeds_GiveTheseFramesPerTileStep(int fps, int quadruple, int triple, int twice, int faster, int normal,
            int slower, int half)
        {
            Assert.Equal(new double[] { quadruple, triple, twice, faster, normal, slower, half }, SpeedsFastestFirst.Select(speed => FramesPerTileStep(speed, fps)));
        }

        [Fact]
        public void AnimationSpeeds_At20Fps_AreNormalAndHalf()
        {
            Assert.Equal(new[] { 0.0, 0.0, 0.0, 0.0, 0.5, 0.0, 1.0 }, SpeedsFastestFirst.Select(speed => FramesPerTileStep(speed, 20)));
        }

        /* On the map a speed is exact, and no two offered speeds are equal; in menus, which draw at a rate of their own, a
           step still lasts a whole number of frames */
        [Fact]
        public void AnimationSpeeds_AreWholeFramesAndFallFromQuadrupleToHalf()
        {
            foreach (int rate in new[] { 60, 72, 75, 90, 100, 110, 120, 144, 165, 175, 180, 200, 240, 300, 360 })
            {
                int auxiliaryFps = GHMapFps.GetAuxiliaryFps(rate, rate, true);
                foreach (int fps in GHMapFps.GetOfferedFps(rate))
                {
                    if (fps >= GHMapFps.EvenTileStepMinimumFps)
                        Assert.True(GHMapFps.GetAnimationSpeedFactor(GHAnimationSpeed.Double, fps) > 0.0, "Double at " + fps + " FPS");
                    double previous = double.MaxValue;
                    foreach (GHAnimationSpeed speed in SpeedsFastestFirst)
                    {
                        double factor = GHMapFps.GetAnimationSpeedFactor(speed, fps);
                        if (factor <= 0.0)
                            continue;
                        string message = speed + " at " + fps + " FPS";
                        Assert.True(factor < previous, message);
                        previous = factor;
                        Assert.Equal(GHMapFps.GetTileAnimationFrameSpeed(fps) * factor, GHMapFps.GetTileAnimationFrameSpeed(fps, factor), 10);

                        double menuFrames = 1.0 / GHMapFps.GetTileAnimationFrameSpeed(auxiliaryFps, factor);
                        Assert.True(menuFrames >= 1.0 && Math.Abs(menuFrames - Math.Round(menuFrames)) < 1e-9, message);
                    }
                }
            }
        }

        private static readonly GHAnimationSpeed[] SpeedsFastestFirst =
        {
            GHAnimationSpeed.Quadruple, GHAnimationSpeed.Triple, GHAnimationSpeed.Double, GHAnimationSpeed.Faster,
            GHAnimationSpeed.Normal, GHAnimationSpeed.Slower, GHAnimationSpeed.Half
        };

        private static double FramesPerTileStep(GHAnimationSpeed speed, int fps)
        {
            double factor = GHMapFps.GetAnimationSpeedFactor(speed, fps);
            return factor > 0.0 ? Math.Round(1.0 / GHMapFps.GetTileAnimationFrameSpeed(fps, factor), 9) : 0.0;
        }

        [Theory]
        [InlineData(60, 60)]
        [InlineData(72, 72)]
        [InlineData(75, 75)]
        [InlineData(90, 90)]
        [InlineData(95, 95)]
        [InlineData(100, 50)]
        [InlineData(110, 55)]
        [InlineData(120, 60)]
        [InlineData(144, 72)]
        [InlineData(165, 55)]
        [InlineData(175, 60)]
        [InlineData(180, 90)]
        [InlineData(200, 50)]
        [InlineData(240, 80)]
        [InlineData(300, 75)]
        [InlineData(360, 90)]
        [InlineData(0, 60)]
        public void GetAuxiliaryFps_IsTheHighestExactDivisionUpTo95(int rate, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetAuxiliaryFps(30, rate, true));
            Assert.Equal(expected, GHMapFps.GetAuxiliaryFps(rate, rate, true));
        }

        [Theory]
        [InlineData(45, 60)]
        [InlineData(75, 75)]
        [InlineData(120, 95)]
        public void GetAuxiliaryFps_FollowsTheMapFpsInTheTimerLoop(int mapFps, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetAuxiliaryFps(mapFps, 120, false));
        }

        /* The retired UIUtils.GetDefaultMapFPS rule */
        [Theory]
        [InlineData(60, true, false, 60)]
        [InlineData(60, false, false, 60)]
        [InlineData(72, true, false, 72)]
        [InlineData(72, false, false, 60)]
        [InlineData(144, true, false, 72)]
        [InlineData(144, false, false, 60)]
        [InlineData(160, true, false, 80)]
        [InlineData(240, true, false, 80)]
        [InlineData(240, true, true, 80)]
        [InlineData(90, true, true, 90)]
        [InlineData(90, true, false, 60)]
        [InlineData(180, true, true, 90)]
        [InlineData(95, true, true, 60)]
        [InlineData(120, true, false, 60)]
        [InlineData(50, true, false, 40)]
        [InlineData(30, true, false, 30)]
        public void GetLegacyDefaultFps_ReproducesTheRetiredRule(int rate, bool platformLoop, bool isAvalonia, int expected)
        {
            Assert.Equal(expected, GHMapFps.GetLegacyDefaultFps(rate, platformLoop, isAvalonia));
        }

        [Theory]
        /* Known refresh rate: only the retired default level at that rate becomes -1 */
        [InlineData(-1, 60, true, false, -1)]
        [InlineData(3, 60, true, false, -1)]
        [InlineData(2, 60, true, false, 40)]
        [InlineData(1, 60, true, false, 30)]
        [InlineData(4, 144, true, false, -1)]
        [InlineData(3, 144, true, false, 60)]
        [InlineData(4, 144, false, false, 72)]
        [InlineData(3, 144, false, false, -1)]
        [InlineData(6, 90, true, true, -1)]
        [InlineData(6, 95, true, true, 90)]
        [InlineData(3, 95, true, true, -1)]
        [InlineData(2, 50, true, false, -1)]
        [InlineData(7, 120, true, false, 120)]
        [InlineData(8, 144, true, false, 144)]
        /* Unknown refresh rate: every retired default level at 60 Hz or more becomes -1 */
        [InlineData(3, 0, false, false, -1)]
        [InlineData(4, 0, true, false, -1)]
        [InlineData(4, 0, false, false, 72)]
        [InlineData(5, 0, true, false, -1)]
        [InlineData(6, 0, true, true, -1)]
        [InlineData(6, 0, true, false, 90)]
        [InlineData(2, 0, true, true, 40)]
        /* Out of range */
        [InlineData(9, 60, true, true, -1)]
        [InlineData(-5, 60, true, true, -1)]
        public void MigrateLegacyIndex_MapsTheOldDefaultLevelToDefault(int legacyIndex, int rate, bool platformLoop, bool isAvalonia, int expected)
        {
            Assert.Equal(expected, GHMapFps.MigrateLegacyIndex(legacyIndex, rate, platformLoop, isAvalonia));
        }

        [Theory]
        [InlineData(60, 16U)]
        [InlineData(90, 11U)]
        [InlineData(45, 22U)]
        [InlineData(120, 8U)]
        [InlineData(20, 50U)]
        [InlineData(0, 100U)]
        public void GetIntervalMs_IsOneFrameRoundedDown(int fps, uint expected)
        {
            Assert.Equal(expected, GHMapFps.GetIntervalMs(fps));
        }
    }
}
