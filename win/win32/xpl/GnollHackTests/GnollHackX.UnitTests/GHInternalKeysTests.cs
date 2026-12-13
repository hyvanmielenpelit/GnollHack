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
           commands on M(':'), M(';') and M('_') (0xBA, 0xBB, 0xDF), so those three are free besides the fourteen of a
           build with the desktop tile commands: 0x9F, 0x90, 0xA0-0xA6, 0xA8, 0xA9, 0xBD, 0xC0 and 0xDB. */
        private static readonly int[] ExpectedFree =
        {
            0x9F, 0x90, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA8, 0xA9, 0xBA, 0xBB, 0xBD, 0xC0, 0xDB, 0xDF,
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
            Assert.Equal(0xAF, c[17]);
            Assert.Equal(0xBA, c[18]);
            Assert.Equal(0xC0, c[24]);
            Assert.Equal(0xDB, c[25]);
            Assert.Equal(0xDF, c[c.Count - 1]);
            Assert.Equal(30, c.Count);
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
