using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the built-in keyboard layouts (levels, dead keys, inverse lookup), the language-to-layout mapping, the
       learned overrides and their JSON form, and the keyboard geometries. */
    public class GHKeyboardLayoutTests
    {
        private static GHKeyboardLayout Layout(string id)
        {
            GHKeyboardLayout layout = GHKeyboardLayout.GetBuiltIn(id);
            Assert.NotNull(layout);
            return layout;
        }

        [Fact]
        public void BuiltInLayouts_HaveUniqueIdsAndStartWithEnglishUs()
        {
            IReadOnlyList<GHKeyboardLayout> layouts = GHKeyboardLayout.BuiltInLayouts;
            Assert.Equal(29, layouts.Count);
            Assert.Equal(GHKeyboardLayout.EnglishUsId, layouts[0].Id);
            HashSet<string> ids = new HashSet<string>();
            foreach (GHKeyboardLayout layout in layouts)
            {
                Assert.True(ids.Add(layout.Id), layout.Id);
                Assert.True(layout.IsReadOnly);
                Assert.NotNull(layout.GetText(GHPhysicalKey.KeyA, GHKeyboardLevel.Base));
            }
        }

        [Theory]
        [InlineData("fi", GHPhysicalKey.Semicolon, GHKeyboardLevel.Base, "ö")]
        [InlineData("fi", GHPhysicalKey.Digit2, GHKeyboardLevel.AltGr, "@")]
        [InlineData("fi", GHPhysicalKey.Minus, GHKeyboardLevel.Shift, "?")]
        [InlineData("de", GHPhysicalKey.KeyY, GHKeyboardLevel.Base, "z")]
        [InlineData("de", GHPhysicalKey.KeyZ, GHKeyboardLevel.Base, "y")]
        [InlineData("de", GHPhysicalKey.KeyQ, GHKeyboardLevel.AltGr, "@")]
        [InlineData("fr", GHPhysicalKey.KeyQ, GHKeyboardLevel.Base, "a")]
        [InlineData("fr", GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "q")]
        [InlineData("fr", GHPhysicalKey.Digit1, GHKeyboardLevel.Shift, "1")]
        [InlineData("us", GHPhysicalKey.Slash, GHKeyboardLevel.Shift, "?")]
        [InlineData("us", GHPhysicalKey.Digit2, GHKeyboardLevel.Shift, "@")]
        [InlineData("ru", GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "ф")]
        [InlineData("ru", GHPhysicalKey.KeyQ, GHKeyboardLevel.Shift, "Й")]
        [InlineData("nl", GHPhysicalKey.Semicolon, GHKeyboardLevel.Base, "+")]
        [InlineData("nl", GHPhysicalKey.Minus, GHKeyboardLevel.Base, "/")]
        [InlineData("nl", GHPhysicalKey.IntlBackslash, GHKeyboardLevel.Base, "]")]
        [InlineData("be", GHPhysicalKey.KeyQ, GHKeyboardLevel.Base, "a")]
        public void Levels_TypeTheLayoutsCharacters(string id, GHPhysicalKey key, GHKeyboardLevel level, string expected)
        {
            Assert.Equal(expected, Layout(id).GetText(key, level));
        }

        [Fact]
        public void UsLayout_HasNoAltGrLevel()
        {
            Assert.False(Layout("us").HasAltGr);
            Assert.Null(Layout("us").GetText(GHPhysicalKey.KeyQ, GHKeyboardLevel.AltGr));
            Assert.True(Layout("fi").HasAltGr);
        }

        [Fact]
        public void Scripts_AreMarked()
        {
            Assert.True(Layout("us").IsLatin);
            Assert.True(Layout("fi").IsLatin);
            Assert.False(Layout("ru").IsLatin);
            Assert.False(Layout("gr").IsLatin);
        }

        [Fact]
        public void FormFactors_FollowTheLayouts()
        {
            Assert.Equal(GHKeyboardFormFactor.Ansi, Layout("us").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Iso, Layout("fi").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Iso, Layout("de").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Jis, Layout("jp").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Abnt2, Layout("br").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Korean, Layout("kr").FormFactor);
            Assert.Equal(GHKeyboardFormFactor.Iso, Layout("nl").FormFactor);
        }

        [Theory]
        [InlineData("fi", GHPhysicalKey.Equal, GHKeyboardLevel.Base, "´")]
        [InlineData("fi", GHPhysicalKey.BracketRight, GHKeyboardLevel.Base, "¨")]
        [InlineData("de", GHPhysicalKey.Backquote, GHKeyboardLevel.Base, "^")]
        [InlineData("fr", GHPhysicalKey.BracketLeft, GHKeyboardLevel.Base, "^")]
        [InlineData("us-intl", GHPhysicalKey.Quote, GHKeyboardLevel.Base, "'")]
        [InlineData("nl", GHPhysicalKey.Quote, GHKeyboardLevel.Base, "´")]
        public void DeadKeys_AreMarkedWithTheirAccent(string id, GHPhysicalKey key, GHKeyboardLevel level, string accent)
        {
            GHKeyboardLayout layout = Layout(id);
            Assert.True(layout.IsDeadKey(key, level));
            Assert.Equal(accent, layout.GetText(key, level));
        }

        [Fact]
        public void LiveKeys_AreNotDead()
        {
            Assert.False(Layout("fi").IsDeadKey(GHPhysicalKey.KeyA, GHKeyboardLevel.Base));
            Assert.False(Layout("us").IsDeadKey(GHPhysicalKey.Quote, GHKeyboardLevel.Base));
            Assert.False(Layout("de").IsDeadKey(GHPhysicalKey.Backquote, GHKeyboardLevel.Shift));
        }

        [Theory]
        [InlineData("us", '?', GHPhysicalKey.Slash, GHKeyboardLevel.Shift)]
        [InlineData("fi", '?', GHPhysicalKey.Minus, GHKeyboardLevel.Shift)]
        [InlineData("fi", '@', GHPhysicalKey.Digit2, GHKeyboardLevel.AltGr)]
        [InlineData("fi", 'A', GHPhysicalKey.KeyA, GHKeyboardLevel.Shift)]
        [InlineData("de", 'z', GHPhysicalKey.KeyY, GHKeyboardLevel.Base)]
        [InlineData("fr", 'a', GHPhysicalKey.KeyQ, GHKeyboardLevel.Base)]
        [InlineData("ru", 'ф', GHPhysicalKey.KeyA, GHKeyboardLevel.Base)]
        public void PhysicalKeyFor_FindsTheKeyAndLevel(string id, char character, GHPhysicalKey expectedKey, GHKeyboardLevel expectedLevel)
        {
            GHKeyboardLayout layout = Layout(id);
            Assert.Equal(expectedKey, layout.PhysicalKeyFor(character));
            GHPhysicalKey key;
            GHKeyboardLevel level;
            Assert.True(layout.TryGetPhysicalKey(character, out key, out level));
            Assert.Equal(expectedKey, key);
            Assert.Equal(expectedLevel, level);
        }

        [Fact]
        public void PhysicalKeyFor_SkipsDeadKeysAndUnknownCharacters()
        {
            Assert.Equal(GHPhysicalKey.None, Layout("fi").PhysicalKeyFor('´'));
            Assert.Equal(GHPhysicalKey.None, Layout("us").PhysicalKeyFor('ö'));
            Assert.Equal(GHPhysicalKey.None, Layout("ru").PhysicalKeyFor('q'));
        }

        [Theory]
        [InlineData("fi-FI", "fi")]
        [InlineData("sv-SE", "fi")]
        [InlineData("fi_FI.UTF-8", "fi")]
        [InlineData("de", "de")]
        [InlineData("de-AT", "de")]
        [InlineData("de-CH", "ch")]
        [InlineData("fr", "fr")]
        [InlineData("fr-FR", "fr")]
        [InlineData("fr-BE", "be")]
        [InlineData("fr-CA", "us")]
        [InlineData("nl-NL", "us")]
        [InlineData("nl-BE", "be")]
        [InlineData("nl", "us")]
        [InlineData("ru", "ru")]
        [InlineData("ru-RU", "ru")]
        [InlineData("uk-UA", "ua")]
        [InlineData("pt-BR", "br")]
        [InlineData("pt-PT", "pt")]
        [InlineData("en-GB", "gb")]
        [InlineData("en-US", "us")]
        [InlineData("nb-NO", "no")]
        [InlineData("da", "dk")]
        [InlineData("cs-CZ", "cz")]
        [InlineData("el-GR", "gr")]
        [InlineData("he-IL", "il")]
        [InlineData("ja-JP", "jp")]
        [InlineData("ko-KR", "kr")]
        [InlineData("zh-Hans-CN", "us")]
        [InlineData("xx", "us")]
        [InlineData("", "us")]
        [InlineData(null, "us")]
        public void LayoutIdForLanguage_MapsTagsToBuiltInLayouts(string tag, string expected)
        {
            string id = GHKeyboardLayout.LayoutIdForLanguage(tag);
            Assert.Equal(expected, id);
            Assert.NotNull(GHKeyboardLayout.GetBuiltIn(id));
        }

        [Fact]
        public void ForLanguage_FallsBackToEnglishUs()
        {
            Assert.Same(GHKeyboardLayout.EnglishUs, GHKeyboardLayout.ForLanguage("tlh"));
            Assert.Same(Layout("fi"), GHKeyboardLayout.ForLanguage("fi-FI"));
        }

        [Theory]
        [InlineData(0x61L, "a", false)]
        [InlineData(0xF6L, "ö", false)]
        [InlineData(0x20ACL, "€", false)]
        [InlineData(0x1000292L, "ʒ", false)]
        [InlineData(0xFE51L, "´", true)]
        [InlineData(0xFE57L, "¨", true)]
        [InlineData(0xFF0DL, null, false)]
        [InlineData(0xFE60L, null, false)]
        public void TextOfXKeysym_GivesTheTypedText(long keysym, string expected, bool expectedDead)
        {
            bool isDead;
            Assert.Equal(expected, GHKeyboardLayout.TextOfXKeysym(keysym, out isDead));
            Assert.Equal(expectedDead, isDead);
        }

        [Fact]
        public void FindMatchingBuiltIn_IgnoresAltGrAndModelKeys()
        {
            GHKeyboardLayout fi = Layout("fi").Clone("live");
            fi.SetLevel(GHPhysicalKey.KeyQ, GHKeyboardLevel.AltGr, "\u2603", false);
            Assert.Same(Layout("fi"), GHKeyboardLayout.FindMatchingBuiltIn(fi));

            GHKeyboardLayout us = Layout("us").Clone("live");
            us.SetLevel(GHPhysicalKey.IntlBackslash, GHKeyboardLevel.Base, "<", false);
            Assert.Same(Layout("us"), GHKeyboardLayout.FindMatchingBuiltIn(us));
        }

        [Fact]
        public void FindMatchingBuiltIn_RejectsAChangedBaseLetter()
        {
            GHKeyboardLayout de = Layout("de").Clone("live");
            de.SetLevel(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "x", false);
            Assert.Null(GHKeyboardLayout.FindMatchingBuiltIn(de));
        }

        [Fact]
        public void TableId_IsStableAndFollowsTheTable()
        {
            string id = Layout("fi").TableId();
            Assert.Matches("^[0-9a-f]{8}$", id);
            Assert.Equal(id, Layout("fi").Clone("other", "Other").TableId());
            GHKeyboardLayout changed = Layout("fi").Clone();
            changed.SetLevel(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "x", false);
            Assert.NotEqual(id, changed.TableId());
        }

        [Fact]
        public void FindByWindowsKlid_FindsLayoutsAndAliases()
        {
            Assert.Equal("fi", GHKeyboardLayout.FindByWindowsKlid("0000040B").Id);
            Assert.Equal("fi", GHKeyboardLayout.FindByWindowsKlid("0000041d").Id);
            Assert.Equal("us-dvorak", GHKeyboardLayout.FindByWindowsKlid("00010409").Id);
            Assert.Equal("be", GHKeyboardLayout.FindByWindowsKlid("00000813").Id);
            Assert.Equal("be", GHKeyboardLayout.FindByWindowsKlid("0001080C").Id);
            Assert.Equal("nl", GHKeyboardLayout.FindByWindowsKlid("00000413").Id);
            Assert.Null(GHKeyboardLayout.FindByWindowsKlid("12345678"));
        }

        [Fact]
        public void BuiltInLayouts_AreReadOnly()
        {
            Assert.Throws<System.InvalidOperationException>(() =>
                Layout("us").SetLevel(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "x", false));
            GHKeyboardLayout copy = Layout("us").Clone();
            copy.SetLevel(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "x", false);
            Assert.Equal("x", copy.GetText(GHPhysicalKey.KeyA, GHKeyboardLevel.Base));
            Assert.Equal("a", Layout("us").GetText(GHPhysicalKey.KeyA, GHKeyboardLevel.Base));
        }

        [Fact]
        public void Overrides_ReplaceTheTableAndAreNeverDead()
        {
            GHKeyboardLayoutOverrides overrides = new GHKeyboardLayoutOverrides("fi");
            Assert.True(overrides.Set(GHPhysicalKey.Equal, GHKeyboardLevel.Base, "\u2603"));
            Assert.False(overrides.Set(GHPhysicalKey.Equal, GHKeyboardLevel.Base, "\u2603"));
            GHKeyboardLayout learned = Layout("fi").WithOverrides(overrides);
            Assert.Equal("\u2603", learned.GetText(GHPhysicalKey.Equal, GHKeyboardLevel.Base));
            Assert.False(learned.IsDeadKey(GHPhysicalKey.Equal, GHKeyboardLevel.Base));
            Assert.True(learned.IsDeadKey(GHPhysicalKey.Equal, GHKeyboardLevel.Shift));
            Assert.Equal(GHPhysicalKey.Equal, learned.PhysicalKeyFor('\u2603'));
            Assert.Equal("fi", learned.Id);
        }

        [Fact]
        public void Overrides_RoundTripThroughJson()
        {
            GHKeyboardLayoutOverrides overrides = new GHKeyboardLayoutOverrides("de");
            overrides.Set(GHPhysicalKey.KeyQ, GHKeyboardLevel.AltGr, "@");
            overrides.Set(GHPhysicalKey.Quote, GHKeyboardLevel.Base, "\"");
            overrides.Set(GHPhysicalKey.Backslash, GHKeyboardLevel.Shift, "\\");
            overrides.Set(GHPhysicalKey.Semicolon, GHKeyboardLevel.Base, "ö");
            overrides.Set(GHPhysicalKey.Semicolon, GHKeyboardLevel.AltGrShift, "\U0001F600");

            string json = overrides.Serialize();
            GHKeyboardLayoutOverrides read = GHKeyboardLayoutOverrides.Deserialize("de", json);

            Assert.Equal("de", read.LayoutId);
            Assert.Equal(overrides.Count, read.Count);
            Assert.Equal("@", read.Get(GHPhysicalKey.KeyQ, GHKeyboardLevel.AltGr));
            Assert.Null(read.Get(GHPhysicalKey.KeyQ, GHKeyboardLevel.Base));
            Assert.Equal("\"", read.Get(GHPhysicalKey.Quote, GHKeyboardLevel.Base));
            Assert.Equal("\\", read.Get(GHPhysicalKey.Backslash, GHKeyboardLevel.Shift));
            Assert.Equal("ö", read.Get(GHPhysicalKey.Semicolon, GHKeyboardLevel.Base));
            Assert.Equal("\U0001F600", read.Get(GHPhysicalKey.Semicolon, GHKeyboardLevel.AltGrShift));
            Assert.Equal(json, read.Serialize());
        }

        [Fact]
        public void Overrides_SerializeCompactly()
        {
            GHKeyboardLayoutOverrides overrides = new GHKeyboardLayoutOverrides("fr");
            overrides.Set(GHPhysicalKey.KeyQ, GHKeyboardLevel.Base, "a");
            overrides.Set(GHPhysicalKey.KeyQ, GHKeyboardLevel.Shift, "A");
            Assert.Equal("{\"KeyQ\":[\"a\",\"A\",null,null]}", overrides.Serialize());
            Assert.Equal("{}", new GHKeyboardLayoutOverrides("fr").Serialize());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{\"KeyQ\":[\"a\"")]
        [InlineData("[]")]
        [InlineData("{\"KeyQ\":[\"a\"]} trailing")]
        public void Overrides_MalformedJsonGivesEmpty(string json)
        {
            Assert.Equal(0, GHKeyboardLayoutOverrides.Deserialize("us", json).Count);
        }

        [Fact]
        public void Overrides_UnknownKeysAreSkipped()
        {
            GHKeyboardLayoutOverrides read = GHKeyboardLayoutOverrides.Deserialize("us",
                " { \"NoSuchKey\" : [\"x\"], \"5\": [\"y\"], \"KeyW\" : [ null , \"W\" ] } ");
            Assert.Equal(1, read.Count);
            Assert.Equal("W", read.Get(GHPhysicalKey.KeyW, GHKeyboardLevel.Shift));
        }

        private static readonly GHPhysicalKey[] NavigationKeys = new GHPhysicalKey[]
        {
            GHPhysicalKey.Insert, GHPhysicalKey.Delete, GHPhysicalKey.Home, GHPhysicalKey.End, GHPhysicalKey.PageUp,
            GHPhysicalKey.PageDown, GHPhysicalKey.ArrowUp, GHPhysicalKey.ArrowDown, GHPhysicalKey.ArrowLeft,
            GHPhysicalKey.ArrowRight, GHPhysicalKey.PrintScreen, GHPhysicalKey.ScrollLock, GHPhysicalKey.Pause,
        };

        private static readonly GHPhysicalKey[] KeypadKeys = new GHPhysicalKey[]
        {
            GHPhysicalKey.NumLock, GHPhysicalKey.Numpad0, GHPhysicalKey.Numpad5, GHPhysicalKey.Numpad9,
            GHPhysicalKey.NumpadDecimal, GHPhysicalKey.NumpadDivide, GHPhysicalKey.NumpadMultiply,
            GHPhysicalKey.NumpadSubtract, GHPhysicalKey.NumpadAdd, GHPhysicalKey.NumpadEnter,
        };

        [Theory]
        [InlineData(GHKeyboardFormFactor.Ansi)]
        [InlineData(GHKeyboardFormFactor.Iso)]
        [InlineData(GHKeyboardFormFactor.Jis)]
        public void CompactGeometry_HasNoKeypadAndNoNavigationKeys(GHKeyboardFormFactor formFactor)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, GHKeyboardSize.Compact);
            foreach (GHPhysicalKey key in NavigationKeys)
                Assert.False(geometry.Contains(key), key.ToString());
            foreach (GHPhysicalKey key in KeypadKeys)
                Assert.False(geometry.Contains(key), key.ToString());
            Assert.True(geometry.Contains(GHPhysicalKey.F5));
            Assert.True(geometry.Contains(GHPhysicalKey.KeyA));
        }

        [Fact]
        public void TenkeylessGeometry_HasNavigationKeysButNoKeypad()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Tenkeyless);
            foreach (GHPhysicalKey key in NavigationKeys)
                Assert.True(geometry.Contains(key), key.ToString());
            foreach (GHPhysicalKey key in KeypadKeys)
                Assert.False(geometry.Contains(key), key.ToString());
        }

        [Fact]
        public void FullGeometry_HasEverything()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso);
            Assert.Equal(GHKeyboardSize.Full, geometry.Size);
            foreach (GHPhysicalKey key in NavigationKeys)
                Assert.True(geometry.Contains(key), key.ToString());
            foreach (GHPhysicalKey key in KeypadKeys)
                Assert.True(geometry.Contains(key), key.ToString());
            Assert.True(geometry.Width > GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Tenkeyless).Width);
        }

        [Fact]
        public void IsoHasIntlBackslashAndAnsiDoesNot()
        {
            Assert.True(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso).Contains(GHPhysicalKey.IntlBackslash));
            Assert.True(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Abnt2).Contains(GHPhysicalKey.IntlBackslash));
            Assert.False(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi).Contains(GHPhysicalKey.IntlBackslash));
            Assert.False(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Korean).Contains(GHPhysicalKey.IntlBackslash));
        }

        [Fact]
        public void JisAndAbnt2HaveTheirExtraKeys()
        {
            GHKeyboardGeometry jis = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Jis);
            Assert.True(jis.Contains(GHPhysicalKey.IntlYen));
            Assert.True(jis.Contains(GHPhysicalKey.IntlRo));
            Assert.True(jis.Contains(GHPhysicalKey.Convert));
            Assert.True(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Abnt2).Contains(GHPhysicalKey.IntlRo));
            Assert.True(GHKeyboardGeometry.Create(GHKeyboardFormFactor.Korean).Contains(GHPhysicalKey.Lang1));
        }

        [Fact]
        public void IsoEnter_IsAnLShape()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso);
            GHKeyboardKeyGeometry enter;
            GHKeyboardKeyGeometry backslash;
            Assert.True(geometry.TryGetKey(GHPhysicalKey.Enter, out enter));
            Assert.True(geometry.TryGetKey(GHPhysicalKey.Backslash, out backslash));
            Assert.Equal(GHKeyboardKeyShape.IsoEnter, enter.Shape);
            Assert.Equal(GHKeyboardGeometry.TopLetterRow, enter.Row);
            Assert.Equal(GHKeyboardGeometry.HomeRow, backslash.Row);
            Assert.Equal(GHPhysicalKey.Enter, geometry.KeyAt(enter.X + 0.1f, enter.Y + 0.5f));
            Assert.Equal(GHPhysicalKey.Backslash, geometry.KeyAt(enter.X + 0.1f, enter.Y + 1.5f));
        }

        [Fact]
        public void MacIso_SwapsBackquoteAndIntlBackslash()
        {
            GHKeyboardGeometry pc = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso);
            GHKeyboardGeometry mac = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full, true);
            GHKeyboardKeyGeometry pcBackquote, pcIntl, macBackquote, macIntl;
            Assert.True(pc.TryGetKey(GHPhysicalKey.Backquote, out pcBackquote));
            Assert.True(pc.TryGetKey(GHPhysicalKey.IntlBackslash, out pcIntl));
            Assert.True(mac.TryGetKey(GHPhysicalKey.Backquote, out macBackquote));
            Assert.True(mac.TryGetKey(GHPhysicalKey.IntlBackslash, out macIntl));
            Assert.Equal(pcBackquote.X, macIntl.X);
            Assert.Equal(pcBackquote.Y, macIntl.Y);
            Assert.Equal(pcIntl.X, macBackquote.X);
            Assert.Equal(pcIntl.Y, macBackquote.Y);
            Assert.False(mac.Contains(GHPhysicalKey.ContextMenu));
        }

        [Theory]
        [InlineData(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full, false)]
        [InlineData(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full, false)]
        [InlineData(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full, true)]
        [InlineData(GHKeyboardFormFactor.Jis, GHKeyboardSize.Full, false)]
        [InlineData(GHKeyboardFormFactor.Jis, GHKeyboardSize.Compact, true)]
        [InlineData(GHKeyboardFormFactor.Abnt2, GHKeyboardSize.Tenkeyless, false)]
        [InlineData(GHKeyboardFormFactor.Korean, GHKeyboardSize.Full, false)]
        public void Geometry_KeysDoNotOverlapAndFitTheKeyboard(GHKeyboardFormFactor formFactor, GHKeyboardSize size, bool mac)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size, mac);
            HashSet<GHPhysicalKey> seen = new HashSet<GHPhysicalKey>();
            foreach (GHKeyboardKeyGeometry key in geometry.Keys)
            {
                Assert.True(seen.Add(key.Key), key.Key.ToString());
                Assert.True(key.X >= 0f && key.Right <= geometry.Width + 0.001f, key.Key.ToString());
                Assert.True(key.Y >= 0f && key.Bottom <= geometry.Height + 0.001f, key.Key.ToString());
            }
            for (float y = 0.0625f; y < geometry.Height; y += 0.125f)
            {
                for (float x = 0.0625f; x < geometry.Width; x += 0.125f)
                {
                    int count = 0;
                    foreach (GHKeyboardKeyGeometry key in geometry.Keys)
                    {
                        if (key.Contains(x, y))
                            count++;
                    }
                    Assert.True(count <= 1, "Overlap at " + x + ", " + y);
                }
            }
        }

        [Fact]
        public void MainBlockRows_AreFifteenUnitsWide()
        {
            GHKeyboardFormFactor[] formFactors = new GHKeyboardFormFactor[]
            {
                GHKeyboardFormFactor.Ansi, GHKeyboardFormFactor.Iso, GHKeyboardFormFactor.Jis, GHKeyboardFormFactor.Abnt2,
                GHKeyboardFormFactor.Korean,
            };
            foreach (GHKeyboardFormFactor formFactor in formFactors)
            {
                GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, GHKeyboardSize.Compact);
                for (int row = GHKeyboardGeometry.NumberRow; row <= GHKeyboardGeometry.ModifierRow; row++)
                {
                    /* The ISO Enter starts on the row above and also ends the home row */
                    float rowMiddle = GHKeyboardGeometry.RowY(row) + 0.5f;
                    float right = 0f;
                    foreach (GHKeyboardKeyGeometry key in geometry.Keys)
                    {
                        if (key.Block == GHKeyboardBlock.Main && key.Y < rowMiddle && key.Bottom > rowMiddle && key.Right > right)
                            right = key.Right;
                    }
                    Assert.Equal(15f, right);
                }
            }
        }

        [Fact]
        public void IsCapsLockVariant_RecognizesTheOtherCaseOfTheShownLetterByLevel()
        {
            GHKeyboardLayout us = GHKeyboardLayout.GetBuiltIn("us");
            Assert.True(us.IsCapsLockVariant(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "A"));
            Assert.True(us.IsCapsLockVariant(GHPhysicalKey.KeyA, GHKeyboardLevel.Shift, "a"));
            Assert.False(us.IsCapsLockVariant(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "a"));
            Assert.False(us.IsCapsLockVariant(GHPhysicalKey.KeyA, GHKeyboardLevel.Base, "q"));
            Assert.False(us.IsCapsLockVariant(GHPhysicalKey.Digit1, GHKeyboardLevel.Base, "!"));
        }

        [Fact]
        public void IsCapsLockVariant_LetsAWronglyLearnedLetterBeCorrected()
        {
            GHKeyboardLayout ch = GHKeyboardLayout.GetBuiltIn("ch");
            Assert.True(ch.IsCapsLockVariant(GHPhysicalKey.BracketLeft, GHKeyboardLevel.Base, "Ü"));
            Assert.False(ch.IsCapsLockVariant(GHPhysicalKey.BracketLeft, GHKeyboardLevel.Shift, "ü"));

            GHKeyboardLayoutOverrides learned = new GHKeyboardLayoutOverrides("ch");
            learned.Set(GHPhysicalKey.BracketLeft, GHKeyboardLevel.Base, "È");
            GHKeyboardLayout wrong = ch.WithOverrides(learned);
            Assert.False(wrong.IsCapsLockVariant(GHPhysicalKey.BracketLeft, GHKeyboardLevel.Base, "è"));
        }

        [Fact]
        public void IsCapsLockVariant_KnowsTheTurkishPairs()
        {
            GHKeyboardLayout tr = GHKeyboardLayout.GetBuiltIn("tr");
            Assert.True(tr.IsCapsLockVariant(GHPhysicalKey.KeyI, GHKeyboardLevel.Base, "I"));
            Assert.True(tr.IsCapsLockVariant(GHPhysicalKey.KeyI, GHKeyboardLevel.Shift, "ı"));
            Assert.True(tr.IsCapsLockVariant(GHPhysicalKey.Quote, GHKeyboardLevel.Base, "İ"));
        }
    }
}
