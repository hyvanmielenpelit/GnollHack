using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHGamepadLookStick: the conditions that start a look, the look prompt turning a request into steering,
       the request's timeout, busy gaps that keep a steered look, its single end, the left stick's walk exit, and
       Reset; times in milliseconds */
    public class GHGamepadLookStickTests
    {
        private const long Timeout = 1000;

        private static GHGamepadLookStick Make()
        {
            return new GHGamepadLookStick(Timeout);
        }

        private static GHGamepadLookStick MakeSteering()
        {
            GHGamepadLookStick s = Make();
            s.NoteStarted(0);
            s.NoteContext(true, false, 10);
            return s;
        }

        [Fact]
        public void ShouldStart_AllConditions_True()
        {
            Assert.True(Make().ShouldStart(true, false, true, false, true));
        }

        [Fact]
        public void ShouldStart_EachMissingCondition_False()
        {
            GHGamepadLookStick s = Make();
            Assert.False(s.ShouldStart(false, false, true, false, true));
            Assert.False(s.ShouldStart(true, false, false, false, true));
            Assert.False(s.ShouldStart(true, false, true, true, true));
            Assert.False(s.ShouldStart(true, false, true, false, false));
        }

        [Fact]
        public void ShouldStart_WithRightModifierAlsoHeld_False()
        {
            Assert.False(Make().ShouldStart(true, true, true, false, true));
        }

        [Fact]
        public void NoteStarted_IsActiveButNotSteering()
        {
            GHGamepadLookStick s = Make();
            Assert.False(s.IsActive);
            s.NoteStarted(0);
            Assert.True(s.IsActive);
            Assert.False(s.IsSteering);
        }

        [Fact]
        public void Requested_BecomesSteeringWhenPromptAppears()
        {
            GHGamepadLookStick s = Make();
            s.NoteStarted(0);
            Assert.False(s.NoteContext(false, false, 100));
            Assert.False(s.IsSteering);
            Assert.False(s.NoteContext(true, false, 200));
            Assert.True(s.IsSteering);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void Requested_TimesOutToIdle_AndNotBefore()
        {
            GHGamepadLookStick s = Make();
            s.NoteStarted(500);
            Assert.False(s.NoteContext(false, false, 500 + Timeout - 1));
            Assert.True(s.IsActive);
            Assert.False(s.NoteContext(false, false, 500 + Timeout));
            Assert.False(s.IsActive);
            Assert.False(s.IsSteering);
        }

        [Fact]
        public void Steering_SurvivesWhileThePromptStays()
        {
            GHGamepadLookStick s = MakeSteering();
            Assert.False(s.NoteContext(true, false, 5000));
            Assert.False(s.NoteContext(true, false, 50000));
            Assert.True(s.IsSteering);
        }

        [Fact]
        public void LeavingThePrompt_EndsOnceAndLandsInIdle()
        {
            GHGamepadLookStick s = MakeSteering();
            Assert.True(s.NoteContext(false, false, 100));
            Assert.False(s.IsActive);
            Assert.False(s.NoteContext(false, false, 200));
            Assert.False(s.NoteContext(true, false, 300));
            Assert.False(s.IsSteering);
        }

        [Fact]
        public void Steering_SurvivesBusyGapsBetweenKeys()
        {
            GHGamepadLookStick s = MakeSteering();
            Assert.False(s.NoteContext(false, true, 100));
            Assert.True(s.IsSteering);
            Assert.False(s.NoteContext(true, false, 110));
            Assert.False(s.NoteContext(false, true, 5000));
            Assert.True(s.IsSteering);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void Steering_EndsAtTheFirstContextThatIsNeitherLookNorBusy()
        {
            GHGamepadLookStick s = MakeSteering();
            Assert.False(s.NoteContext(false, true, 100));
            Assert.True(s.NoteContext(false, false, 120));
            Assert.False(s.IsActive);
        }

        [Fact]
        public void Requested_TimesOutEvenWhileBusy()
        {
            GHGamepadLookStick s = Make();
            s.NoteStarted(0);
            Assert.False(s.NoteContext(false, true, Timeout - 1));
            Assert.True(s.IsActive);
            Assert.False(s.NoteContext(false, true, Timeout));
            Assert.False(s.IsActive);
        }

        [Fact]
        public void WalkExit_OutsideSteering_ChangesNothing()
        {
            GHGamepadLookStick s = Make();
            s.NoteWalkExitSent();
            Assert.False(s.WalkExitSent);
            s.NoteStarted(0);
            s.NoteWalkExitSent();
            Assert.False(s.WalkExitSent);
            Assert.False(s.IsSteering);
        }

        [Fact]
        public void WalkExit_KeepsSteeringThroughBusyGaps()
        {
            GHGamepadLookStick s = MakeSteering();
            s.NoteWalkExitSent();
            Assert.True(s.WalkExitSent);
            Assert.False(s.NoteContext(false, true, 100));
            Assert.True(s.IsSteering);
            Assert.True(s.WalkExitSent);
        }

        [Fact]
        public void WalkExit_EndReportsItOnce()
        {
            GHGamepadLookStick s = MakeSteering();
            s.NoteWalkExitSent();
            Assert.True(s.NoteContext(false, false, 100));
            Assert.True(s.EndedByWalkExit);
            Assert.False(s.WalkExitSent);
            Assert.False(s.NoteContext(false, false, 200));
        }

        [Fact]
        public void EndWithoutWalkExit_IsNotAWalkExit()
        {
            GHGamepadLookStick s = MakeSteering();
            Assert.True(s.NoteContext(false, false, 100));
            Assert.False(s.EndedByWalkExit);
        }

        [Fact]
        public void NoteStartedAndReset_ClearTheWalkExit()
        {
            GHGamepadLookStick s = MakeSteering();
            s.NoteWalkExitSent();
            s.NoteContext(false, false, 100);
            s.NoteStarted(200);
            Assert.False(s.EndedByWalkExit);
            Assert.False(s.WalkExitSent);

            GHGamepadLookStick r = MakeSteering();
            r.NoteWalkExitSent();
            r.Reset();
            Assert.False(r.WalkExitSent);
            Assert.False(r.EndedByWalkExit);
        }

        [Fact]
        public void ShouldStart_FalseWhileRequestedOrSteering()
        {
            GHGamepadLookStick s = Make();
            s.NoteStarted(0);
            Assert.False(s.ShouldStart(true, false, true, false, true));
            s.NoteContext(true, false, 10);
            Assert.False(s.ShouldStart(true, false, true, false, true));
        }

        [Fact]
        public void Reset_FromEachState_ReturnsToIdle()
        {
            GHGamepadLookStick idle = Make();
            idle.Reset();
            Assert.False(idle.IsActive);

            GHGamepadLookStick requested = Make();
            requested.NoteStarted(0);
            requested.Reset();
            Assert.False(requested.IsActive);
            Assert.False(requested.NoteContext(true, false, 10));
            Assert.False(requested.IsSteering);

            GHGamepadLookStick steering = MakeSteering();
            steering.Reset();
            Assert.False(steering.IsActive);
            Assert.False(steering.NoteContext(false, false, 20));
            Assert.True(steering.ShouldStart(true, false, true, false, true));
        }
    }
}
