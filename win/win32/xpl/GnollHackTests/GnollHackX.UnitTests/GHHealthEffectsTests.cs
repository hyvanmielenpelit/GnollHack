using System;
using System.Collections.Generic;
using System.Linq;
using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHHealthEffects: the strength for damage and lost levels, the damage threshold and the damage waiting to reach
       it, how damage and levels add up while they are visible, the damage flash's rises, hold, fade, tint and its limit of
       two rises a second, the critical health level, the glow's phases, colors, turns and breath. */
    public class GHHealthEffectsTests
    {
        private const double Threshold = GHHealthEffects.ThresholdShare;
        private const ulong Stone = 1UL << (int)bl_conditions.BL_COND_STONE;
        private const ulong Slime = 1UL << (int)bl_conditions.BL_COND_SLIME;
        private const ulong Rot = 1UL << (int)bl_conditions.BL_COND_ROT;

        private static readonly bl_conditions[] DeadlyConditions =
        {
            bl_conditions.BL_COND_STONE, bl_conditions.BL_COND_STRNGL, bl_conditions.BL_COND_SUFFOC,
            bl_conditions.BL_COND_SLIME, bl_conditions.BL_COND_FOODPOIS, bl_conditions.BL_COND_TERMILL,
        };

        [Fact]
        public void GetDamageStrength_AHintForAScratch_FullForHalfOfTheMaximum()
        {
            Assert.Equal(0f, GHHealthEffects.GetDamageStrength(0.0));
            Assert.InRange(GHHealthEffects.GetDamageStrength(0.001), 0.05f, 0.12f);
            Assert.InRange(GHHealthEffects.GetDamageStrength(0.01), 0.05f, 0.15f);
            Assert.Equal(1f, GHHealthEffects.GetDamageStrength(0.5));
            Assert.Equal(1f, GHHealthEffects.GetDamageStrength(3.0));
            int i;
            for (i = 1; i <= 50; i++)
                Assert.True(GHHealthEffects.GetDamageStrength(i / 100.0) > GHHealthEffects.GetDamageStrength((i - 1) / 100.0));
        }

        [Fact]
        public void GetFlashTintOpacity_InStepForWeakFlashes_AndMoreForStrongOnes()
        {
            Assert.Equal(0f, GHHealthEffects.GetFlashTintOpacity(0f));
            Assert.Equal(GHHealthEffects.DamageFlashFullTintOpacity, GHHealthEffects.GetFlashTintOpacity(1f), 4);
            /* A hit for a tenth of the maximum hit points */
            float weak = GHHealthEffects.GetDamageStrength(0.1);
            Assert.InRange(GHHealthEffects.GetFlashTintOpacity(weak) / (weak * GHHealthEffects.DamageFlashWeakTintOpacity), 1f, 1.05f);
            int i;
            for (i = 1; i <= 100; i++)
                Assert.True(GHHealthEffects.GetFlashTintOpacity(i / 100f) > GHHealthEffects.GetFlashTintOpacity((i - 1) / 100f));
        }

        /* The share of the maximum hit points that flashes at a strength */
        private static double ShareFor(float strength)
        {
            return (strength - GHHealthEffects.SmallestDamageStrength) / (1.0 - GHHealthEffects.SmallestDamageStrength) * GHHealthEffects.FullStrengthShare;
        }

        [Fact]
        public void Flash_RisesHoldsAndFades()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(0.8f), Threshold, 10.0);
            List<float> levels = new List<float>();
            int i;
            for (i = 0; i <= 80; i++)
                levels.Add(flash.Update(10.0 + i / 60.0));
            Assert.Equal(0.8f, levels[5], 3);
            Assert.Equal(0.8f, levels.Max(), 3);
            Assert.Equal(0.8f, levels[18], 3);
            Assert.InRange(levels[45], 0.2f, 0.6f);
            Assert.Equal(0f, levels[75]);
        }

        [Fact]
        public void Flash_WeakAndStrong_LastEquallyLong()
        {
            Assert.InRange(CountLitFrames(0.35f) - CountLitFrames(1f), -4, 4);
        }

        private static int CountLitFrames(float strength)
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(strength), Threshold, 10.0);
            int i, lit = 0;
            for (i = 0; i < 120; i++)
            {
                if (flash.Update(10.0 + i / 60.0) > 0f)
                    lit++;
            }
            return lit;
        }

        [Fact]
        public void Flash_StrongerHitDuringAFlash_KeepsItLitAndRaisesItLater()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(0.5f), Threshold, 10.0);
            int i;
            for (i = 0; i <= 60; i++)
            {
                if (i == 9) /* 0.15 s */
                    flash.AddDamage(ShareFor(1f), Threshold, 10.0 + i / 60.0);
                float level = flash.Update(10.0 + i / 60.0);
                if (i >= 6 && i <= 32)
                    Assert.Equal(0.5f, level, 3);
                if (i == 38)
                    Assert.Equal(1f, level, 3);
            }
        }

        [Theory]
        [InlineData(20)]
        [InlineData(60)]
        [InlineData(120)]
        public void Flash_RisesAtMostTwiceInAnySecond(int fps)
        {
            Random random = new Random(1);
            GHDamageFlash flash = new GHDamageFlash();
            List<double> rises = new List<double>();
            float previous = 0f;
            bool rising = false;
            int i;
            for (i = 0; i < 300 * fps; i++)
            {
                double now = 5.0 + i / (double)fps;
                if (random.Next(fps) < 4) /* about four hits a second */
                    flash.AddDamage(0.3 * random.NextDouble(), Threshold, now);
                float level = flash.Update(now);
                if (level > previous + 1e-6f)
                {
                    if (!rising)
                        rises.Add(now);
                    rising = true;
                }
                else
                    rising = false;
                previous = level;
            }
            Assert.True(rises.Count > 100);
            for (i = 2; i < rises.Count; i++)
                Assert.True(rises[i] - rises[i - 2] > 1.0);
        }

        [Fact]
        public void Flash_NotDrawnForAWhile_DropsAWaitingFlash()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(0.5f), Threshold, 10.0);
            flash.Update(10.0);
            flash.Update(10.1);
            flash.AddDamage(ShareFor(1f), Threshold, 10.2);
            Assert.Equal(0f, flash.Update(70.0));
            Assert.Equal(0f, flash.Update(70.1));
        }

        [Fact]
        public void Flash_FrameTimeSlightlyBeforeTheHit_GivesNoNegativeLevel()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(1f), Threshold, 10.01);
            Assert.InRange(flash.Update(10.0), 0f, 1f);
            Assert.InRange(flash.Update(10.02), 0f, 1f);
            flash.Update(10.05);
            Assert.Equal(1f, flash.Update(10.12), 3);
        }

        [Fact]
        public void Flash_Clear_EndsIt()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(ShareFor(1f), Threshold, 10.0);
            flash.Update(10.0);
            flash.Update(10.1);
            flash.Clear();
            Assert.Equal(0f, flash.Update(10.12));
            Assert.Equal(0f, flash.Update(10.2));
        }

        [Theory]
        [InlineData(0, 0.0, 0.0)]
        [InlineData(1, 0.7, 0.8)]
        [InlineData(2, 0.85, 0.9)]
        [InlineData(3, 1.0, 0.95)]
        [InlineData(10, 1.0, 1.0)]
        public void LevelLoss_StrengthAndTint(int levels, double strength, double tint)
        {
            Assert.Equal(strength, GHHealthEffects.GetLevelLossStrength(levels), 2);
            Assert.Equal(tint, GHHealthEffects.GetLevelLossTint(levels), 2);
        }

        [Fact]
        public void GetFlashColor_FromDamageToLevelLoss()
        {
            Assert.Equal(GHHealthEffects.DamageColor, GHHealthEffects.GetFlashColor(0f));
            Assert.Equal(GHHealthEffects.LevelLossColor, GHHealthEffects.GetFlashColor(1f));
        }

        /* Runs a flash at 60 FPS and returns the strongest level from each hit until the next one, or for two seconds */
        private static List<float> Hit(double interval, params double[] shares)
        {
            GHDamageFlash flash = new GHDamageFlash();
            List<float> strongest = new List<float>();
            int step = Math.Max(1, (int)Math.Round(interval * 60.0));
            int i;
            for (i = 0; i < step * (shares.Length - 1) + 120; i++)
            {
                double now = 10.0 + i / 60.0;
                if (i % step == 0 && i / step < shares.Length)
                {
                    flash.AddDamage(shares[i / step], Threshold, now);
                    strongest.Add(0f);
                }
                strongest[strongest.Count - 1] = Math.Max(strongest[strongest.Count - 1], flash.Update(now));
            }
            return strongest;
        }

        [Fact]
        public void Flash_DamageFromTheThresholdOn_IsShownInProportion()
        {
            Assert.Equal(0f, Hit(1.0, 0.09)[0]);
            Assert.Equal(GHHealthEffects.GetDamageStrength(0.1), Hit(1.0, 0.1)[0], 3);
            Assert.Equal(GHHealthEffects.GetDamageStrength(0.2), Hit(1.0, 0.2)[0], 3);
            Assert.Equal(1f, Hit(1.0, 0.8)[0], 3);
        }

        [Fact]
        public void Flash_QuickSmallHits_AddUp()
        {
            List<float> scratches = Hit(0.1, Enumerable.Repeat(0.01, 20).ToArray());
            Assert.All(scratches.Take(9), v => Assert.Equal(0f, v));
            Assert.Equal(GHHealthEffects.GetDamageStrength(0.1), scratches[9], 3);
            Assert.True(scratches[19] > scratches[9]);
            List<float> bites = Hit(0.2, Enumerable.Repeat(0.05, 10).ToArray());
            Assert.True(bites[9] > 0.9f);
        }

        [Fact]
        public void Flash_SlowHits_DoNotAddUp()
        {
            List<float> hits = Hit(2.0, Enumerable.Repeat(0.1, 5).ToArray());
            Assert.All(hits, v => Assert.Equal(hits[0], v, 3));
        }

        [Fact]
        public void Flash_AScratchAfterAFadedBlow_DoesNotFlash()
        {
            Assert.Equal(0f, Hit(1.5, 0.4, 0.01)[1]);
        }

        [Theory]
        [InlineData(12, 5)]
        [InlineData(50, 5)]
        [InlineData(51, 6)]
        [InlineData(100, 10)]
        [InlineData(4, 4)]
        public void GetDamageThreshold_ATenthOfTheMaximum_AndAtLeastFiveHitPoints(int maximum, int least)
        {
            double threshold = GHHealthEffects.GetDamageThreshold(maximum);
            Assert.True((double)least / maximum >= threshold);
            Assert.True((least - 1.0) / maximum < threshold);
        }

        [Fact]
        public void GetDamageThreshold_UnknownMaximum()
        {
            Assert.Equal(GHHealthEffects.ThresholdShare, GHHealthEffects.GetDamageThreshold(0));
        }

        [Fact]
        public void Flash_WaitingDamage_CountsUntilNoneFollowsForAWhile()
        {
            double soon = GHDamageFlash.WaitSeconds - 0.5, late = GHDamageFlash.WaitSeconds + 0.5;
            List<float> hits = Hit(soon, 0.04, 0.04, 0.04);
            Assert.Equal(0f, hits[0]);
            Assert.Equal(0f, hits[1]);
            Assert.Equal(GHHealthEffects.GetDamageStrength(0.12), hits[2], 3);
            Assert.All(Hit(late, 0.04, 0.04, 0.04, 0.04), v => Assert.Equal(0f, v));
        }

        [Fact]
        public void Flash_DamageThatHasFlashed_DoesNotWaitAgain()
        {
            List<float> hits = Hit(1.5, 0.12, 0.06, 0.06);
            Assert.True(hits[0] > 0f);
            Assert.Equal(0f, hits[1]);
            Assert.Equal(GHHealthEffects.GetDamageStrength(0.12), hits[2], 3);
        }

        [Fact]
        public void Flash_LevelLoss_ShowsWithoutTheThreshold()
        {
            GHDamageFlash flash = new GHDamageFlash();
            flash.AddDamage(0.01, Threshold, 10.0);
            flash.AddLevelLoss(1, 10.0);
            float strongest = 0f;
            int i;
            for (i = 0; i < 30; i++)
                strongest = Math.Max(strongest, flash.Update(10.0 + i / 60.0));
            Assert.Equal(GHHealthEffects.GetLevelLossStrength(1), strongest, 3);
        }

        [Fact]
        public void Flash_LevelLossAndDamage_CombineInEitherOrder()
        {
            GHDamageFlash levelFirst = new GHDamageFlash(), damageFirst = new GHDamageFlash();
            levelFirst.AddLevelLoss(1, 10.0);
            levelFirst.AddDamage(0.2, Threshold, 10.0);
            damageFirst.AddDamage(0.2, Threshold, 10.0);
            damageFirst.AddLevelLoss(1, 10.0);
            int i;
            float strongest = 0f;
            for (i = 0; i < 90; i++)
            {
                float level = levelFirst.Update(10.0 + i / 60.0);
                Assert.Equal(level, damageFirst.Update(10.0 + i / 60.0), 4);
                strongest = Math.Max(strongest, level);
            }
            Assert.True(strongest > GHHealthEffects.GetLevelLossStrength(1) && strongest > GHHealthEffects.GetDamageStrength(0.2) && strongest <= 1f);
        }

        [Fact]
        public void Flash_SeveralLevels_AreStrongerAndMoreViolet()
        {
            GHDamageFlash one = new GHDamageFlash(), two = new GHDamageFlash();
            one.AddLevelLoss(1, 10.0);
            two.AddLevelLoss(1, 10.0);
            two.AddLevelLoss(1, 10.0);
            int i;
            for (i = 0; i <= 12; i++)
            {
                one.Update(10.0 + i / 60.0);
                two.Update(10.0 + i / 60.0);
            }
            Assert.True(two.Tint > one.Tint);
            Assert.True(two.Update(10.21) > one.Update(10.21));
        }

        [Fact]
        public void Flash_LevelLoss_IsTintedFromItsFirstLitFrame_AndTheNextFlashIsNot()
        {
            GHDamageFlash flash = new GHDamageFlash();
            float tint = GHHealthEffects.GetLevelLossTint(1);
            flash.AddLevelLoss(1, 10.0);
            int i, lit = 0;
            for (i = 0; i <= 90; i++)
            {
                if (flash.Update(10.0 + i / 60.0) > 0f)
                {
                    lit++;
                    Assert.Equal(tint, flash.Tint, 3);
                }
            }
            Assert.True(lit > 60);
            flash.AddDamage(0.3, Threshold, 11.6);
            flash.Update(11.6);
            Assert.True(flash.Update(11.65) > 0f);
            Assert.Equal(0f, flash.Tint);
        }

        [Fact]
        public void Flash_LevelLossDuringARedFlash_TintsItBeforeItRisesAgain()
        {
            GHDamageFlash flash = new GHDamageFlash();
            float red = GHHealthEffects.GetDamageStrength(0.2);
            flash.AddDamage(0.2, Threshold, 10.0);
            int i;
            for (i = 0; i <= 42; i++)
            {
                if (i == 12) /* 0.2 s */
                    flash.AddLevelLoss(1, 10.0 + i / 60.0);
                float level = flash.Update(10.0 + i / 60.0);
                if (i == 10)
                    Assert.Equal(0f, flash.Tint);
                if (i == 21) /* 0.15 s after the level loss */
                {
                    Assert.Equal(GHHealthEffects.GetLevelLossTint(1), flash.Tint, 3);
                    Assert.Equal(red, level, 3);
                }
                if (i == 42)
                    Assert.Equal(GHHealthEffects.CombineStrengths(red, GHHealthEffects.GetLevelLossStrength(1)), level, 3);
            }
        }

        [Fact]
        public void Flash_TintNeverFallsDuringAFlash()
        {
            Random random = new Random(3);
            GHDamageFlash flash = new GHDamageFlash();
            float previousLevel = 0f, previousTint = 0f;
            bool tinted = false, plain = false;
            int i;
            for (i = 0; i < 60 * 300; i++)
            {
                double now = 5.0 + i / 60.0;
                if (random.Next(80) == 0)
                {
                    if (random.Next(3) == 0)
                        flash.AddLevelLoss(1, now);
                    else
                        flash.AddDamage(0.3 * random.NextDouble(), Threshold, now);
                }
                float level = flash.Update(now);
                if (level > 0f && previousLevel > 0f)
                    Assert.True(flash.Tint >= previousTint);
                tinted |= level > 0f && flash.Tint > 0.7f;
                plain |= level > 0f && flash.Tint == 0f;
                previousLevel = level;
                previousTint = flash.Tint;
            }
            Assert.True(tinted && plain);
        }

        [Fact]
        public void GetCriticalHealthLevel_RisesAsHitPointsRunOut()
        {
            float previous = 0f;
            int hitPoints;
            for (hitPoints = 100; hitPoints >= 0; hitPoints--)
            {
                float level = GHHealthEffects.GetCriticalHealthLevel(hitPoints, 100);
                Assert.InRange(level, Math.Max(0.5f, previous), 1f);
                previous = level;
            }
            Assert.Equal(1f, previous);
            Assert.Equal(0.5f, GHHealthEffects.GetCriticalHealthLevel(3, 12));
            Assert.Equal(0.5f, GHHealthEffects.GetCriticalHealthLevel(3, 0));
        }

        [Fact]
        public void GetPhases_OnePerDeadlyConditionAndCriticalHealth()
        {
            int all = 0;
            foreach (bl_conditions condition in DeadlyConditions)
            {
                int phases = GHHealthEffects.GetPhases(0f, 1UL << (int)condition, true);
                Assert.True(phases != 0 && (phases & (phases - 1)) == 0);
                Assert.Equal(0, phases & all);
                all |= phases;
            }
            Assert.Equal((1 << GHHealthEffects.PhaseCount) - 1, all | GHHealthEffects.GetPhases(0.5f, 0UL, true));
        }

        [Fact]
        public void GetPhases_OtherConditionsAndTheSetting()
        {
            int i;
            for (i = 0; i < (int)bl_conditions.NUM_BL_CONDITIONS; i++)
            {
                if (!DeadlyConditions.Contains((bl_conditions)i))
                    Assert.Equal(0, GHHealthEffects.GetPhases(0f, 1UL << i, true));
            }
            Assert.Equal(0, GHHealthEffects.GetPhases(0f, ulong.MaxValue, false));
            Assert.Equal(1 << GHHealthEffects.CriticalHealthPhase, GHHealthEffects.GetPhases(0.5f, ulong.MaxValue, false));
        }

        [Fact]
        public void GetPhaseColor_AllDifferent_AndRotChangesOnlyCriticalHealth()
        {
            HashSet<uint> colors = new HashSet<uint>();
            int phase;
            for (phase = 0; phase < GHHealthEffects.PhaseCount; phase++)
            {
                uint color = GHHealthEffects.GetPhaseColor(phase, 0UL);
                Assert.True(colors.Add(color));
                Assert.Equal(phase != GHHealthEffects.CriticalHealthPhase, color == GHHealthEffects.GetPhaseColor(phase, Rot));
            }
            Assert.True(colors.Add(GHHealthEffects.CriticalHealthRotColor));
        }

        /* The glow at 60 FPS from one time to another, for constant dangers */
        private static void Run(GHGlowCycle glow, float low, ulong bits, double from, double to)
        {
            int i;
            int frames = (int)Math.Round((to - from) * 60.0);
            for (i = 0; i <= frames; i++)
                glow.Update(GHHealthEffects.GetPhases(low, bits, true), low, bits, from + i / 60.0);
        }

        /* The highest points of a glow's opacity over a minute, and its range, after it has faded in */
        private static int CountBreaths(float low, ulong bits, out float lowest, out float highest)
        {
            GHGlowCycle glow = new GHGlowCycle();
            Run(glow, low, bits, 10.0, 14.0);
            lowest = float.MaxValue;
            highest = 0f;
            float older = glow.Opacity, old = glow.Opacity;
            int i, breaths = 0;
            for (i = 1; i <= 60 * 60; i++)
            {
                glow.Update(GHHealthEffects.GetPhases(low, bits, true), low, bits, 14.0 + i / 60.0);
                if (old > older && old >= glow.Opacity)
                    breaths++;
                older = old;
                old = glow.Opacity;
                lowest = Math.Min(lowest, old);
                highest = Math.Max(highest, old);
            }
            return breaths;
        }

        [Fact]
        public void Glow_OneDanger_BreathesCalmlyInItsColor()
        {
            float lowest, highest;
            Assert.InRange(CountBreaths(0f, Slime, out lowest, out highest), 16, 17); /* one every 3.6 s, without restarts */
            Assert.Equal(GHHealthEffects.StatusGlowOpacity * (1f - GHGlowCycle.CalmDepth), lowest, 2);
            Assert.Equal(GHHealthEffects.StatusGlowOpacity * (1f + GHGlowCycle.CalmDepth), highest, 2);
            GHGlowCycle glow = new GHGlowCycle();
            Run(glow, 0f, Slime, 10.0, 30.0);
            Assert.Equal(GHHealthEffects.SlimeColor, glow.Color);
            Assert.InRange(glow.BandScale, 1f - GHGlowCycle.CalmDepth - 0.001f, 1f + GHGlowCycle.CalmDepth + 0.001f);
        }

        [Fact]
        public void Glow_CriticalHealth_BreathesFasterAndDeeperNearDeath()
        {
            float calmLow, calmHigh, urgentLow, urgentHigh;
            int calm = CountBreaths(0.5f, 0UL, out calmLow, out calmHigh);
            int urgent = CountBreaths(0.97f, 0UL, out urgentLow, out urgentHigh);
            Assert.True(urgent > calm + 8);
            Assert.True(urgent <= 31); /* half a breath a second */
            Assert.True(urgentHigh / urgentLow > calmHigh / calmLow + 0.1f);
        }

        [Fact]
        public void Glow_TwoDangers_TakeTurnsWithoutJumpsOrGaps()
        {
            GHGlowCycle glow = new GHGlowCycle();
            int phases = GHHealthEffects.GetPhases(0.8f, Slime, true);
            int slimeFrames = 0, lowFrames = 0;
            float previous = 0f;
            int i;
            for (i = 0; i < 60 * 50; i++)
            {
                glow.Update(phases, 0.8f, Slime, 10.0 + i / 60.0);
                Assert.True(Math.Abs(glow.Opacity - previous) <= 0.05f);
                if (i > 30)
                    Assert.True(glow.Opacity > 0.25f);
                previous = glow.Opacity;
                if (glow.Color == GHHealthEffects.SlimeColor)
                    slimeFrames++;
                else if (glow.Color == GHHealthEffects.CriticalHealthColor)
                    lowFrames++;
            }
            /* 2 of every 5 seconds each, the rest are the fades between them */
            Assert.InRange(slimeFrames, 60 * 19, 60 * 21);
            Assert.InRange(lowFrames, 60 * 19, 60 * 21);
        }

        [Fact]
        public void GetSwell_IsSmoothAndClosed()
        {
            Assert.Equal(-1f, GHGlowCycle.GetSwell(0.0), 3);
            Assert.Equal(1f, GHGlowCycle.GetSwell(GHGlowCycle.InhaleShare), 3);
            Assert.Equal(-1f, GHGlowCycle.GetSwell(0.9999), 2);
            int i;
            for (i = 0; i < 1000; i++)
                Assert.InRange(Math.Abs(GHGlowCycle.GetSwell((i + 1) / 1000.0) - GHGlowCycle.GetSwell(i / 1000.0)), 0f, 0.01f);
        }

        [Fact]
        public void Glow_NewDanger_ShowsAtOnce_AndEndedDangerIsSkipped()
        {
            GHGlowCycle glow = new GHGlowCycle();
            Run(glow, 0.8f, Slime, 10.0, 11.0);
            Run(glow, 0.8f, Slime | Stone, 11.0, 11.6);
            Assert.Equal(GHHealthEffects.PetrificationColor, glow.Color);
            Run(glow, 0f, Slime, 11.6, 12.2);
            Assert.Equal(GHHealthEffects.SlimeColor, glow.Color);
            Run(glow, 0f, Slime, 12.2, 20.0);
            Assert.Equal(GHHealthEffects.SlimeColor, glow.Color);
        }

        [Fact]
        public void Glow_NoDangers_FadesOutInItsColor()
        {
            GHGlowCycle glow = new GHGlowCycle();
            Run(glow, 0f, Slime, 10.0, 11.0);
            Run(glow, 0f, 0UL, 11.0, 11.25);
            Assert.Equal(GHHealthEffects.SlimeColor, glow.Color);
            Assert.InRange(glow.Opacity, 0.05f, 0.55f);
            Run(glow, 0f, 0UL, 11.25, 11.6);
            Assert.Equal(0f, glow.Opacity);
        }
    }
}
