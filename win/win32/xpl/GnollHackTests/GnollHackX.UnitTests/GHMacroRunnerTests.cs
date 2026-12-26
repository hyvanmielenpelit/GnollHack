using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHMacroRunner: what each step does at each kind of read, the exact codes in the movement schemes, every
       reason to stop, and stops reported before, during and after the last step */
    public class GHMacroRunnerTests
    {
        private const GHKeyContextKind Play = GHKeyContextKind.Play;
        private const GHKeyContextKind Direction = GHKeyContextKind.Direction;
        private const int Count = -100 - GHKeyBindingCatalog.NhkfCount2;
        private const int West = -4;

        private static readonly GHKeyIdentity F5 = KeyBindingTestData.F(5);

        /* The bytes and special keys of the engine's default table for a scheme */
        private sealed class TableLookups : IGHKeyResolveLookups
        {
            private readonly GHEngineKeyTable _table;

            public TableLookups(GHMovementScheme scheme)
            {
                _table = KeyBindingTestData.Catalog.CreateDefaultTable(scheme);
            }

            public int GetUsableCommandByte(string commandName)
            {
                return _table.UsableByte(commandName);
            }

            public int GetSpecialKeyNhkf(string specialKeyName)
            {
                return KeyBindingTestData.Catalog.GetSpecialKeyNhkf(specialKeyName);
            }

            public bool IsClickOrTravelByte(int b)
            {
                return false;
            }
        }

        /* A game that reads keys in a scheme and the runner that answers it */
        private sealed class Game
        {
            public readonly GHMacroRunner Runner = new GHMacroRunner();
            public int Code;
            public string Reason;
            private readonly byte[] _state;
            private readonly IGHKeyResolveLookups _lookups;

            public Game(GHMovementScheme scheme)
            {
                _state = StateOf(scheme);
                _lookups = new TableLookups(scheme);
            }

            /* Next(), checked against Peek() before it */
            public GHMacroFeed Read(GHKeyContextKind context)
            {
                GHMacroFeed peek = Runner.Peek(context);
                GHMacroFeed feed = Runner.Next(context, _state, _lookups, out Code, out Reason);
                Assert.Equal(peek, feed);
                Assert.Equal(feed == GHMacroFeed.Code, Code != 0);
                return feed;
            }

            /* The codes given to reads in the context until the runner gives none or the step ends */
            public int[] ReadStep(GHKeyContextKind context)
            {
                List<int> codes = new List<int>();
                do
                {
                    Assert.Equal(GHMacroFeed.Code, Read(context));
                    codes.Add(Code);
                }
                while (Runner.IsMidStep);
                return codes.ToArray();
            }
        }

        private static byte[] StateOf(GHMovementScheme s)
        {
            byte[] state = new byte[24];
            state[1] = (byte)((s.NumPad ? 1 : 0) | (s.GnhLayout ? 2 : 0) | (s.PcHackCompat ? 4 : 0) | (s.PhoneLayout ? 8 : 0)
                | (s.SwapYz ? 16 : 0));
            int i;
            for (i = 0; i < 10; i++)
                state[2 + i] = (byte)s.GetDirchar(i);
            for (i = 0; i < 8; i++)
                state[12 + i] = (byte)s.GetAlphadirchar(i);
            return state;
        }

        private static GHMovementScheme GnollHackKeys
        {
            get { return GHMovementScheme.FromNumberPadOption(-2); }
        }

        private static GHMacroStep Do(string target, int count = 1)
        {
            return MacroTestData.Do(target, count);
        }

        private static GHMacroStep Dir(GHMacroDirection direction)
        {
            return MacroTestData.Dir(direction);
        }

        private static Game Start(GHMovementScheme scheme, string name, params GHMacroStep[] steps)
        {
            return Start(scheme, MacroTestData.Make("01234567", name, steps));
        }

        private static Game Start(GHMovementScheme scheme, GHMacro macro)
        {
            Game game = new Game(scheme);
            game.Runner.Start(macro, F5);
            return game;
        }

        private static int ByteOf(string command)
        {
            int b = new TableLookups(GHMovementSchemes.NumberPad).GetUsableCommandByte(command);
            Assert.NotEqual(0, b);
            return b;
        }

        /* ---------- Where a macro runs ---------- */

        [Fact]
        public void NoMacro_GivesNone()
        {
            Game game = new Game(GHMovementSchemes.NumberPad);
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
            Assert.Null(game.Reason);
            game.Runner.StopByInterruption();
            game.Runner.StopByHitPointLoss();
            game.Runner.StopByPlayer();
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
            Assert.False(game.Runner.IsActive);
            game.Runner.Start(null, F5);
            Assert.False(game.Runner.IsActive);
        }

        [Theory]
        [InlineData(GHKeyContextKind.None)]
        [InlineData(GHKeyContextKind.Location)]
        [InlineData(GHKeyContextKind.Direction)]
        public void ACommandWaitsForAnythingButACommandRead(GHKeyContextKind context)
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Two", Do("kick"), Do("search"));
            Assert.Equal(GHMacroFeed.WaitForPlayer, game.Read(context));
            Assert.Equal(GHMacroFeed.Code, game.Read(Play));
            Assert.Equal(ByteOf("kick"), game.Code);
            Assert.Equal(GHMacroFeed.WaitForPlayer, game.Read(context));
            Assert.Equal(GHMacroFeed.WaitForPlayer, game.Read(context));
            Assert.True(game.Runner.IsActive);
            Assert.Equal(GHMacroFeed.Code, game.Read(Play));
            Assert.Equal('s', game.Code);
            Assert.False(game.Runner.IsActive);
        }

        [Fact]
        public void ACountedCommandIsRepeatedWithItsDirection()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Kicks", Do("kick", 3), Dir(GHMacroDirection.W), Do("search", 20));
            int i;
            for (i = 0; i < 3; i++)
            {
                Assert.Equal(new int[] { ByteOf("kick") }, game.ReadStep(Play));
                Assert.Equal(new int[] { West }, game.ReadStep(Direction));
            }
            Assert.Equal(new int[] { Count, -12, -10, 's' }, game.ReadStep(Play));
            Assert.False(game.Runner.IsActive);
        }

        [Fact]
        public void ACountedCommandWithADirectionStopsBetweenRepeats()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Kicks", Do("kick", 3), Dir(GHMacroDirection.W));
            game.ReadStep(Play);
            game.ReadStep(Direction);
            Assert.True(game.Runner.IsActive);
            game.Runner.StopByInterruption();
            Assert.Equal(GHMacroFeed.Stopped, game.Read(Play));
            Assert.Equal("Macro \"Kicks\" stopped: you were interrupted.", game.Reason);
            Assert.False(game.Runner.IsActive);

            /* The second kick is refused, so the game reads a command instead of a direction */
            game = Start(GHMovementSchemes.NumberPad, "Kicks", Do("kick", 3), Dir(GHMacroDirection.W));
            game.ReadStep(Play);
            game.ReadStep(Direction);
            game.ReadStep(Play);
            Assert.Equal(GHMacroFeed.Stopped, game.Read(Play));
            Assert.False(game.Runner.IsActive);
        }

        [Fact]
        public void ACountedPrefixIsSentOnceWithTheCount()
        {
            Game game = Start(GnollHackKeys, "Fight", Do("fight", 3), Dir(GHMacroDirection.W), Do("search"));
            int[] codes = game.ReadStep(Play);
            Assert.Equal(4, codes.Length);
            Assert.Equal(Count, codes[0]);
            Assert.Equal(-13, codes[1]);
            Assert.Equal(West, codes[3]);
            Assert.Equal(new int[] { 's' }, game.ReadStep(Play));
            Assert.False(game.Runner.IsActive);
        }

        [Fact]
        public void ADirectionAnswersADirectionRead()
        {
            Game game = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            Assert.Equal(new int[] { ByteOf("kick") }, game.ReadStep(Play));
            Assert.Equal(GHMacroFeed.WaitForPlayer, game.Read(GHKeyContextKind.None));
            Assert.Equal(GHMacroFeed.WaitForPlayer, game.Read(GHKeyContextKind.Location));
            Assert.Equal(new int[] { West }, game.ReadStep(Direction));
            Assert.False(game.Runner.IsActive);
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
        }

        [Fact]
        public void ADirectionAtACommandReadStopsTheMacro()
        {
            Game game = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            game.ReadStep(Play);
            Assert.Equal(GHMacroFeed.Stopped, game.Read(Play));
            Assert.Equal("Macro \"Kick west\" stopped: the game did not ask for a direction.", game.Reason);
            Assert.False(game.Runner.IsActive);
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
        }

        [Fact]
        public void Peek_ChangesNothing()
        {
            Game game = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            Assert.Equal(GHMacroFeed.Code, game.Runner.Peek(Play));
            Assert.Equal(GHMacroFeed.Code, game.Runner.Peek(Play));
            Assert.False(game.Runner.IsMidStep);
            Assert.Equal(new int[] { ByteOf("kick") }, game.ReadStep(Play));
            Assert.Equal(GHMacroFeed.Stopped, game.Runner.Peek(Play));
            Assert.True(game.Runner.IsActive);
            Assert.Equal(new int[] { West }, game.ReadStep(Direction));
        }

        /* ---------- Codes ---------- */

        [Fact]
        public void Rest_ExactCodes()
        {
            GHMacro rest = GHMacroSet.BuiltInOnly.Find("rest");
            Assert.Equal(new int[] { -127, -12, -10, -10, '.' }, Start(GnollHackKeys, rest).ReadStep(Play));
            Assert.Equal(new int[] { -127, -12, -10, -10, '.' }, Start(GHMovementSchemes.NumberPad, rest).ReadStep(Play));
            Assert.Equal(new int[] { -12, -10, -10, '.' }, Start(GHMovementSchemes.ViKeys, rest).ReadStep(Play));
        }

        [Fact]
        public void Search20_ExactCodes()
        {
            GHMacro search = GHMacroSet.BuiltInOnly.Find("search20");
            Assert.Equal(new int[] { -127, -12, -10, 's' }, Start(GnollHackKeys, search).ReadStep(Play));
            Assert.Equal(new int[] { -127, -12, -10, 's' }, Start(GHMovementSchemes.NumberPad, search).ReadStep(Play));
            Assert.Equal(new int[] { -12, -10, 's' }, Start(GHMovementSchemes.ViKeys, search).ReadStep(Play));
        }

        [Fact]
        public void APrefixAndItsDirectionAreOneStep()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Fight west", Do("fight"), Dir(GHMacroDirection.W), Do("search"));
            Assert.Equal(GHMacroFeed.Code, game.Read(Play));
            Assert.Equal(-100 - GHKeyBindingCatalog.NhkfFight, game.Code);
            Assert.True(game.Runner.IsMidStep);
            Assert.Equal(GHMacroFeed.Code, game.Read(Play));
            Assert.Equal(West, game.Code);
            Assert.False(game.Runner.IsMidStep);
            Assert.Equal(new int[] { 's' }, game.ReadStep(Play));
            Assert.False(game.Runner.IsActive);

            Game counted = Start(GHMovementSchemes.ViKeys, "Fight west", Do("fight", 3), Dir(GHMacroDirection.W));
            Assert.Equal(new int[] { -13, -100 - GHKeyBindingCatalog.NhkfFight, West }, counted.ReadStep(Play));

            Game last = Start(GHMovementSchemes.NumberPad, "Fight", Do("fight"));
            Assert.Equal(new int[] { -100 - GHKeyBindingCatalog.NhkfFight }, last.ReadStep(Play));
            Assert.False(last.Runner.IsActive);
        }

        [Fact]
        public void Movements_SendTheResolversCodes()
        {
            Assert.Equal(new int[] { West }, Start(GHMovementSchemes.NumberPad, "M", Do("move.w")).ReadStep(Play));
            Assert.Equal(new int[] { KeyBindingTestData.M('4') },
                Start(GHMovementSchemes.NumberPad, "M", Do("move.w.far")).ReadStep(Play));
            Assert.Equal(new int[] { 'H' }, Start(GHMovementSchemes.ViKeys, "M", Do("move.w.far")).ReadStep(Play));
            Assert.Equal(new int[] { GHKeyMapDefaults.RunPrefixCode, West },
                Start(GHMovementSchemes.NumberPad, "M", Do("move.w.run")).ReadStep(Play));
            Assert.Equal(new int[] { '<' }, Start(GHMovementSchemes.NumberPad, "M", Do("move.up")).ReadStep(Play));
            Assert.Equal(new int[] { Count, -13, KeyBindingTestData.M('4') },
                Start(GHMovementSchemes.NumberPad, "M", Do("move.w.far", 3)).ReadStep(Play));
        }

        /* A number pad direction after a count would be one more digit of it, so each move is a step */
        [Fact]
        public void CountedSteps_AreSentOneByOneWhenTheDirectionKeyIsADigit()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Walk", Do("move.w", 3), Do("search"));
            int i;
            for (i = 0; i < 3; i++)
            {
                Assert.Equal(GHMacroFeed.Code, game.Read(Play));
                Assert.Equal(West, game.Code);
                Assert.False(game.Runner.IsMidStep);
            }
            Assert.Equal(new int[] { 's' }, game.ReadStep(Play));

            Assert.Equal(new int[] { -13, West }, Start(GHMovementSchemes.ViKeys, "Walk", Do("move.w", 3)).ReadStep(Play));

            Game stopped = Start(GHMovementSchemes.NumberPad, "Walk", Do("move.w", 3));
            stopped.ReadStep(Play);
            stopped.Runner.StopByInterruption();
            Assert.Equal(GHMacroFeed.Stopped, stopped.Read(Play));

            /* The GnollHack keys move west with 4 and north-west with y */
            Assert.Equal(new int[] { West }, Start(GnollHackKeys, "Walk", Do("move.w", 3)).ReadStep(Play));
            Assert.Equal(new int[] { Count, -13, -7 }, Start(GnollHackKeys, "Walk", Do("move.nw", 3)).ReadStep(Play));
        }

        [Fact]
        public void Directions_ExactCodes()
        {
            int[] expected = { -4, -7, -8, -9, -6, -3, -2, -1, '<', '>', -100 - 23 };
            foreach (GHMacroDirection d in Enum.GetValues(typeof(GHMacroDirection)))
            {
                Game game = Start(GHMovementSchemes.NumberPad, "Kick", Do("kick"), Dir(d));
                game.ReadStep(Play);
                Assert.Equal(new int[] { expected[(int)d] }, game.ReadStep(Direction));
            }
        }

        [Fact]
        public void LongSteps_InEveryPosition()
        {
            int kick = ByteOf("kick");
            int[] rest = { -127, -12, -10, -10, '.' };

            Game first = Start(GHMovementSchemes.NumberPad, "First", Do("wait", 200), Do("kick"), Dir(GHMacroDirection.W));
            Assert.Equal(rest, first.ReadStep(Play));
            Assert.Equal(new int[] { kick }, first.ReadStep(Play));
            Assert.Equal(new int[] { West }, first.ReadStep(Direction));
            Assert.False(first.Runner.IsActive);

            Game middle = Start(GHMovementSchemes.NumberPad, "Middle", Do("search"), Do("wait", 200), Do("kick"));
            Assert.Equal(new int[] { 's' }, middle.ReadStep(Play));
            Assert.Equal(rest, middle.ReadStep(Play));
            Assert.Equal(new int[] { kick }, middle.ReadStep(Play));
            Assert.False(middle.Runner.IsActive);

            Game last = Start(GHMovementSchemes.NumberPad, "Last", Do("kick"), Dir(GHMacroDirection.W), Do("wait", 200));
            Assert.Equal(new int[] { kick }, last.ReadStep(Play));
            Assert.Equal(new int[] { West }, last.ReadStep(Direction));
            Assert.Equal(rest, last.ReadStep(Play));
            Assert.False(last.Runner.IsActive);
        }

        /* ---------- Stops ---------- */

        [Fact]
        public void ACommandWithoutAKeyStopsBeforeAnythingIsSent()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Map", Do("search"), Do("terrain"));
            Assert.Equal(GHMacroFeed.Code, game.Runner.Peek(Play));
            byte[] state = StateOf(GHMovementSchemes.NumberPad);
            Assert.Equal(GHMacroFeed.Stopped, game.Runner.Next(Play, state, new TableLookups(GHMovementSchemes.NumberPad),
                out game.Code, out game.Reason));
            Assert.Equal(0, game.Code);
            Assert.Equal("Macro \"Map\" stopped: Show terrain has no key in this game.", game.Reason);
            Assert.False(game.Runner.IsActive);

            Game unknown = Start(GHMovementSchemes.NumberPad, "New", Do("frobnicate"));
            Assert.Equal(GHMacroFeed.Stopped, unknown.Runner.Next(Play, state, null, out unknown.Code, out unknown.Reason));
            Assert.Equal("Macro \"New\" stopped: frobnicate has no key in this game.", unknown.Reason);
        }

        [Fact]
        public void AnotherReadInTheMiddleOfAStepStopsTheMacro()
        {
            foreach (GHKeyContextKind context in new GHKeyContextKind[] { GHKeyContextKind.None, GHKeyContextKind.Location, Direction })
            {
                Game game = Start(GHMovementSchemes.NumberPad, "Rest twice", Do("wait", 200), Do("wait"));
                Assert.Equal(GHMacroFeed.Code, game.Read(Play));
                Assert.True(game.Runner.IsMidStep);
                Assert.Equal(GHMacroFeed.Stopped, game.Read(context));
                Assert.StartsWith("Macro \"Rest twice\" stopped: ", game.Reason);
                Assert.False(game.Runner.IsActive);
            }
        }

        [Fact]
        public void InterruptionBeforeAndBetweenSteps()
        {
            Game before = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            before.Runner.StopByInterruption();
            Assert.True(before.Runner.IsActive);
            Assert.Equal(GHMacroFeed.Stopped, before.Read(Play));
            Assert.Equal("Macro \"Kick west\" stopped: you were interrupted.", before.Reason);
            Assert.False(before.Runner.IsActive);
            Assert.Equal(GHMacroFeed.None, before.Read(Play));

            foreach (GHKeyContextKind context in new GHKeyContextKind[] { Play, Direction, GHKeyContextKind.None })
            {
                Game during = Start(GHMovementSchemes.NumberPad, "Rest and kick", Do("wait", 200), Do("kick"));
                during.ReadStep(Play);
                during.Runner.StopByInterruption();
                Assert.Equal(GHMacroFeed.Stopped, during.Read(context));
                Assert.Equal("Macro \"Rest and kick\" stopped: you were interrupted.", during.Reason);
            }
        }

        [Fact]
        public void HitPointLossBeforeAndBetweenSteps()
        {
            Game before = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            before.Runner.StopByHitPointLoss();
            Assert.Equal(GHMacroFeed.Stopped, before.Read(Play));
            Assert.Equal("Macro \"Kick west\" stopped: you lost hit points.", before.Reason);

            Game during = Start(GHMovementSchemes.NumberPad, "Rest and kick", Do("wait", 200), Do("kick"));
            during.ReadStep(Play);
            during.Runner.StopByHitPointLoss();
            Assert.Equal(GHMacroFeed.Stopped, during.Read(Play));
            Assert.Equal("Macro \"Rest and kick\" stopped: you lost hit points.", during.Reason);
            Assert.False(during.Runner.IsActive);
        }

        [Fact]
        public void BothReports_NameTheHitPoints()
        {
            Game a = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            a.Runner.StopByInterruption();
            a.Runner.StopByHitPointLoss();
            Assert.Equal(GHMacroFeed.Stopped, a.Read(Play));
            Assert.Equal("Macro \"Kick west\" stopped: you lost hit points.", a.Reason);

            Game b = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            b.Runner.StopByHitPointLoss();
            b.Runner.StopByInterruption();
            Assert.Equal(GHMacroFeed.Stopped, b.Read(Play));
            Assert.Equal("Macro \"Kick west\" stopped: you lost hit points.", b.Reason);
        }

        [Fact]
        public void ReportsDuringTheLastStepDoNothing()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Rest and kick", Do("wait", 200), Do("kick"));
            game.ReadStep(Play);
            game.ReadStep(Play);
            Assert.False(game.Runner.IsActive);
            game.Runner.StopByInterruption();
            game.Runner.StopByHitPointLoss();
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
            Assert.Null(game.Reason);

            /* and do not reach the next macro */
            game.Runner.Start(MacroTestData.KickWest, F5);
            Assert.Equal(GHMacroFeed.Code, game.Read(Play));
        }

        [Fact]
        public void StopByPlayer_IsSilent()
        {
            Game game = Start(GHMovementSchemes.NumberPad, MacroTestData.KickWest);
            game.ReadStep(Play);
            game.Runner.StopByInterruption();
            game.Runner.StopByPlayer();
            Assert.False(game.Runner.IsActive);
            Assert.Equal(GHMacroFeed.None, game.Read(Play));
            Assert.Null(game.Reason);
        }

        [Fact]
        public void LaunchKey_OutlivesTheMacroUntilCleared()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Kick", Do("kick"));
            Assert.Equal(F5, game.Runner.LaunchKey);
            game.ReadStep(Play);
            Assert.False(game.Runner.IsActive);
            Assert.Equal(F5, game.Runner.LaunchKey);
            game.Runner.ClearLaunchKey();
            Assert.True(game.Runner.LaunchKey.IsEmpty);
        }

        [Fact]
        public void Start_ReplacesARunningMacro()
        {
            Game game = Start(GHMovementSchemes.NumberPad, "Rest and kick", Do("wait", 200), Do("kick"));
            game.Read(Play);
            Assert.True(game.Runner.IsMidStep);
            game.Runner.StopByHitPointLoss();
            game.Runner.Start(MacroTestData.KickWest, KeyBindingTestData.F(6));
            Assert.False(game.Runner.IsMidStep);
            Assert.Equal(new int[] { ByteOf("kick") }, game.ReadStep(Play));
            Assert.Equal(KeyBindingTestData.F(6), game.Runner.LaunchKey);
        }
    }
}
