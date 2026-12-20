using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHGamepadDPad's bits and sectors, and GHGamepadDirectionRadialPad: the D-pad highlights its compass
       direction or the diagonal of two held directions, opposite directions do nothing, R1 pressed in the radial
       turns Up and Down into the center Upwards and Downwards and Left and Right into repeating steps, L1 selects the
       center Self, Y answers self, a reset forgets a held R1, other buttons and event kinds are not taken, and the
       rotation follows the Facing style's order. */
    public class GHGamepadDPadTests
    {
        private const GHGamepadButtonEventKind P = GHGamepadButtonEventKind.Pressed;
        private const GHGamepadButtonEventKind R = GHGamepadButtonEventKind.Repeat;

        [Fact]
        public void GetSector_SinglesDiagonalsAndOpposites()
        {
            Assert.Equal(0, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit));
            Assert.Equal(2, GHGamepadDPad.GetSector(GHGamepadDPad.RightBit));
            Assert.Equal(4, GHGamepadDPad.GetSector(GHGamepadDPad.DownBit));
            Assert.Equal(6, GHGamepadDPad.GetSector(GHGamepadDPad.LeftBit));
            Assert.Equal(1, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit | GHGamepadDPad.RightBit));
            Assert.Equal(3, GHGamepadDPad.GetSector(GHGamepadDPad.DownBit | GHGamepadDPad.RightBit));
            Assert.Equal(5, GHGamepadDPad.GetSector(GHGamepadDPad.DownBit | GHGamepadDPad.LeftBit));
            Assert.Equal(7, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit | GHGamepadDPad.LeftBit));
            Assert.Equal(-1, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit | GHGamepadDPad.DownBit));
            Assert.Equal(-1, GHGamepadDPad.GetSector(GHGamepadDPad.LeftBit | GHGamepadDPad.RightBit));
            Assert.Equal(2, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit | GHGamepadDPad.DownBit | GHGamepadDPad.RightBit));
            Assert.Equal(-1, GHGamepadDPad.GetSector(GHGamepadDPad.UpBit | GHGamepadDPad.DownBit | GHGamepadDPad.LeftBit | GHGamepadDPad.RightBit));
            Assert.Equal(-1, GHGamepadDPad.GetSector(0));
        }

        [Fact]
        public void GetBit_DPadOnly()
        {
            Assert.Equal(1, GHGamepadDPad.GetBit(GHGamepadButton.DPadUp));
            Assert.Equal(2, GHGamepadDPad.GetBit(GHGamepadButton.DPadDown));
            Assert.Equal(4, GHGamepadDPad.GetBit(GHGamepadButton.DPadLeft));
            Assert.Equal(8, GHGamepadDPad.GetBit(GHGamepadButton.DPadRight));
            Assert.Equal(0, GHGamepadDPad.GetBit(GHGamepadButton.A));
            Assert.Equal(0, GHGamepadDPad.GetBit(GHGamepadButton.RB));
            Assert.Equal(0, GHGamepadDPad.GetBit(GHGamepadButton.LeftStickUp));
        }

        [Fact]
        public void DPad_HighlightsItsCompassDirection()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            GHGamepadButton[] buttons = { GHGamepadButton.DPadUp, GHGamepadButton.DPadRight, GHGamepadButton.DPadDown, GHGamepadButton.DPadLeft };
            int[] sectors = { 0, 2, 4, 6 };
            int i;
            for (i = 0; i < buttons.Length; i++)
            {
                Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(buttons[i], P));
                Assert.Equal(sectors[i], pad.Sector);
                pad.NoteReleased(buttons[i]);
            }
        }

        [Fact]
        public void TwoDPadDirections_HighlightTheirDiagonal()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.DPadUp, P);
            Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(GHGamepadButton.DPadRight, P));
            Assert.Equal(1, pad.Sector);
            pad.NoteReleased(GHGamepadButton.DPadUp);
            pad.NoteReleased(GHGamepadButton.DPadRight);
            pad.Handle(GHGamepadButton.DPadDown, P);
            pad.Handle(GHGamepadButton.DPadLeft, P);
            Assert.Equal(5, pad.Sector);
        }

        [Fact]
        public void DiagonalRelease_LeavesTheHighlight()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.DPadUp, P);
            pad.Handle(GHGamepadButton.DPadRight, P);
            Assert.Equal(1, pad.Sector);
            pad.NoteReleased(GHGamepadButton.DPadUp);
            Assert.Equal(1, pad.Sector);
            pad.NoteReleased(GHGamepadButton.DPadRight);
            pad.Handle(GHGamepadButton.DPadLeft, P);
            Assert.Equal(6, pad.Sector);
        }

        [Fact]
        public void OppositeDirections_DoNothing()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.DPadUp, P);
            Assert.Equal(0, pad.Sector);
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.DPadDown, P));
            Assert.Equal(0, pad.Sector);
            Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(GHGamepadButton.DPadRight, P));
            Assert.Equal(2, pad.Sector);
        }

        [Fact]
        public void DPadRepeat_IsSwallowed()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.DPadUp, P);
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.DPadUp, R));
            Assert.Equal(0, pad.Sector);
        }

        [Fact]
        public void ShoulderPressedInRadial_SelectsUpAndDown()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.RB, P));
            Assert.Equal(GHGamepadDirectionRadialAction.SelectUp, pad.Handle(GHGamepadButton.DPadUp, P));
            Assert.Equal(GHGamepadDirectionRadialAction.SelectDown, pad.Handle(GHGamepadButton.DPadDown, P));
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.DPadUp, R));
        }

        [Fact]
        public void L1_SelectsSelfWithOrWithoutShoulder()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            Assert.Equal(GHGamepadDirectionRadialAction.SelectSelf, pad.Handle(GHGamepadButton.LB, P));
            pad.Handle(GHGamepadButton.RB, P);
            Assert.Equal(GHGamepadDirectionRadialAction.SelectSelf, pad.Handle(GHGamepadButton.LB, P));
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.LB, R));
        }

        [Fact]
        public void GetRotatedPosition_FollowsTheFacingOrder()
        {
            Assert.Equal(2, GHGamepadDirectionRadialPad.GetRotatedPosition(-1, 1));
            Assert.Equal(6, GHGamepadDirectionRadialPad.GetRotatedPosition(-1, -1));
            Assert.Equal(GHGamepadFacing.Self, GHGamepadDirectionRadialPad.GetRotatedPosition(7, 1));
            Assert.Equal(GHGamepadFacing.Up, GHGamepadDirectionRadialPad.GetRotatedPosition(GHGamepadFacing.Self, 1));
            Assert.Equal(GHGamepadFacing.Down, GHGamepadDirectionRadialPad.GetRotatedPosition(GHGamepadFacing.Up, 1));
            Assert.Equal(0, GHGamepadDirectionRadialPad.GetRotatedPosition(GHGamepadFacing.Down, 1));
            Assert.Equal(GHGamepadFacing.Down, GHGamepadDirectionRadialPad.GetRotatedPosition(0, -1));
            Assert.Equal(7, GHGamepadDirectionRadialPad.GetRotatedPosition(GHGamepadFacing.Self, -1));
            Assert.Equal(5, GHGamepadDirectionRadialPad.GetRotatedPosition(2, 3));
        }

        [Fact]
        public void ShoulderAndLeftRight_StepAndRepeat()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.RB, P);
            Assert.Equal(GHGamepadDirectionRadialAction.StepCounterClockwise, pad.Handle(GHGamepadButton.DPadLeft, P));
            Assert.Equal(GHGamepadDirectionRadialAction.StepCounterClockwise, pad.Handle(GHGamepadButton.DPadLeft, R));
            Assert.Equal(GHGamepadDirectionRadialAction.StepClockwise, pad.Handle(GHGamepadButton.DPadRight, P));
            Assert.Equal(GHGamepadDirectionRadialAction.StepClockwise, pad.Handle(GHGamepadButton.DPadRight, R));
        }

        [Fact]
        public void DPadUnderShoulder_DoesNotJoinTheHeldSet()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.RB, P);
            pad.Handle(GHGamepadButton.DPadLeft, P);
            pad.NoteReleased(GHGamepadButton.RB);
            Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(GHGamepadButton.DPadUp, P));
            Assert.Equal(0, pad.Sector);
        }

        [Fact]
        public void HeldLeft_StepsOnRepeatOnceShoulderIsDown()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.DPadLeft, P);
            Assert.Equal(6, pad.Sector);
            pad.Handle(GHGamepadButton.RB, P);
            Assert.Equal(GHGamepadDirectionRadialAction.StepCounterClockwise, pad.Handle(GHGamepadButton.DPadLeft, R));
        }

        [Fact]
        public void ShoulderRelease_EndsTheModifier()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.RB, P);
            pad.NoteReleased(GHGamepadButton.RB);
            Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(GHGamepadButton.DPadUp, P));
            Assert.Equal(0, pad.Sector);
        }

        [Fact]
        public void ResetAtOpen_ForgetsAHeldShoulder()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            pad.Handle(GHGamepadButton.RB, P);
            pad.Reset();
            Assert.False(pad.ShoulderHeld);
            Assert.Equal(GHGamepadDirectionRadialAction.Highlight, pad.Handle(GHGamepadButton.DPadUp, P));
        }

        [Fact]
        public void Y_AnswersSelfOnPressOnly()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            Assert.Equal(GHGamepadDirectionRadialAction.AnswerSelf, pad.Handle(GHGamepadButton.Y, P));
            Assert.Equal(GHGamepadDirectionRadialAction.Swallow, pad.Handle(GHGamepadButton.Y, R));
        }

        [Fact]
        public void OtherButtonsAndKinds_AreNotTaken()
        {
            GHGamepadDirectionRadialPad pad = new GHGamepadDirectionRadialPad();
            GHGamepadButton[] others = { GHGamepadButton.A, GHGamepadButton.B, GHGamepadButton.X,
                GHGamepadButton.LT, GHGamepadButton.RT, GHGamepadButton.L3, GHGamepadButton.Menu };
            foreach (GHGamepadButton button in others)
                Assert.Equal(GHGamepadDirectionRadialAction.None, pad.Handle(button, P));
            GHGamepadButtonEventKind[] kinds = { GHGamepadButtonEventKind.Released, GHGamepadButtonEventKind.ShortPressed,
                GHGamepadButtonEventKind.LongPressed };
            foreach (GHGamepadButtonEventKind kind in kinds)
            {
                Assert.Equal(GHGamepadDirectionRadialAction.None, pad.Handle(GHGamepadButton.DPadUp, kind));
                Assert.Equal(GHGamepadDirectionRadialAction.None, pad.Handle(GHGamepadButton.RB, kind));
                Assert.Equal(GHGamepadDirectionRadialAction.None, pad.Handle(GHGamepadButton.LB, kind));
            }
            Assert.Equal(-1, pad.Sector);
            Assert.False(pad.ShoulderHeld);
        }
    }
}
