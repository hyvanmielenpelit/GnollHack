using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHKeyMapDefaults and GHKeyMapResolver: with no keymap.gnh the codes are those the game page has always
       sent; the context table; the precedence of entries, positional letters, defaults and classic bytes; and the
       movement table in every context of the Number pad, Vi-keys and GnollHack layout schemes */
    public class GHKeyMapResolverTests
    {
        private const int Run = -104;

        private const int InParse = 1;
        private const int InGetpos = 2;
        private const int InGetdir = 4;

        private sealed class FakeLookups : IGHKeyResolveLookups
        {
            public readonly Dictionary<string, int> Commands = new Dictionary<string, int>();
            public readonly Dictionary<string, int> SpecialKeys = new Dictionary<string, int>();

            public int GetUsableCommandByte(string commandName)
            {
                int b;
                return Commands.TryGetValue(commandName, out b) ? b : 0;
            }

            public int GetSpecialKeyNhkf(string specialKeyName)
            {
                int n;
                return SpecialKeys.TryGetValue(specialKeyName, out n) ? n : -1;
            }

            public bool IsClickOrTravelByte(int b)
            {
                return b == 0xDD;
            }
        }

        private static FakeLookups MakeLookups()
        {
            FakeLookups l = new FakeLookups();
            l.Commands["kick"] = 4; /* ^d */
            l.Commands["search"] = 's';
            l.Commands["wield"] = 'w';
            l.Commands["terrain"] = 0; /* no usable byte */
            l.SpecialKeys["run"] = 4;
            l.SpecialKeys["getpos.door.next"] = 42;
            l.SpecialKeys["getdir.self"] = 24;
            return l;
        }

        private static int M(int c)
        {
            return 0x80 | c;
        }

        private static byte[] State(int contextFlags, GHMovementScheme s)
        {
            byte[] state = new byte[24];
            state[0] = (byte)contextFlags;
            int flags = 0;
            if (s.NumPad)
                flags |= 1;
            if (s.GnhLayout)
                flags |= 2;
            if (s.PcHackCompat)
                flags |= 4;
            if (s.PhoneLayout)
                flags |= 8;
            if (s.SwapYz)
                flags |= 16;
            state[1] = (byte)flags;
            int i;
            for (i = 0; i < 10; i++)
                state[2 + i] = (byte)s.GetDirchar(i);
            for (i = 0; i < 8; i++)
                state[12 + i] = (byte)s.GetAlphadirchar(i);
            return state;
        }

        private static GHKeyIdentity Named(GHNamedKey k, GHKeyModifiers mods)
        {
            return GHKeyIdentity.FromNamed(k, mods, GHPhysicalKey.None);
        }

        private static GHKeyIdentity Key(string text)
        {
            GHKeyIdentity id;
            Assert.True(GHKeyCode.TryParseKey(text, out id), "key " + text);
            return id;
        }

        private static GHKeyMapEntry Entry(string key, string target)
        {
            GHKeyTarget t;
            Assert.True(GHKeyCode.TryParseTarget(target, out t), "target " + target);
            return new GHKeyMapEntry(Key(key), t);
        }

        private static int[] Resolve(GHKeyMapResolver r, GHKeyIdentity id, GHKeyReadKind kind, byte[] state, bool engineSupport)
        {
            int[] codes = new int[2];
            int n = r.Resolve(id, kind, state, engineSupport, MakeLookups(), codes);
            int[] result = new int[n];
            Array.Copy(codes, result, n);
            return result;
        }

        private static readonly byte[] PlayNumPad = State(InParse, GHMovementSchemes.NumberPad);
        private static readonly byte[] PlayVi = State(InParse, GHMovementSchemes.ViKeys);

        /* Every way today's game path is reached: play (with and without engine support) and an item prompt */
        private static void AssertTodayCodes(GHKeyIdentity id, params int[] expected)
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, false));
            Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.ViKeys), true));
            Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            GHGuiAction action;
            bool drop;
            Assert.False(r.IsHandledOnUiThread(id, out action, out drop));
        }

        /* A run by default: the prefix and the step while playing and without engine support, and the step alone in
           prompts, which read no prefix */
        private static void AssertRunCodes(GHKeyIdentity id, int step)
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            int[] run = { Run, step };
            int[] one = { step };
            Assert.Equal(run, Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(run, Resolve(r, id, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(run, Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, false));
            Assert.Equal(one, Resolve(r, id, GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.ViKeys), true));
            Assert.Equal(one, Resolve(r, id, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Equal(run, Resolve(r, id, GHKeyReadKind.GetChar, null, true));
        }

        [Theory]
        [InlineData(-2, true)]
        [InlineData(-1, false)]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(3, true)]
        [InlineData(4, true)]
        public void CountCodes_HaveTheCountKeyOnlyWhereTheEngineReadsIt(int numberPad, bool countKey)
        {
            GHMovementScheme scheme = GHMovementScheme.FromNumberPadOption(numberPad);
            Assert.Equal(countKey, scheme.UsesCountKey);
            Assert.Equal(countKey, GHKeyBindingCatalog.IsActiveInPlay(GHKeyBindingCatalog.NhkfCount2, scheme));
            Assert.Equal(countKey ? new int[] { -127, -12, -10 } : new int[] { -12, -10 }, GHMovementScheme.CountCodes(20, scheme));
            Assert.Equal(countKey ? new int[] { -127, -12, -10, -10 } : new int[] { -12, -10, -10 },
                GHMovementScheme.CountCodes(200, scheme));
        }

        [Fact]
        public void CountCodes_WithoutASchemeHaveTheCountKey()
        {
            Assert.Equal(new int[] { -127, -12, -10 }, GHMovementScheme.CountCodes(20, null));
            Assert.Equal(new int[] { -127, -11, -19 }, GHMovementScheme.CountCodes(19, null));
        }

        [Fact]
        public void NhkfRunMatchesTheEngineEnum()
        {
            Assert.Equal((int)GnollHackM.nh_keyfunc.NHKF_RUN, GHKeyMapDefaults.NhkfRun);
            Assert.Equal(-100 - (int)GnollHackM.nh_keyfunc.NHKF_RUN, GHKeyMapDefaults.RunPrefixCode);
        }

        [Fact]
        public void ArrowsSendTodaysCodes()
        {
            AssertTodayCodes(Named(GHNamedKey.Left, GHKeyModifiers.None), -4);
            AssertTodayCodes(Named(GHNamedKey.Right, GHKeyModifiers.None), -6);
            AssertTodayCodes(Named(GHNamedKey.Up, GHKeyModifiers.None), -8);
            AssertTodayCodes(Named(GHNamedKey.Down, GHKeyModifiers.None), -2);

            AssertTodayCodes(Named(GHNamedKey.Left, GHKeyModifiers.Ctrl), -7);
            AssertTodayCodes(Named(GHNamedKey.Left, GHKeyModifiers.Alt), -1);
            AssertTodayCodes(Named(GHNamedKey.Left, GHKeyModifiers.Ctrl | GHKeyModifiers.Alt), -4);
            AssertTodayCodes(Named(GHNamedKey.Right, GHKeyModifiers.Ctrl), -9);
            AssertTodayCodes(Named(GHNamedKey.Right, GHKeyModifiers.Alt), -3);
            AssertTodayCodes(Named(GHNamedKey.Up, GHKeyModifiers.Ctrl), -7);
            AssertTodayCodes(Named(GHNamedKey.Up, GHKeyModifiers.Alt), -9);
            AssertTodayCodes(Named(GHNamedKey.Down, GHKeyModifiers.Ctrl), -1);
            AssertTodayCodes(Named(GHNamedKey.Down, GHKeyModifiers.Alt), -3);

            AssertRunCodes(Named(GHNamedKey.Up, GHKeyModifiers.Shift), -8);
            AssertRunCodes(Named(GHNamedKey.Left, GHKeyModifiers.Shift | GHKeyModifiers.Ctrl), -7);

            AssertTodayCodes(Named(GHNamedKey.UpLeft, GHKeyModifiers.None), -7);
            AssertTodayCodes(Named(GHNamedKey.UpRight, GHKeyModifiers.None), -9);
            AssertTodayCodes(Named(GHNamedKey.DownLeft, GHKeyModifiers.None), -1);
            AssertRunCodes(Named(GHNamedKey.DownRight, GHKeyModifiers.Shift), -3);
        }

        [Fact]
        public void KeypadDigitsMoveAndTypeTheirDigitInContextNone()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            int k;
            for (k = 1; k <= 9; k++)
            {
                GHKeyIdentity id = Named(GHNamedKey.Kp0 + k, GHKeyModifiers.None);
                int[] expected = k == 5 ? new int[] { '5' } : new int[] { -k };
                Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, true));
                Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.GetChar, PlayVi, true));
                Assert.Equal(expected, Resolve(r, id, GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.ViKeys), true));
                Assert.Equal(new int[] { '0' + k }, Resolve(r, id, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
                Assert.Equal(new int[] { '0' + k }, Resolve(r, id, GHKeyReadKind.GetChar, PlayVi, false));
            }

            Assert.Equal(new int[] { Run, -8 }, Resolve(r, Named(GHNamedKey.Kp8, GHKeyModifiers.Shift), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { -7 }, Resolve(r, Named(GHNamedKey.Kp7, GHKeyModifiers.Alt), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { '0' }, Resolve(r, Named(GHNamedKey.Kp0, GHKeyModifiers.None), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { '0' }, Resolve(r, Named(GHNamedKey.Kp0, GHKeyModifiers.None), GHKeyReadKind.YnFunction, null, true));
            Assert.Equal(new int[] { '.' }, Resolve(r, Named(GHNamedKey.KpDecimal, GHKeyModifiers.None), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { '+' }, Resolve(r, Named(GHNamedKey.KpAdd, GHKeyModifiers.None), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { '*' }, Resolve(r, Named(GHNamedKey.KpMultiply, GHKeyModifiers.None), GHKeyReadKind.GetChar, PlayNumPad, true));
        }

        [Fact]
        public void CharactersAndAltLettersSendTodaysCodes()
        {
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.KeyW, "w", false, false, false), 'w');
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.KeyW, "W", true, false, false), 'W');
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.Slash, "?", true, false, false), '?');
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.Digit1, "1", false, false, false), '1');
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.KeyW, "w", false, false, true), M('w'));
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.KeyW, "W", true, false, true), M('W'));
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.KeyD, "\u0004", false, true, false), 4);
            AssertTodayCodes(GHKeyIdentity.From(GHPhysicalKey.Digit2, "@", false, true, true), '@');
        }

        /* Choosing a location, a run moves the cursor eight squares, as a movement entry does */
        [Fact]
        public void ShiftArrowMovesTheCursorFarInALocationPrompt()
        {
            byte[] state = State(InGetpos, GHMovementSchemes.ViKeys);
            GHKeyIdentity id = Named(GHNamedKey.Up, GHKeyModifiers.Shift);
            int[] expected = Resolve(GHKeyMapResolver.Create(new GHKeyMapEntry[] { Entry("S-<up>", "move.n.run") }), id, GHKeyReadKind.PosKey, state, true);
            Assert.Equal(new int[] { 'K' }, expected);
            Assert.Equal(expected, Resolve(GHKeyMapResolver.Empty, id, GHKeyReadKind.PosKey, state, true));
        }

        /* The bytes of map clicks and travel act on the last clicked square; typed while playing they do nothing */
        [Fact]
        public void ClickAndTravelBytesAreNotSentWhilePlaying()
        {
            Assert.Empty(Resolve(GHKeyMapResolver.Empty, Key("M-]"), GHKeyReadKind.PosKey, PlayNumPad, true));
            Assert.Equal(new int[] { M(']') }, Resolve(GHKeyMapResolver.Empty, Key("M-]"), GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { 's' }, Resolve(GHKeyMapResolver.Create(new GHKeyMapEntry[] { Entry("M-]", "search") }), Key("M-]"), GHKeyReadKind.PosKey, PlayNumPad, true));
        }

        /* A non-ASCII letter on a letter key has the entries of the US letter there, after its own */
        [Fact]
        public void PositionalLetterHasTheEntriesOfItsUsLetter()
        {
            GHKeyIdentity tse = GHKeyIdentity.From(GHPhysicalKey.KeyW, "ц", false, false, false);
            GHKeyMapResolver r = GHKeyMapResolver.Create(new GHKeyMapEntry[] { Entry("w", "gui.minimap") });
            GHGuiAction action;
            bool drop;
            Assert.True(r.IsHandledOnUiThread(tse, out action, out drop));
            Assert.Equal(GHGuiAction.Minimap, action);

            r = GHKeyMapResolver.Create(new GHKeyMapEntry[] { Entry("w", "nothing") });
            Assert.True(r.IsHandledOnUiThread(tse, out action, out drop));
            Assert.True(drop);

            r = GHKeyMapResolver.Create(new GHKeyMapEntry[] { Entry("w", "move.n"), Entry("ц", "search") });
            Assert.Equal(new int[] { 's' }, Resolve(r, tse, GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { -8 }, Resolve(r, tse, GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.ViKeys), true));
        }

        [Fact]
        public void CtrlShiftLetterSendsTheCtrlLetterByte()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            GHKeyIdentity ctrlShiftA = GHKeyIdentity.From(GHPhysicalKey.KeyA, "\u0001", true, true, false);
            Assert.True(ctrlShiftA.IsExtended);
            Assert.Equal(new int[] { 0x01 }, Resolve(r, ctrlShiftA, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { 0x01 }, Resolve(r, ctrlShiftA, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { 0x01 }, Resolve(r, ctrlShiftA, GHKeyReadKind.GetChar, PlayVi, false));
            GHGuiAction action;
            bool drop;
            Assert.False(r.IsHandledOnUiThread(ctrlShiftA, out action, out drop));

            GHKeyMapDefault d;
            Assert.True(GHKeyMapDefaults.TryGetDefault(ctrlShiftA, out d));
            Assert.Equal("key:^a", GHKeyCode.TargetToText(d.DisplayTarget));

            GHKeyMapResolver mapped = GHKeyMapResolver.Create(new[] { Entry("C-S-w", "wield") });
            Assert.Equal(new int[] { 'w' }, Resolve(mapped, Key("C-S-w"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { 0x17 }, Resolve(mapped, Key("C-S-w"), GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
        }

        [Fact]
        public void InterfaceDefaultsRunOnTheUiThread()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            AssertUi(r, Named(GHNamedKey.F10, GHKeyModifiers.None), GHGuiAction.GameMenu);
            AssertUi(r, Named(GHNamedKey.F10, GHKeyModifiers.Shift), GHGuiAction.GameMenu);
            AssertUi(r, Named(GHNamedKey.Kp0, GHKeyModifiers.Ctrl), GHGuiAction.ZoomReset);
            AssertUi(r, Named(GHNamedKey.Kp0, GHKeyModifiers.Alt), GHGuiAction.ZoomReset);
            AssertUi(r, GHKeyIdentity.From(GHPhysicalKey.Digit0, "0", false, true, false), GHGuiAction.ZoomReset);
            AssertUi(r, GHKeyIdentity.From(GHPhysicalKey.Digit0, "0", false, false, true), GHGuiAction.ZoomReset);
            AssertUi(r, Named(GHNamedKey.KpDecimal, GHKeyModifiers.Ctrl), GHGuiAction.Minimap);
            AssertUi(r, Named(GHNamedKey.KpDecimal, GHKeyModifiers.Alt), GHGuiAction.Minimap);
            AssertUi(r, Named(GHNamedKey.KpAdd, GHKeyModifiers.Ctrl), GHGuiAction.ZoomIn);
            AssertUi(r, Named(GHNamedKey.KpAdd, GHKeyModifiers.Alt), GHGuiAction.ZoomInFine);
            AssertUi(r, Named(GHNamedKey.KpSubtract, GHKeyModifiers.Ctrl), GHGuiAction.ZoomOut);
            AssertUi(r, Named(GHNamedKey.KpSubtract, GHKeyModifiers.Alt), GHGuiAction.ZoomOutFine);

            /* a default beats the classic byte M('0') */
            Assert.Empty(Resolve(r, GHKeyIdentity.From(GHPhysicalKey.Digit0, "0", false, false, true), GHKeyReadKind.GetChar, PlayNumPad, true));
        }

        private static void AssertUi(GHKeyMapResolver r, GHKeyIdentity id, GHGuiAction expected)
        {
            GHGuiAction action;
            bool drop;
            Assert.True(r.IsHandledOnUiThread(id, out action, out drop), "UI thread for " + id);
            Assert.Equal(expected, action);
            Assert.False(drop);
        }

        [Fact]
        public void NavigationKeysHaveNoDefaultAndAreDropped()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            GHNamedKey[] keys = { GHNamedKey.Home, GHNamedKey.End, GHNamedKey.PageUp, GHNamedKey.PageDown, GHNamedKey.F5, GHNamedKey.Insert };
            foreach (GHNamedKey k in keys)
            {
                GHKeyIdentity id = Named(k, GHKeyModifiers.None);
                GHGuiAction action;
                bool drop;
                Assert.True(r.IsHandledOnUiThread(id, out action, out drop));
                Assert.True(drop);
                Assert.Empty(Resolve(r, id, GHKeyReadKind.GetChar, PlayNumPad, true));
            }
        }

        [Fact]
        public void PassThroughKeysKeepTheirByte()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Empty;
            Assert.Equal(new int[] { 27 }, Resolve(r, GHKeyIdentity.From(GHPhysicalKey.Escape, null, false, false, false), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { ' ' }, Resolve(r, GHKeyIdentity.From(GHPhysicalKey.Space, " ", false, false, false), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Empty(Resolve(r, GHKeyIdentity.From(GHPhysicalKey.Enter, "\r", false, false, false), GHKeyReadKind.GetChar, PlayVi, true));
            GHGuiAction action;
            bool drop;
            Assert.False(r.IsHandledOnUiThread(GHKeyIdentity.From(GHPhysicalKey.Escape, null, false, false, false), out action, out drop));
        }

        [Theory]
        [InlineData(GHKeyReadKind.GetChar, InParse, GHKeyContextKind.Play)]
        [InlineData(GHKeyReadKind.GetChar, 0, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.GetChar, InGetpos, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.PosKey, InParse, GHKeyContextKind.Play)]
        [InlineData(GHKeyReadKind.PosKey, InGetpos, GHKeyContextKind.Location)]
        [InlineData(GHKeyReadKind.PosKey, 0, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.Direction, InGetdir, GHKeyContextKind.Direction)]
        [InlineData(GHKeyReadKind.Direction, 0, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.Direction, InParse, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.YnFunction, InParse, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.UiWait, InParse, GHKeyContextKind.None)]
        [InlineData(GHKeyReadKind.None, InParse, GHKeyContextKind.None)]
        public void ContextTable(GHKeyReadKind kind, int flags, GHKeyContextKind expected)
        {
            Assert.Equal(expected, GHKeyMapResolver.ContextFrom(kind, State(flags, GHMovementSchemes.ViKeys)));
        }

        [Fact]
        public void NoStateIsContextNone()
        {
            Assert.Equal(GHKeyContextKind.None, GHKeyMapResolver.ContextFrom(GHKeyReadKind.GetChar, null));
            Assert.Equal(GHKeyContextKind.None, GHKeyMapResolver.ContextFrom(GHKeyReadKind.PosKey, new byte[0]));
        }

        [Fact]
        public void ContextEntryBeatsMovementEntry()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("w", "move.n"), Entry("w", "kick") });
            GHKeyIdentity w = Key("w");
            Assert.Equal(new int[] { 4 }, Resolve(r, w, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { -8 }, Resolve(r, w, GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { -8 }, Resolve(r, w, GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { 'w' }, Resolve(r, w, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
        }

        [Fact]
        public void MovementEntryBeatsKeyEntry()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("w", "key:M-!"), Entry("w", "move.n") });
            GHKeyIdentity w = Key("w");
            Assert.Equal(new int[] { -8 }, Resolve(r, w, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { M('!') }, Resolve(r, w, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
        }

        [Fact]
        public void KeyEntryBeatsPositionalLetter()
        {
            GHKeyIdentity ef = GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, false);
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { new GHKeyMapEntry(ef, GHKeyTarget.FromKey('x')) });
            Assert.Equal(new int[] { 'x' }, Resolve(r, ef, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { 'a' }, Resolve(GHKeyMapResolver.Empty, ef, GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { 'A' }, Resolve(GHKeyMapResolver.Empty, GHKeyIdentity.From(GHPhysicalKey.KeyA, "Ф", true, false, false), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { M('a') }, Resolve(GHKeyMapResolver.Empty, GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, true), GHKeyReadKind.GetChar, PlayVi, true));

            GHGuiAction action;
            bool drop;
            Assert.False(GHKeyMapResolver.Empty.IsHandledOnUiThread(ef, out action, out drop));
            /* a non-ASCII character elsewhere does nothing */
            Assert.True(GHKeyMapResolver.Empty.IsHandledOnUiThread(GHKeyIdentity.From(GHPhysicalKey.Quote, "ä", false, false, false), out action, out drop));
            Assert.True(drop);
        }

        [Fact]
        public void EntryReplacesTheDefaultInItsContextOnly()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("<up>", "kick") });
            GHKeyIdentity up = Key("<up>");
            Assert.Equal(new int[] { 4 }, Resolve(r, up, GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { -8 }, Resolve(r, up, GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.NumberPad), true));
            Assert.Equal(new int[] { -8 }, Resolve(r, up, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.NumberPad), true));
        }

        [Fact]
        public void ContextNoneIgnoresMovementEntries()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("w", "move.n") });
            GHKeyIdentity w = Key("w");
            Assert.Equal(new int[] { 'w' }, Resolve(r, w, GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { 'w' }, Resolve(r, w, GHKeyReadKind.GetChar, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { -8 }, Resolve(r, w, GHKeyReadKind.GetChar, PlayVi, true));
        }

        [Fact]
        public void WithoutEngineSupportEntriesAreIgnored()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[]
            {
                Entry("w", "move.n"), Entry("<up>", "kick"), Entry("<f5>", "gui.zoomin"), Entry("<kp7>", "search"),
            });
            Assert.Equal(new int[] { 'w' }, Resolve(r, Key("w"), GHKeyReadKind.GetChar, PlayVi, false));
            Assert.Equal(new int[] { -8 }, Resolve(r, Key("<up>"), GHKeyReadKind.GetChar, PlayVi, false));
            Assert.Equal(new int[] { '7' }, Resolve(r, Key("<kp7>"), GHKeyReadKind.GetChar, PlayVi, false));
            GHGuiAction action;
            bool drop;
            Assert.True(r.IsHandledOnUiThread(Key("<f5>"), false, out action, out drop));
            Assert.True(drop);
            Assert.True(r.IsHandledOnUiThread(Key("<f5>"), true, out action, out drop));
            Assert.Equal(GHGuiAction.ZoomIn, action);
        }

        [Theory]
        [InlineData(2, "move.n", InParse, new int[] { -8 })]
        [InlineData(2, "move.n.far", InParse, new int[] { 0xB8 })]
        [InlineData(2, "move.n.run", InParse, new int[] { Run, -8 })]
        [InlineData(2, "move.n", InGetpos, new int[] { -8 })]
        [InlineData(2, "move.n.far", InGetpos, new int[] { 'K' })]
        [InlineData(2, "move.n.run", InGetpos, new int[] { 'K' })]
        [InlineData(2, "move.n", InGetdir, new int[] { -8 })]
        [InlineData(2, "move.n.far", InGetdir, new int[] { -8 })]
        [InlineData(2, "move.n.run", InGetdir, new int[] { -8 })]
        [InlineData(2, "move.up", InParse, new int[] { '<' })]
        [InlineData(2, "move.down", InParse, new int[] { '>' })]
        [InlineData(2, "move.up", InGetpos, new int[0])]
        [InlineData(2, "move.down", InGetpos, new int[0])]
        [InlineData(2, "move.up", InGetdir, new int[] { '<' })]
        [InlineData(0, "move.n", InParse, new int[] { -8 })]
        [InlineData(0, "move.n.far", InParse, new int[] { 'K' })]
        [InlineData(0, "move.nw.far", InParse, new int[] { 'Y' })]
        [InlineData(0, "move.n.run", InParse, new int[] { Run, -8 })]
        [InlineData(0, "move.n.far", InGetpos, new int[] { 'K' })]
        [InlineData(0, "move.n.run", InGetpos, new int[] { 'K' })]
        [InlineData(0, "move.n.far", InGetdir, new int[] { -8 })]
        [InlineData(-1, "move.nw.far", InParse, new int[] { 'Z' })]
        [InlineData(-2, "move.n.far", InParse, new int[] { 0xB8 })]
        [InlineData(-2, "move.nw.far", InParse, new int[] { 'Y' })]
        [InlineData(-2, "move.n.far", InGetpos, new int[] { -8 })]
        [InlineData(-2, "move.nw.far", InGetpos, new int[] { 'Y' })]
        [InlineData(-2, "move.n.run", InParse, new int[] { Run, -8 })]
        [InlineData(-2, "move.n.run", InGetpos, new int[] { -8 })]
        public void MovementTable(int numberPad, string target, int contextFlags, int[] expected)
        {
            GHMovementScheme scheme = GHMovementScheme.FromNumberPadOption(numberPad);
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("<f5>", target) });
            GHKeyReadKind kind = contextFlags == InGetdir ? GHKeyReadKind.Direction
                : contextFlags == InGetpos ? GHKeyReadKind.PosKey : GHKeyReadKind.GetChar;
            Assert.Equal(expected, Resolve(r, Key("<f5>"), kind, State(contextFlags, scheme), true));
        }

        [Fact]
        public void NamesResolveByContext()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[]
            {
                Entry("<f5>", "search"),
                Entry("<f5>", "getpos.door.next"),
                Entry("<f5>", "getdir.self"),
                Entry("<f6>", "terrain"),
                Entry("<f7>", "run"),
                Entry("<f8>", "nosuchname"),
            });
            Assert.Equal(new int[] { 's' }, Resolve(r, Key("<f5>"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { -142 }, Resolve(r, Key("<f5>"), GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.ViKeys), true));
            Assert.Equal(new int[] { -124 }, Resolve(r, Key("<f5>"), GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.ViKeys), true));
            Assert.Empty(Resolve(r, Key("<f5>"), GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));
            Assert.Empty(Resolve(r, Key("<f6>"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(new int[] { Run }, Resolve(r, Key("<f7>"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Empty(Resolve(r, Key("<f7>"), GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.ViKeys), true));
            Assert.Empty(Resolve(r, Key("<f8>"), GHKeyReadKind.GetChar, PlayVi, true));

            GHGuiAction action;
            bool drop;
            Assert.False(r.IsHandledOnUiThread(Key("<f5>"), out action, out drop));
        }

        [Fact]
        public void GuiAndNothingEntriesApplyEverywhere()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[]
            {
                Entry("<f5>", "gui.zoomin"),
                Entry("w", "nothing"),
                Entry("<up>", "nothing"),
            });
            GHGuiAction action;
            bool drop;
            Assert.True(r.IsHandledOnUiThread(Key("<f5>"), out action, out drop));
            Assert.Equal(GHGuiAction.ZoomIn, action);
            Assert.False(drop);

            Assert.True(r.IsHandledOnUiThread(Key("w"), out action, out drop));
            Assert.True(drop);
            Assert.Empty(Resolve(r, Key("w"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Empty(Resolve(r, Key("w"), GHKeyReadKind.YnFunction, State(0, GHMovementSchemes.ViKeys), true));

            Assert.True(r.IsHandledOnUiThread(Key("<up>"), out action, out drop));
            Assert.True(drop);
        }

        [Fact]
        public void LaterEntriesReplaceEarlierOnesOfTheirSlot()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[]
            {
                Entry("<f5>", "nothing"),
                Entry("<f5>", "search"),
                Entry("<f6>", "search"),
                Entry("<f6>", "gui.minimap"),
                Entry("<f7>", "search"),
                Entry("<f7>", "kick"),
            });
            Assert.Equal(new int[] { 's' }, Resolve(r, Key("<f5>"), GHKeyReadKind.GetChar, PlayVi, true));
            GHGuiAction action;
            bool drop;
            Assert.True(r.IsHandledOnUiThread(Key("<f6>"), out action, out drop));
            Assert.Equal(GHGuiAction.Minimap, action);
            Assert.Equal(new int[] { 4 }, Resolve(r, Key("<f7>"), GHKeyReadKind.GetChar, PlayVi, true));
            Assert.Equal(3, r.Entries.Count);
        }

        [Fact]
        public void CurrentDefaultsToEmpty()
        {
            GHKeyMapResolver saved = GHKeyMapResolver.Current;
            try
            {
                GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("w", "move.n") });
                GHKeyMapResolver.Current = r;
                Assert.Same(r, GHKeyMapResolver.Current);
                GHKeyMapResolver.Current = null;
                Assert.Same(GHKeyMapResolver.Empty, GHKeyMapResolver.Current);
            }
            finally
            {
                GHKeyMapResolver.Current = saved;
            }
        }

        [Fact]
        public void DefaultDisplayTargets()
        {
            GHKeyMapDefault d;
            Assert.True(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.Up, GHKeyModifiers.None), out d));
            Assert.Equal("move.n", GHKeyCode.TargetToText(d.DisplayTarget));
            Assert.True(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.Up, GHKeyModifiers.Shift), out d));
            Assert.Equal("move.n.run", GHKeyCode.TargetToText(d.DisplayTarget));
            Assert.True(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.Left, GHKeyModifiers.Ctrl), out d));
            Assert.Equal("move.nw", GHKeyCode.TargetToText(d.DisplayTarget));
            Assert.True(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.Kp5, GHKeyModifiers.None), out d));
            Assert.Equal("key:5", GHKeyCode.TargetToText(d.DisplayTarget));
            Assert.True(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.F10, GHKeyModifiers.None), out d));
            Assert.Equal("gui.gamemenu", GHKeyCode.TargetToText(d.DisplayTarget));
            Assert.False(GHKeyMapDefaults.TryGetDefault(Named(GHNamedKey.Home, GHKeyModifiers.None), out d));
            Assert.False(GHKeyMapDefaults.TryGetDefault(Key("w"), out d));
            Assert.Contains(Named(GHNamedKey.Kp1, GHKeyModifiers.None), GHKeyMapDefaults.GetDefaultKeys());
        }

        /* ---------- Macros ---------- */

        private static int ResolveMacro(GHKeyMapResolver r, string key, GHKeyReadKind kind, byte[] state, bool engineSupport,
            out string macroName)
        {
            return r.Resolve(Key(key), kind, state, engineSupport, MakeLookups(), new int[2], out macroName);
        }

        [Fact]
        public void AMacroIsNamedOnlyAtACommandRead()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("<f5>", "macro.rest"), Entry("s", "macro.3f2a9c01") });
            string macroName;
            Assert.Equal(0, ResolveMacro(r, "<f5>", GHKeyReadKind.GetChar, PlayNumPad, true, out macroName));
            Assert.Equal("macro.rest", macroName);
            Assert.Equal(0, ResolveMacro(r, "<f5>", GHKeyReadKind.PosKey, PlayVi, true, out macroName));
            Assert.Equal("macro.rest", macroName);
            Assert.Equal(0, ResolveMacro(r, "s", GHKeyReadKind.PosKey, PlayNumPad, true, out macroName));
            Assert.Equal("macro.3f2a9c01", macroName);

            /* A menu or question, a location and a direction: the key does what it does without the macro */
            byte[] none = State(0, GHMovementSchemes.NumberPad);
            Assert.Equal(1, ResolveMacro(r, "s", GHKeyReadKind.YnFunction, none, true, out macroName));
            Assert.Null(macroName);
            Assert.Equal(1, ResolveMacro(r, "s", GHKeyReadKind.UiWait, PlayNumPad, true, out macroName));
            Assert.Null(macroName);
            Assert.Equal(1, ResolveMacro(r, "s", GHKeyReadKind.PosKey, State(InGetpos, GHMovementSchemes.NumberPad), true, out macroName));
            Assert.Null(macroName);
            Assert.Equal(1, ResolveMacro(r, "s", GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.NumberPad), true, out macroName));
            Assert.Null(macroName);
            Assert.Equal(0, ResolveMacro(r, "<f5>", GHKeyReadKind.Direction, State(InGetdir, GHMovementSchemes.NumberPad), true, out macroName));
            Assert.Null(macroName);

            /* Without engine support entries are ignored */
            Assert.Equal(1, ResolveMacro(r, "s", GHKeyReadKind.GetChar, PlayNumPad, false, out macroName));
            Assert.Null(macroName);

            GHGuiAction action;
            bool drop;
            Assert.False(r.IsHandledOnUiThread(Key("<f5>"), out action, out drop));
        }

        [Fact]
        public void TheOverloadWithoutAMacroName_GivesNoCodesForAMacro()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("<f5>", "macro.rest"), Entry("<f6>", "kick") });
            Assert.Empty(Resolve(r, Key("<f5>"), GHKeyReadKind.GetChar, PlayNumPad, true));
            Assert.Equal(new int[] { 4 }, Resolve(r, Key("<f6>"), GHKeyReadKind.GetChar, PlayNumPad, true));
            string macroName;
            Assert.Equal(1, ResolveMacro(r, "<f6>", GHKeyReadKind.GetChar, PlayNumPad, true, out macroName));
            Assert.Null(macroName);
        }

        [Fact]
        public void AMacroOnALetterRunsFromTheNonLatinLetterOnItsKey()
        {
            GHKeyMapResolver r = GHKeyMapResolver.Create(new[] { Entry("s", "macro.rest") });
            GHKeyIdentity cyrillic = GHKeyIdentity.FromCharacter(0x44B, false, false, false, GHPhysicalKey.KeyS);
            string macroName;
            Assert.Equal(0, r.Resolve(cyrillic, GHKeyReadKind.GetChar, PlayNumPad, true, MakeLookups(), new int[2], out macroName));
            Assert.Equal("macro.rest", macroName);
        }
    }
}
