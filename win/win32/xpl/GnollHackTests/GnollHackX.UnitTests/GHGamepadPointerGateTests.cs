using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHGamepadPointerGate: a move that waits for a press, presses the canvas keeps, ends or never sees, the
       canvas resolving a press before it is reported, controller presses, and Clear; times in milliseconds */
    public class GHGamepadPointerGateTests
    {
        private const long Hold = 100;
        private const string Move = "move";
        private const string Press = "press";

        private static GHGamepadPointerGate Make()
        {
            return new GHGamepadPointerGate(Hold);
        }

        [Fact]
        public void MoveThenKeptPress_NeverEnds()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            Assert.Null(g.Poll(8));
            Assert.Null(g.NotePress(Press, true));
            Assert.Null(g.ResolvePress(true));
            Assert.Null(g.Poll(9));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void MoveThenEndedPress_EndsOnceByThePress()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            Assert.Null(g.Poll(8));
            Assert.Null(g.NotePress(Press, true));
            Assert.Equal(Press, g.ResolvePress(false));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void MoveAlone_EndsOnceAfterTheHold()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            Assert.Null(g.Poll(Hold - 1));
            Assert.Equal(Move, g.Poll(Hold));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void LaterMove_DoesNotExtendTheHold()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            g.NoteMove("later", 90);
            Assert.Equal(Move, g.Poll(Hold));
        }

        [Fact]
        public void PressTheCanvasMayNotClaim_EndsAtOnceAndDropsTheMove()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            Assert.Equal(Press, g.NotePress(Press, false));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void PressNobodyResolves_EndsAtTheNextPoll()
        {
            GHGamepadPointerGate g = Make();
            Assert.Null(g.NotePress(Press, true));
            Assert.Equal(Press, g.Poll(1));
            Assert.Null(g.Poll(2));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CanvasKeepsBeforeThePressIsReported_NeverEnds(bool canvasMayClaim)
        {
            GHGamepadPointerGate g = Make();
            Assert.Null(g.ResolvePress(true));
            Assert.Null(g.NotePress(Press, canvasMayClaim));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void CanvasEndsBeforeThePressIsReported_EndsWithTheReport()
        {
            GHGamepadPointerGate g = Make();
            Assert.Null(g.ResolvePress(false));
            Assert.Equal(Press, g.NotePress(Press, true));
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void KeepFromAnEarlierFrame_DoesNotProtectALaterPress()
        {
            GHGamepadPointerGate g = Make();
            g.ResolvePress(true);
            Assert.Null(g.Poll(1));
            Assert.Equal(Press, g.NotePress(Press, false));
        }

        [Fact]
        public void EarlyKeep_CoversOnlyOnePress()
        {
            GHGamepadPointerGate g = Make();
            g.ResolvePress(true);
            Assert.Null(g.NotePress(Press, false));
            Assert.Equal(Press, g.NotePress(Press, false));
        }

        [Fact]
        public void ControllerPress_DropsAWaitingMove()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            g.NoteControllerPress();
            Assert.Null(g.Poll(1000));
        }

        [Fact]
        public void ControllerPress_LeavesAWaitingPress()
        {
            GHGamepadPointerGate g = Make();
            g.NotePress(Press, true);
            g.NoteControllerPress();
            Assert.Equal(Press, g.Poll(1));
        }

        [Fact]
        public void MoveAfterAKeptPress_StartsItsOwnHold()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            g.NotePress(Press, true);
            g.ResolvePress(true);
            g.NoteMove("second", 50);
            Assert.Null(g.Poll(149));
            Assert.Equal("second", g.Poll(150));
        }

        [Fact]
        public void Clear_DropsEverything()
        {
            GHGamepadPointerGate g = Make();
            g.NoteMove(Move, 0);
            g.Clear();
            Assert.Null(g.Poll(1000));
            g.NotePress(Press, true);
            g.Clear();
            Assert.Null(g.Poll(1001));
            g.ResolvePress(true);
            g.Clear();
            Assert.Equal(Press, g.NotePress(Press, false));
        }
    }
}
