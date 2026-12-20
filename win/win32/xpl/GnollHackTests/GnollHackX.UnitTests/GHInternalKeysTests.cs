using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the internal-key pool against the catalog snapshot and every movement scheme */
    public class GHInternalKeysTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        /* The free candidates with the snapshot's defaults. The snapshot is the GNH_MOBILE build, which has no
           commands on M(';') and M('_') (0xBB, 0xDF), so those two are free besides the twelve of a build with the
           desktop tile commands: 0x9F, 0x90, 0xA0-0xA6, 0xBD, 0xC0 and 0xDB. M(':') (0xBA) is not a
           candidate. */
        private static readonly int[] ExpectedFree =
        {
            0x9F, 0x90, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xBB, 0xBD, 0xC0, 0xDB, 0xDF,
        };

        private static IEnumerable<GHMovementScheme> AllSchemes()
        {
            int v;
            for (v = -2; v <= 4; v++)
                yield return GHMovementScheme.FromNumberPadOption(v);
            yield return GHMovementScheme.FromOptions(false, 4);
            yield return GHMovementScheme.FromOptions(false, 5);
            yield return GHMovementScheme.FromOptions(true, 3);
        }

        [Fact]
        public void Candidates_AreInOrder()
        {
            IReadOnlyList<int> c = GHInternalKeys.Candidates;
            Assert.Equal(0x9F, c[0]);
            Assert.Equal(0x90, c[1]);
            Assert.Equal(0xA0, c[2]);
            Assert.Equal(0xAB, c[13]);
            Assert.Equal(0xAD, c[14]);
            Assert.Equal(0xAF, c[16]);
            Assert.Equal(0xBB, c[17]);
            Assert.Equal(0xC0, c[22]);
            Assert.Equal(0xDB, c[23]);
            Assert.Equal(0xDF, c[c.Count - 1]);
            Assert.Equal(28, c.Count);
            Assert.False(GHInternalKeys.IsCandidate(0xAC));
            Assert.False(GHInternalKeys.IsCandidate(0xBA));
        }

        /* keybindings.gnh writes an internal key in three digits; a key a keyboard types must never look like one */
        [Fact]
        public void KeyboardCandidates_AreNotWrittenInThreeDigits()
        {
            foreach (int c in GHInternalKeys.Candidates)
            {
                if (GHKeyIdentity.FromClassicByte(c).IsEmpty)
                    continue;
                string text = GHKeyCode.ClassicToText(c);
                bool threeDigits = text.Length == 3 && char.IsDigit(text[0]) && char.IsDigit(text[1]) && char.IsDigit(text[2]);
                Assert.False(threeDigits, "0x" + c.ToString("X2") + " is written as " + text);
            }
        }

        [Fact]
        public void BindingOnAltComma_LoadsAsAnOrdinaryBinding()
        {
            GHKeyBindingsFileReadResult r = GHKeyBindingFile.ParseKeyBindingsText("BINDINGS=172:open\n", Catalog);
            Assert.Empty(r.Diagnostics);
            Assert.False(r.NeedsRewrite);
            Assert.Empty(r.MovedInternalCommands);
            string t;
            Assert.True(r.Bindings.TryGetCommand(0xAC, out t));
            Assert.Equal("open", t);
            Assert.False(r.Bindings.IsInternal(0xAC));
        }

        [Fact]
        public void FreeKeys_WithTheSnapshotDefaults()
        {
            Assert.Equal(ExpectedFree, GHInternalKeys.FreeKeys(Catalog, Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad)).ToArray());
            Assert.Equal(ExpectedFree, GHInternalKeys.FreeKeys(Catalog, Catalog.CreateDefaultTable(GHMovementSchemes.ViKeys)).ToArray());
            Assert.Equal(0x9F, GHInternalKeys.Allocate(Catalog, Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad)));
        }

        [Fact]
        public void UpDownBytes_AreNeverFree()
        {
            Assert.True(GHInternalKeys.IsUpDownByte(0x9C));
            Assert.True(GHInternalKeys.IsUpDownByte(0x9E));
            Assert.True(GHInternalKeys.IsUpDownByte(0xBC));
            Assert.True(GHInternalKeys.IsUpDownByte(0xBE));
            Assert.False(GHInternalKeys.IsUpDownByte(0xBD));
            Assert.False(GHInternalKeys.IsUpDownByte(0x9F));
        }

        [Fact]
        public void Allocate_SkipsBoundBytes_AndReturnsZeroWhenNoneIsLeft()
        {
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            t.BindKey(0x9F, "terrain", GHBindingOrigin.ThisScreen);
            Assert.Equal(0x90, GHInternalKeys.Allocate(Catalog, t));
            foreach (int b in ExpectedFree)
                t.BindKey(b, "terrain", GHBindingOrigin.ThisScreen);
            Assert.Equal(0, GHInternalKeys.Allocate(Catalog, t));
            Assert.Equal(0xA0, GHInternalKeys.Allocate(Catalog, Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad), new int[] { 0x9F, 0x90 }));
        }

        [Fact]
        public void EveryAllocatableKey_IsSafeInEveryScheme()
        {
            ICollection<int> defaults = Catalog.AllDefaultKeyBytes();
            foreach (GHMovementScheme scheme in AllSchemes())
            {
                GHEngineKeyTable t = Catalog.CreateDefaultTable(scheme);
                List<int> free = GHInternalKeys.FreeKeys(Catalog, t);
                Assert.NotEmpty(free);
                foreach (int c in free)
                {
                    int[] forms = { c, GHKeyCode.Lowc(c), GHKeyCode.Unmeta(c), GHKeyCode.Unctrl(c) };
                    int i;
                    foreach (int f in forms)
                    {
                        for (i = 0; i < 10; i++)
                            Assert.NotEqual(scheme.GetDirchar(i), f);
                    }
                    int low = c & 0x7F;
                    Assert.False(low >= '0' && low <= '9' && scheme.DirectionIndex(low) >= 0);
                    Assert.False(scheme.IsOwnedInPlay(c));
                    Assert.False(scheme.IsOwnedInLocation(c));
                    Assert.False(scheme.IsCountDigit(c));
                    Assert.DoesNotContain(c, defaults);
                    Assert.Null(t.GetCommand(c));
                    Assert.False(t.IsSpecialKeyByte(c));
                    Assert.True(scheme.IsUsableInPlay(c, t.PlaySpecialKeyBytes()));
                }
            }
        }

        /* rhack() takes a byte the movement scheme owns as movement before it looks at the command table. No
           keyboard key types a Meta control byte (0x80-0x9F), so only buttons send a command that has one, and it
           must run in every scheme. */
        [Fact]
        public void CommandsOnMetaControlBytes_AreUsableInEveryScheme()
        {
            foreach (GHMovementScheme scheme in AllSchemes())
            {
                ICollection<int> specials = Catalog.CreateDefaultTable(scheme).PlaySpecialKeyBytes();
                foreach (GHCatalogCommand c in Catalog.Commands)
                {
                    if (c.DefaultKey >= 0x80 && c.DefaultKey <= 0x9F)
                        Assert.True(scheme.IsUsableInPlay(c.DefaultKey, specials), c.Name + " on 0x" + c.DefaultKey.ToString("X2"));
                }
            }
        }

        /* The game controller's Facing style sends these two commands by their default keys */
        [Theory]
        [InlineData("face")]
        [InlineData("engage")]
        public void GamepadFacingCommands_AreUsableInEveryScheme(string name)
        {
            GHCatalogCommand c = Catalog.GetCommand(name);
            Assert.NotNull(c);
            Assert.True(c.DefaultKey > 0);
            foreach (GHMovementScheme scheme in AllSchemes())
            {
                ICollection<int> specials = Catalog.CreateDefaultTable(scheme).PlaySpecialKeyBytes();
                Assert.True(scheme.IsUsableInPlay(c.DefaultKey, specials), name + " on 0x" + c.DefaultKey.ToString("X2"));
            }
        }

        [Fact]
        public void NeverCandidates_AreNotInThePool()
        {
            int b;
            for (b = 0; b <= 255; b++)
            {
                bool never = b <= 0x1F || b == 0x7F || (b >= 0x80 && b <= 0x8F) || (b >= 0x91 && b <= 0x9E)
                    || (b >= 0xB0 && b <= 0xB9) || (b >= 0xC1 && b <= 0xDA) || (b >= 0xE0 && b <= 0xFE);
                if (never)
                    Assert.False(GHInternalKeys.IsCandidate(b), "0x" + b.ToString("X2"));
            }
        }
    }
}
