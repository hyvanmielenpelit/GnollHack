using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHKeyCode: C() and M() as the engine defines them, txt2key() parsing, the canonical BINDINGS form,
       the keymap.gnh key syntax and target syntax */
    public class GHKeyCodeTests
    {
        /* The engine's C() macro, src/cmd.c */
        private static int EngineC(int c)
        {
            return (0x40 & c) != 0 ? (0x1f & c) : (0x80 | (0x1f & c));
        }

        [Fact]
        public void CtrlEqualsEngineCForEveryByteWithBit40()
        {
            int c;
            for (c = 0; c <= 255; c++)
            {
                if ((c & 0x40) != 0)
                    Assert.True(GHKeyCode.Ctrl(c) == EngineC(c), "Ctrl of " + c);
                else
                    Assert.True(GHKeyCode.Ctrl(c) == -1, "Ctrl of " + c + " is none");
                Assert.True(GHKeyCode.EngineCtrl(c) == EngineC(c), "EngineCtrl of " + c);
            }
            Assert.Equal(0x91, GHKeyCode.EngineCtrl('1'));
            Assert.Equal(-1, GHKeyCode.Ctrl(-1));
            Assert.Equal(-1, GHKeyCode.Ctrl(256));
        }

        [Fact]
        public void MetaIsTheHighBitForAscii()
        {
            int c;
            for (c = 0; c < 128; c++)
                Assert.Equal(0x80 | c, GHKeyCode.Meta(c));
            Assert.Equal(-1, GHKeyCode.Meta(256));
        }

        [Fact]
        public void UnctrlUnmetaLowcAsTheEngine()
        {
            Assert.Equal('1', GHKeyCode.Unctrl(0x91));
            Assert.Equal('<', GHKeyCode.Unctrl(0x9C));
            Assert.Equal('<', GHKeyCode.Unctrl(0xBC));
            Assert.Equal('>', GHKeyCode.Unctrl(0x9E));
            Assert.Equal('b', GHKeyCode.Unctrl(0x02));
            Assert.Equal(0xE8, GHKeyCode.Unctrl(0xE8));
            Assert.Equal('1', GHKeyCode.Unctrl(0xB1));
            Assert.Equal('h', GHKeyCode.Unmeta(0xE8));
            Assert.Equal('y', GHKeyCode.Lowc('Y'));
            Assert.Equal(0xD9, GHKeyCode.Lowc(0xD9));
        }

        [Theory]
        [InlineData("w", (int)'w')]
        [InlineData("W", (int)'W')]
        [InlineData(" w ", (int)'w')]
        [InlineData("\tw", (int)'w')]
        [InlineData("m", (int)'m')]
        [InlineData("^", (int)'^')]
        [InlineData("^a", 0x01)]
        [InlineData("^A", 0x01)]
        [InlineData("C-a", 0x01)]
        [InlineData("ca", 0x01)]
        [InlineData("^-x", 0x18)]
        [InlineData("C-1", 0x91)]
        [InlineData("c-", 0x8D)]
        [InlineData("M-x", 0xF8)]
        [InlineData("mx", 0xF8)]
        [InlineData("m-", 0xAD)]
        [InlineData("M--", 0xAD)]
        [InlineData("M-!", 0xA1)]
        [InlineData("<enter>", 10)]
        [InlineData("<space>", 32)]
        [InlineData("<esc>", 27)]
        [InlineData("044", (int)',')]
        [InlineData("058", (int)':')]
        [InlineData("172", 172)]
        [InlineData("1234", 123)]
        [InlineData("999", 231)]
        public void TryParseClassicMatchesTxt2Key(string text, int expected)
        {
            int key;
            Assert.True(GHKeyCode.TryParseClassic(text, out key));
            Assert.Equal(expected, key);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("12")]
        [InlineData("000")]
        [InlineData("256")]
        [InlineData("ab")]
        [InlineData("M-ab")]
        [InlineData("<ENTER>")]
        [InlineData("ä")]
        [InlineData("1x3")]
        public void TryParseClassicRejectsWhatTxt2KeyRejects(string text)
        {
            int key;
            Assert.False(GHKeyCode.TryParseClassic(text, out key));
        }

        [Fact]
        public void ClassicToTextRoundTripsEveryByte()
        {
            int b;
            for (b = 1; b <= 255; b++)
            {
                string text = GHKeyCode.ClassicToText(b);
                int parsed;
                Assert.True(GHKeyCode.TryParseClassic(text, out parsed), "parse of " + text);
                Assert.True(parsed == b, "round trip of " + b + " through " + text);
                Assert.True(text.IndexOf(',') < 0 && text.IndexOf(':') < 0, "no separator in " + text);
                Assert.True(text.Trim() == text && text.Length > 0, "no spaces in " + text);
            }
            Assert.Equal("", GHKeyCode.ClassicToText(0));
            Assert.Equal("", GHKeyCode.ClassicToText(256));
        }

        [Theory]
        [InlineData((int)'w', "w")]
        [InlineData((int)',', "044")]
        [InlineData((int)':', "058")]
        [InlineData((int)' ', "032")]
        [InlineData(0xAC, "172")]
        [InlineData(0xBA, "186")]
        [InlineData(0xA0, "160")]
        [InlineData(0x7F, "127")]
        [InlineData(0x01, "^a")]
        [InlineData(0x1B, "^[")]
        [InlineData(0x1F, "^_")]
        [InlineData(0xE1, "M-a")]
        [InlineData(0xA1, "M-!")]
        [InlineData(0xAD, "M--")]
        [InlineData(0x91, "145")]
        [InlineData(0x80, "128")]
        [InlineData(0xFF, "255")]
        public void ClassicToTextIsCanonical(int key, string expected)
        {
            Assert.Equal(expected, GHKeyCode.ClassicToText(key));
        }

        [Theory]
        [InlineData("w")]
        [InlineData("W")]
        [InlineData("?")]
        [InlineData("<")]
        [InlineData("-")]
        [InlineData("C-w")]
        [InlineData("C-\\")]
        [InlineData("M-w")]
        [InlineData("M-W")]
        [InlineData("M--")]
        [InlineData("M-!")]
        [InlineData("C-S-a")]
        [InlineData("C-M-S-a")]
        [InlineData("C-1")]
        [InlineData("C-/")]
        [InlineData("C-M-1")]
        [InlineData("ä")]
        [InlineData("M-ö")]
        [InlineData("U+002C")]
        [InlineData("U+003A")]
        [InlineData("C-U+003A")]
        [InlineData("M-U+002C")]
        [InlineData("<f5>")]
        [InlineData("S-<f5>")]
        [InlineData("C-M-S-<f24>")]
        [InlineData("<kp7>")]
        [InlineData("<kp.>")]
        [InlineData("<kp/>")]
        [InlineData("<kp*>")]
        [InlineData("<kp->")]
        [InlineData("C-<kp+>")]
        [InlineData("<kpenter>")]
        [InlineData("<insert>")]
        [InlineData("<pageup>")]
        [InlineData("<scrolllock>")]
        [InlineData("<printscreen>")]
        [InlineData("<menu>")]
        [InlineData("<upleft>")]
        public void KeyTextRoundTrips(string text)
        {
            GHKeyIdentity id;
            Assert.True(GHKeyCode.TryParseKey(text, out id), "parse of " + text);
            Assert.Equal(text, GHKeyCode.KeyToText(id));
        }

        [Theory]
        [InlineData("^w", "C-w")]
        [InlineData("c-w", "C-w")]
        [InlineData("C-W", "C-w")]
        [InlineData("A-w", "M-w")]
        [InlineData("a-w", "M-w")]
        [InlineData("S-a", "A")]
        [InlineData("s-c-<F5>", "C-S-<f5>")]
        [InlineData("M-S-C-<KP7>", "C-M-S-<kp7>")]
        [InlineData("S-C-a", "C-S-a")]
        [InlineData("U+00E4", "ä")]
        [InlineData("u+0041", "A")]
        [InlineData("U+0001", "C-a")]
        [InlineData(" <f1> ", "<f1>")]
        public void KeyTextReadsAliasesAndOrders(string text, string canonical)
        {
            GHKeyIdentity id;
            Assert.True(GHKeyCode.TryParseKey(text, out id), "parse of " + text);
            Assert.Equal(canonical, GHKeyCode.KeyToText(id));
        }

        [Theory]
        [InlineData("")]
        [InlineData("ab")]
        [InlineData("<f25>")]
        [InlineData("<>")]
        [InlineData("S-1")]
        [InlineData("C-S-1")]
        [InlineData("U+12")]
        [InlineData("U+1234567")]
        [InlineData("U+D800")]
        [InlineData("X-a")]
        public void KeyTextRejectsInvalid(string text)
        {
            GHKeyIdentity id;
            Assert.False(GHKeyCode.TryParseKey(text, out id));
        }

        [Fact]
        public void EveryNamedKeyWithEveryModifierRoundTrips()
        {
            GHNamedKey k;
            for (k = GHNamedKey.F1; k <= GHNamedKey.DownRight; k++)
            {
                int m;
                for (m = 0; m < 8; m++)
                {
                    GHKeyIdentity id = GHKeyIdentity.FromNamed(k, (GHKeyModifiers)m, GHPhysicalKey.None);
                    string text = GHKeyCode.KeyToText(id);
                    GHKeyIdentity parsed;
                    Assert.True(GHKeyCode.TryParseKey(text, out parsed), "parse of " + text);
                    Assert.True(parsed == id, "round trip of " + text);
                    Assert.True(text.IndexOf(',') < 0 && text.IndexOf(':') < 0, "no separator in " + text);
                }
            }
        }

        [Fact]
        public void EveryClassicKeyRoundTripsThroughKeyText()
        {
            int b;
            for (b = 1; b <= 255; b++)
            {
                GHKeyIdentity id = GHKeyIdentity.FromClassicByte(b);
                if (id.IsEmpty)
                    continue;
                string text = GHKeyCode.KeyToText(id);
                GHKeyIdentity parsed;
                Assert.True(GHKeyCode.TryParseKey(text, out parsed), "parse of " + text);
                Assert.True(parsed == id, "round trip of " + text);
                Assert.True(text.IndexOf(',') < 0 && text.IndexOf(':') < 0, "no separator in " + text);
            }
        }

        [Theory]
        [InlineData("kick")]
        [InlineData("getpos.door.next")]
        [InlineData("repeat.alternate")]
        [InlineData("move.n")]
        [InlineData("move.sw.far")]
        [InlineData("move.e.run")]
        [InlineData("move.up")]
        [InlineData("move.down")]
        [InlineData("key:M-!")]
        [InlineData("key:172")]
        [InlineData("key:044")]
        [InlineData("key:^a")]
        [InlineData("key:w")]
        [InlineData("gui.gamemenu")]
        [InlineData("gui.zoomin")]
        [InlineData("gui.zoomout")]
        [InlineData("gui.zoomreset")]
        [InlineData("gui.minimap")]
        [InlineData("gui.zoominfine")]
        [InlineData("gui.zoomoutfine")]
        [InlineData("nothing")]
        public void TargetTextRoundTrips(string text)
        {
            GHKeyTarget t;
            Assert.True(GHKeyCode.TryParseTarget(text, out t), "parse of " + text);
            Assert.Equal(text, GHKeyCode.TargetToText(t));
            GHKeyTarget again;
            Assert.True(GHKeyCode.TryParseTarget(GHKeyCode.TargetToText(t), out again));
            Assert.Equal(t, again);
        }

        [Theory]
        [InlineData("key:,", "key:044")]
        [InlineData("key:M-,", "key:172")]
        [InlineData("key:C-a", "key:^a")]
        [InlineData("GUI.ZoomIn", "gui.zoomin")]
        [InlineData(" kick ", "kick")]
        public void TargetTextIsCanonical(string text, string canonical)
        {
            GHKeyTarget t;
            Assert.True(GHKeyCode.TryParseTarget(text, out t), "parse of " + text);
            Assert.Equal(canonical, GHKeyCode.TargetToText(t));
        }

        [Theory]
        [InlineData("")]
        [InlineData("move.up.far")]
        [InlineData("move.x")]
        [InlineData("move.n.walk")]
        [InlineData("move.n.far.run")]
        [InlineData("key:")]
        [InlineData("key:ab")]
        [InlineData("gui.foo")]
        [InlineData("a b")]
        [InlineData("a:b")]
        public void TargetTextRejectsInvalid(string text)
        {
            GHKeyTarget t;
            Assert.False(GHKeyCode.TryParseTarget(text, out t));
        }

        [Fact]
        public void TargetKinds()
        {
            GHKeyTarget t;
            Assert.True(GHKeyCode.TryParseTarget("move.ne.far", out t));
            Assert.Equal(GHKeyTargetKind.Move, t.Kind);
            Assert.Equal(GHMoveDir.NE, t.Dir);
            Assert.Equal(GHMoveMode.Far, t.Mode);

            Assert.True(GHKeyCode.TryParseTarget("key:M-!", out t));
            Assert.Equal(GHKeyTargetKind.Key, t.Kind);
            Assert.Equal(0xA1, t.Byte);

            Assert.True(GHKeyCode.TryParseTarget("gui.minimap", out t));
            Assert.Equal(GHKeyTargetKind.Gui, t.Kind);
            Assert.Equal(GHGuiAction.Minimap, t.Gui);
            Assert.Equal("gui.minimap", t.Name);

            Assert.True(GHKeyCode.TryParseTarget("search", out t));
            Assert.Equal(GHKeyTargetKind.Name, t.Kind);
            Assert.Equal("search", t.Name);

            Assert.True(GHKeyCode.TryParseTarget("nothing", out t));
            Assert.Equal(GHKeyTargetKind.Nothing, t.Kind);
        }

        [Fact]
        public void ContextOfName()
        {
            Assert.Equal(GHKeyContextKind.Location, GHKeyCode.ContextOfName("getpos.door.next"));
            Assert.Equal(GHKeyContextKind.Direction, GHKeyCode.ContextOfName("getdir.self"));
            Assert.Equal(GHKeyContextKind.Play, GHKeyCode.ContextOfName("run"));
            Assert.Equal(GHKeyContextKind.Play, GHKeyCode.ContextOfName("kick"));
        }

        [Fact]
        public void GuiActionNamesRoundTrip()
        {
            foreach (GHGuiAction a in GHGuiKeyBindings.AllActions)
            {
                GHGuiAction parsed;
                Assert.True(GHGuiKeyBindings.TryParse(GHGuiKeyBindings.ToName(a), out parsed));
                Assert.Equal(a, parsed);
            }
            GHGuiAction none;
            Assert.False(GHGuiKeyBindings.TryParse("gui.none", out none));
            Assert.Null(GHGuiKeyBindings.ToName(GHGuiAction.None));
        }
    }
}
