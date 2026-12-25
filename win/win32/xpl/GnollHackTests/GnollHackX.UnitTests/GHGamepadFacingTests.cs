using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the Facing control style's logic in GHGamepadFacing.cs: the faced direction, a step at a creature, the
       order of the creatures next to the hero, the diagonal lock's condition, sector and arrow fade, a hold button's
       tap, and the held repeat; times in milliseconds */
    public class GHGamepadFacingTests
    {
        private const double AxisDead = 15.0;
        private const double Hysteresis = 8.0;

        /* A unit stick vector at a compass angle, 0 north and clockwise, with +Y down */
        private static void Vector(double degrees, out float x, out float y)
        {
            double radians = degrees * System.Math.PI / 180.0;
            x = (float)System.Math.Sin(radians);
            y = (float)-System.Math.Cos(radians);
        }

        private static int Snap(double degrees, int current)
        {
            float x, y;
            Vector(degrees, out x, out y);
            return GHGamepadFacing.SnapToDiagonal(x, y, current, AxisDead, Hysteresis);
        }

        [Fact]
        public void Facing_StartsSouth()
        {
            GHGamepadFacing f = new GHGamepadFacing();
            Assert.Equal(4, f.Direction);
            Assert.Equal(GHGamepadFacing.InitialDirection, f.Direction);
        }

        [Fact]
        public void Set_ReportsChangesOnly()
        {
            GHGamepadFacing f = new GHGamepadFacing();
            Assert.True(f.Set(2));
            Assert.Equal(2, f.Direction);
            Assert.False(f.Set(2));
            Assert.True(f.Set(7));
            Assert.Equal(7, f.Direction);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(11)]
        [InlineData(100)]
        public void Set_IgnoresInvalidDirections(int direction)
        {
            GHGamepadFacing f = new GHGamepadFacing();
            f.Set(6);
            Assert.False(f.Set(direction));
            Assert.Equal(6, f.Direction);
        }

        [Theory]
        [InlineData(GHGamepadFacing.Self)]
        [InlineData(GHGamepadFacing.Up)]
        [InlineData(GHGamepadFacing.Down)]
        public void Set_AcceptsSelfUpAndDown(int direction)
        {
            GHGamepadFacing f = new GHGamepadFacing();
            Assert.True(f.Set(direction));
            Assert.Equal(direction, f.Direction);
        }

        [Fact]
        public void Reset_FacesSouth()
        {
            GHGamepadFacing f = new GHGamepadFacing();
            f.Set(GHGamepadFacing.Up);
            f.Reset();
            Assert.Equal(4, f.Direction);
        }

        [Theory]
        [InlineData(-1, false)]
        [InlineData(0, true)]
        [InlineData(7, true)]
        [InlineData(8, false)]
        [InlineData(9, false)]
        [InlineData(10, false)]
        [InlineData(11, false)]
        public void IsCompass_OnlyTheEightSectors(int direction, bool compass)
        {
            Assert.Equal(compass, GHGamepadFacing.IsCompass(direction));
        }

        [Fact]
        public void Step_ForwardVisitsEveryDirectionInOrder()
        {
            int[] expected = { 1, 2, 3, 4, 5, 6, 7, GHGamepadFacing.Self, GHGamepadFacing.Up, GHGamepadFacing.Down, 0 };
            int direction = 0;
            int i;
            for (i = 0; i < expected.Length; i++)
            {
                direction = GHGamepadFacing.Step(direction, 1);
                Assert.Equal(expected[i], direction);
            }
        }

        [Fact]
        public void Step_BackwardWrapsAround()
        {
            Assert.Equal(GHGamepadFacing.Down, GHGamepadFacing.Step(0, -1));
            Assert.Equal(7, GHGamepadFacing.Step(GHGamepadFacing.Self, -1));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(GHGamepadFacing.Up)]
        public void Step_AFullTurnReturnsTheSameDirection(int direction)
        {
            Assert.Equal(direction, GHGamepadFacing.Step(direction, GHGamepadFacing.DirectionCount));
            Assert.Equal(direction, GHGamepadFacing.Step(direction, -GHGamepadFacing.DirectionCount));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(11)]
        public void Step_LeavesANonDirectionUnchanged(int direction)
        {
            Assert.Equal(direction, GHGamepadFacing.Step(direction, 1));
        }

        [Theory]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_NONE, 0u, 0u, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PET, 5u, 0u, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE, 5u, 0u, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE, 5u, 5u, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE, 5u, 6u, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_ASK, 5u, 5u, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE, 0u, 0u, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_ATTACK, 5u, 5u, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_REMEMBERED_UNSEEN, 0u, 0u, false)]
        [InlineData((gui_neighbor_kinds)7, 5u, 5u, false)]
        public void Bump_StepGoesAhead(gui_neighbor_kinds kind, uint monsterId, uint stoppedAtId, bool expected)
        {
            Assert.Equal(expected, GHGamepadBump.StepGoesAhead(kind, monsterId, stoppedAtId));
        }

        [Theory]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_NONE, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PET, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_ASK, true)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_ATTACK, false)]
        [InlineData(gui_neighbor_kinds.GUI_NEIGHBOR_REMEMBERED_UNSEEN, false)]
        public void Bump_IsPeaceful(gui_neighbor_kinds kind, bool expected)
        {
            Assert.Equal(expected, GHGamepadBump.IsPeaceful(kind));
        }

        /* The squares N, NE, E, SE, S, SW, W, NW: - none, p a pet, d and a peaceful creatures, H a hostile one and
           I a remembered unseen one, in the order of gui_neighbor_kinds */
        private static byte[] Kinds(string squares)
        {
            byte[] kinds = new byte[8];
            int i;
            for (i = 0; i < 8; i++)
                kinds[i] = (byte)"-pdaHI".IndexOf(squares[i]);
            return kinds;
        }

        [Theory]
        [InlineData("-----I--", false, -1, -1)]
        [InlineData("-----I--", false, 5, -1)]
        [InlineData("d-H-pIHa", false, -1, 2)]
        [InlineData("d-H-pIHa", false, 2, 6)]
        [InlineData("d-H-pIHa", false, 6, 0)]
        [InlineData("d-H-pIHa", false, 0, 4)]
        [InlineData("d-H-pIHa", false, 4, 7)]
        [InlineData("d-H-pIHa", false, 7, 2)]
        [InlineData("d-H-pIHa", false, 1, 2)]
        [InlineData("d-H-pIHa", false, 5, 2)]
        [InlineData("d-H-pIHa", false, 8, 2)]
        [InlineData("d-H-pIHa", true, -1, 0)]
        [InlineData("d-H-pIHa", true, 0, 2)]
        [InlineData("d-H-pIHa", true, 2, 4)]
        [InlineData("d-H-pIHa", true, 7, 0)]
        [InlineData("---H----", false, 3, 3)]
        public void NeighborOrder_Next(string squares, bool cannotTell, int current, int expected)
        {
            Assert.Equal(expected, GHGamepadNeighborOrder.Next(Kinds(squares), cannotTell, current));
        }

        /* Every set of no creature, a hostile one and a pet on the eight squares */
        [Fact]
        public void NeighborOrder_VisitsEachCreatureOnceHostilesFirst()
        {
            int set;
            for (set = 0; set < 6561; set++)
            {
                char[] squares = new char[8];
                int rest = set;
                int i;
                for (i = 0; i < 8; i++)
                {
                    squares[i] = "-Hp"[rest % 3];
                    rest /= 3;
                }
                System.Collections.Generic.List<int> expected = new System.Collections.Generic.List<int>();
                foreach (char kind in "Hp")
                    for (i = 0; i < 8; i++)
                        if (squares[i] == kind)
                            expected.Add(i);

                byte[] kinds = Kinds(new string(squares));
                int sector = GHGamepadNeighborOrder.Next(kinds, false, -1);
                if (expected.Count == 0)
                {
                    Assert.Equal(-1, sector);
                    continue;
                }
                foreach (int expectedSector in expected)
                {
                    Assert.Equal(expectedSector, sector);
                    sector = GHGamepadNeighborOrder.Next(kinds, false, sector);
                }
                Assert.Equal(expected[0], sector);
            }
        }

        [Theory]
        [InlineData(0, false, 0)]
        [InlineData(1, true, 1)]
        [InlineData(2, false, 1)]
        [InlineData(3, true, 1)]
        [InlineData(4, false, 0)]
        [InlineData(5, true, -1)]
        [InlineData(6, false, -1)]
        [InlineData(7, true, -1)]
        public void IsDiagonalAndHorizontalSide_ForEachSector(int sector, bool diagonal, int side)
        {
            Assert.Equal(diagonal, GHGamepadFacing.IsDiagonal(sector));
            Assert.Equal(side, GHGamepadFacing.HorizontalSide(sector));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(GHGamepadFacing.Self)]
        [InlineData(GHGamepadFacing.Up)]
        [InlineData(GHGamepadFacing.Down)]
        public void IsDiagonalAndHorizontalSide_OutsideTheCompass(int sector)
        {
            Assert.False(GHGamepadFacing.IsDiagonal(sector));
            Assert.Equal(0, GHGamepadFacing.HorizontalSide(sector));
        }

        [Theory]
        [InlineData(45.0, 1)]
        [InlineData(135.0, 3)]
        [InlineData(225.0, 5)]
        [InlineData(315.0, 7)]
        public void Snap_EachQuadrant(double degrees, int expected)
        {
            Assert.Equal(expected, Snap(degrees, -1));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(90.0)]
        [InlineData(180.0)]
        [InlineData(270.0)]
        public void Snap_AnAxisIsNoDirection(double degrees)
        {
            Assert.Equal(-1, Snap(degrees, -1));
            /* A cardinal sector held before the lock does not count as held */
            Assert.Equal(-1, Snap(degrees, (int)(degrees / 45.0)));
        }

        [Theory]
        [InlineData(14.0, -1)]
        [InlineData(16.0, 1)]
        [InlineData(74.0, 1)]
        [InlineData(76.0, -1)]
        [InlineData(104.0, -1)]
        [InlineData(106.0, 3)]
        [InlineData(346.0, -1)]
        [InlineData(344.0, 7)]
        public void Snap_DeadBandEdges(double degrees, int expected)
        {
            Assert.Equal(expected, Snap(degrees, -1));
        }

        [Fact]
        public void Snap_ZeroVectorIsNoDirection()
        {
            Assert.Equal(-1, GHGamepadFacing.SnapToDiagonal(0f, 0f, -1, AxisDead, Hysteresis));
            Assert.Equal(-1, GHGamepadFacing.SnapToDiagonal(0f, 0f, 3, AxisDead, Hysteresis));
        }

        [Fact]
        public void Snap_HeldDiagonalSurvivesASmallCrossing()
        {
            /* Northeast held: inside the north axis's dead band, and up to the hysteresis past the axis */
            Assert.Equal(1, Snap(5.0, 1));
            Assert.Equal(1, Snap(355.0, 1));
            Assert.Equal(1, Snap(95.0, 1));
        }

        [Fact]
        public void Snap_HeldDiagonalGivesWayToALargeCrossing()
        {
            /* Past the hysteresis the plain rule applies: first the dead band, then the next quadrant */
            Assert.Equal(-1, Snap(350.0, 1));
            Assert.Equal(7, Snap(330.0, 1));
            Assert.Equal(-1, Snap(100.0, 1));
            Assert.Equal(3, Snap(120.0, 1));
        }

        [Theory]
        [InlineData(GHGamepadControlStyle.Facing, false, false, false)]
        [InlineData(GHGamepadControlStyle.Facing, false, true, true)]
        [InlineData(GHGamepadControlStyle.Facing, true, false, false)]
        [InlineData(GHGamepadControlStyle.Facing, true, true, false)]
        [InlineData(GHGamepadControlStyle.Standard, false, false, false)]
        [InlineData(GHGamepadControlStyle.Standard, false, true, false)]
        [InlineData(GHGamepadControlStyle.Standard, true, false, false)]
        [InlineData(GHGamepadControlStyle.Standard, true, true, false)]
        public void DiagonalLock_IsOnWithR1AloneInTheFacingStyle(GHGamepadControlStyle style, bool left, bool right, bool expected)
        {
            Assert.Equal(expected, GHGamepadFacing.IsDiagonalLockOn(style, left, right));
        }

        [Theory]
        [InlineData(GHGamepadButton.LB, true, false)]   /* X held + L1 faces the next creature */
        [InlineData(GHGamepadButton.L3, true, false)]   /* X held + L3 faces the hero */
        [InlineData(GHGamepadButton.LT, true, true)]
        [InlineData(GHGamepadButton.RT, true, true)]
        [InlineData(GHGamepadButton.L4, true, true)]
        [InlineData(GHGamepadButton.L5, true, true)]
        [InlineData(GHGamepadButton.R4, true, true)]
        [InlineData(GHGamepadButton.R5, true, true)]
        [InlineData(GHGamepadButton.A, false, false)]   /* Wait */
        [InlineData(GHGamepadButton.Y, false, false)]   /* Messages */
        [InlineData(GHGamepadButton.B, false, false)]
        [InlineData(GHGamepadButton.X, false, false)]
        [InlineData(GHGamepadButton.RB, false, false)]  /* diagonal run */
        [InlineData(GHGamepadButton.R3, false, false)]
        [InlineData(GHGamepadButton.View, false, false)]
        [InlineData(GHGamepadButton.Menu, false, false)]
        [InlineData(GHGamepadButton.DPadUp, false, false)]
        public void Dash_IgnoresTheOtherCommandButtons(GHGamepadButton button, bool ignoredAlone, bool ignoredWithTurn)
        {
            Assert.Equal(ignoredAlone, GHGamepadFacing.IsIgnoredWithDash(button, false));
            Assert.Equal(ignoredWithTurn, GHGamepadFacing.IsIgnoredWithDash(button, true));
        }

        [Theory]
        [InlineData(GHGamepadButton.L4)]
        [InlineData(GHGamepadButton.L5)]
        [InlineData(GHGamepadButton.R4)]
        [InlineData(GHGamepadButton.R5)]
        public void Modifiers_IgnoreTheBackGrips(GHGamepadButton grip)
        {
            Assert.False(GHGamepadFacing.IsIgnoredWithModifiers(grip, false, false));
            Assert.True(GHGamepadFacing.IsIgnoredWithModifiers(grip, true, false));
            Assert.True(GHGamepadFacing.IsIgnoredWithModifiers(grip, false, true));
            Assert.True(GHGamepadFacing.IsIgnoredWithModifiers(grip, true, true));
        }

        [Theory]
        [InlineData(GHGamepadButton.LT)]
        [InlineData(GHGamepadButton.RT)]
        public void Modifiers_IgnoreTheTriggersOnlyWithBothShoulders(GHGamepadButton trigger)
        {
            Assert.False(GHGamepadFacing.IsIgnoredWithModifiers(trigger, false, false));
            Assert.False(GHGamepadFacing.IsIgnoredWithModifiers(trigger, true, false));
            Assert.False(GHGamepadFacing.IsIgnoredWithModifiers(trigger, false, true));
            Assert.True(GHGamepadFacing.IsIgnoredWithModifiers(trigger, true, true));
        }

        [Fact]
        public void Modifiers_IgnoreNoOtherButton()
        {
            int b;
            for (b = 0; b < (int)GHGamepadButton.Count; b++)
            {
                GHGamepadButton button = (GHGamepadButton)b;
                bool gripOrTrigger = button == GHGamepadButton.L4 || button == GHGamepadButton.L5
                    || button == GHGamepadButton.R4 || button == GHGamepadButton.R5
                    || button == GHGamepadButton.LT || button == GHGamepadButton.RT;
                if (!gripOrTrigger)
                    Assert.False(GHGamepadFacing.IsIgnoredWithModifiers(button, true, true));
            }
        }

        [Theory]
        [InlineData(0, 1050, 100, 0f)]          /* hidden */
        [InlineData(1000, 1000, 100, 0f)]
        [InlineData(1000, 1050, 100, 0.5f)]
        [InlineData(1000, 1100, 100, 1f)]
        [InlineData(1000, 5000, 100, 1f)]
        [InlineData(1000, 990, 100, 0f)]        /* before the start */
        [InlineData(1000, 1000, 0, 1f)]         /* no fade */
        public void FadeInOpacity_FadesIn(long since, long now, long fade, float expected)
        {
            Assert.Equal(expected, GHGamepadFacing.FadeInOpacity(since, now, fade));
        }

        /* A delay of 100, a fade in of 400 and a fade out of 150, from a press at 1000 */
        private static GHGamepadHoldFade PressedFade()
        {
            GHGamepadHoldFade f = new GHGamepadHoldFade(100, 400, 150);
            Assert.Equal(0f, f.Update(false, 900));
            Assert.Equal(0f, f.Update(true, 1000));
            return f;
        }

        [Theory]
        [InlineData(1050, 0f)]
        [InlineData(1100, 0f)]
        [InlineData(1200, 0.0625f)]
        [InlineData(1300, 0.25f)]
        [InlineData(1500, 1f)]
        [InlineData(9000, 1f)]
        public void HoldFade_FadesInAfterTheDelay(long now, float expected)
        {
            Assert.Equal(expected, PressedFade().Update(true, now), 5);
        }

        [Theory]
        [InlineData(1050, 0f)]          /* a tap inside the delay shows nothing */
        [InlineData(1300, 0.25f)]
        [InlineData(2000, 1f)]
        public void HoldFade_FadesOutFromItsOpacity(long released, float opacity)
        {
            GHGamepadHoldFade f = PressedFade();
            Assert.Equal(opacity, f.Update(false, released), 5);
            Assert.Equal(opacity * 0.5f, f.Update(false, released + 75), 5);
            Assert.Equal(0f, f.Update(false, released + 150), 5);
            Assert.Equal(0f, f.Update(false, released + 5000), 5);
        }

        [Fact]
        public void HoldFade_PressDuringTheFadeOut()
        {
            GHGamepadHoldFade f = PressedFade();
            Assert.Equal(1f, f.Update(false, 2000), 5);
            Assert.Equal(0.8f, f.Update(true, 2030), 5);
            Assert.Equal(0.2f, f.Update(true, 2120), 5);        /* still fading out, inside the new hold's delay */
            Assert.Equal(0.25f, f.Update(true, 2330), 5);
            Assert.Equal(1f, f.Update(true, 2530), 5);
        }

        [Fact]
        public void HoldTap_UnusedHoldIsATap()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            Assert.False(h.IsHeld);
            h.Press();
            Assert.True(h.IsHeld);
            h.Release();
            Assert.False(h.IsHeld);
            Assert.True(h.TakeTap());
        }

        [Fact]
        public void HoldTap_TakeTapIsTrueOnlyOnce()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.Release();
            Assert.True(h.TakeTap());
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_UsedHoldIsNoTap()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.NoteUsed();
            h.Release();
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_CancelledHoldIsNoTap()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.Cancel();
            Assert.False(h.IsHeld);
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_NoTapWithoutRelease()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            Assert.False(h.TakeTap());
            h.Press();
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_NoteUsedWithoutAHoldDoesNothing()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.NoteUsed();
            h.Press();
            h.Release();
            Assert.True(h.TakeTap());
        }

        [Fact]
        public void HoldTap_ReleaseWithoutPressClearsAStaleTap()
        {
            /* A long press gets no short press event, so its tap is never taken; the release of a later press
               that started no hold, as with L1 held, must not find it */
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.Release();
            h.Release();
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_UsedHoldAfterAStaleTapIsNoTap()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.Release();
            h.Press();
            h.NoteUsed();
            h.Release();
            Assert.False(h.TakeTap());
        }

        [Theory]
        [InlineData(0.05, true)]
        [InlineData(0.199, true)]
        [InlineData(0.2, false)]
        [InlineData(0.3, false)]
        public void HoldTap_TimeLimit(double heldSeconds, bool expected)
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.Release();
            Assert.Equal(expected, h.TakeTap(heldSeconds, 200));
            /* Taken or dropped, it is gone */
            Assert.False(h.TakeTap());
        }

        [Fact]
        public void HoldTap_UsedHoldIsNoTapHoweverShort()
        {
            GHGamepadHoldTap h = new GHGamepadHoldTap();
            h.Press();
            h.NoteUsed();
            h.Release();
            Assert.False(h.TakeTap(0.05, 200));
        }

        [Fact]
        public void HoldRepeat_FirstDelayThenInterval()
        {
            GHGamepadHoldRepeat r = new GHGamepadHoldRepeat(220, 90);
            Assert.False(r.IsActive);
            Assert.False(r.IsDue(10000));
            r.Start(1000);
            Assert.True(r.IsActive);
            Assert.False(r.IsDue(1219));
            Assert.True(r.IsDue(1220));
            r.NoteSent(1220);
            Assert.False(r.IsDue(1309));
            Assert.True(r.IsDue(1310));
        }

        [Fact]
        public void HoldRepeat_StopEndsIt()
        {
            GHGamepadHoldRepeat r = new GHGamepadHoldRepeat(220, 90);
            r.Start(0);
            r.Stop();
            Assert.False(r.IsActive);
            Assert.False(r.IsDue(10000));
        }

        [Theory]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_GENERAL, -1)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_CLOSE_DISPLAY, -1)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_NEARBY, GHGamepadFacing.ContextSectorNearby)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_DIRECTIONAL_N, 0)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_DIRECTIONAL_E, 2)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_DIRECTIONAL_NW, 7)]
        [InlineData(context_menu_styles.CONTEXT_MENU_STYLE_DIRECTIONAL_NW + 1, -1)]
        public void ContextMenu_SectorOfStyle(context_menu_styles style, int expected)
        {
            Assert.Equal(expected, GHGamepadFacing.GetContextMenuSector((int)style));
        }

        /* A button for no direction is always offered; one for a square only while that square is faced; one that finds
           its own target only with no facing */
        [Theory]
        [InlineData(-1, -1, true)]
        [InlineData(-1, 3, true)]
        [InlineData(3, 3, true)]
        [InlineData(3, 4, false)]
        [InlineData(0, -1, false)]
        [InlineData(0, GHGamepadFacing.Self, false)]
        [InlineData(GHGamepadFacing.ContextSectorNearby, -1, true)]
        [InlineData(GHGamepadFacing.ContextSectorNearby, 3, false)]
        [InlineData(GHGamepadFacing.ContextSectorNearby, GHGamepadFacing.Self, false)]
        public void ContextMenu_OfferedByFacing(int buttonSector, int facedDirection, bool expected)
        {
            Assert.Equal(expected, GHGamepadFacing.IsContextButtonOffered(buttonSector, facedDirection));
        }
    }
}
