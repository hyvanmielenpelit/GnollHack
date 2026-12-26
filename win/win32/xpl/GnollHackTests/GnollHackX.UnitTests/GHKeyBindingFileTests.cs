using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the options-file reader (as parse_conf_file() and parsebindings() read BINDINGS and number_pad) and
       the keybindings.gnh and keymap.gnh formats */
    public class GHKeyBindingFileTests
    {
        private const string Header = "# Written by the Key Bindings screen. Edit with care; the screen rewrites this file.";

        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static readonly string OptionsText =
            "# comment\r\n" +                          /* 1 */
            "OPTIONS=number_pad:3,number_pad:4\r\n" +  /* 2 */
            "BINDINGS=k:search,044:kick\r\n" +         /* 3 */
            "BIND=G:fight\r\n" +                       /* 4 */
            "bindings = x:menu_next_page\r\n" +        /* 5 */
            "BINDINGS=Q:\\\r\n" +                      /* 6 */
            "quaff\r\n" +                              /* 7 */
            "BINDINGS=M-a:nothing,^d:nothing\r\n" +    /* 8 */
            "BINDING=w:unknowncmd\r\n" +               /* 9 */
            "CHOOSE=one,two\r\n" +                     /* 10 */
            "[one]\r\n" +                              /* 11 */
            "BINDINGS=z:kick\r\n" +                    /* 12 */
            "OPTIONS=number_pad:0\r\n" +               /* 13 */
            "[]\r\n" +                                 /* 14 */
            "OPTIONS=color,!number_pad\r\n";           /* 15 */

        [Fact]
        public void OptionsFile_ItemsInEngineOrder()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings(OptionsText, Catalog);
            Assert.Equal(6, o.Items.Count);

            Assert.Equal(',', o.Items[0].Key);
            Assert.Equal("kick", o.Items[0].Target);
            Assert.Equal(3, o.Items[0].LineNumber);
            Assert.Equal('k', o.Items[1].Key);
            Assert.Equal("search", o.Items[1].Target);
            Assert.True(o.Items[0].Sequence < o.Items[1].Sequence);

            Assert.Equal('G', o.Items[2].Key);
            Assert.Equal(GHBindingTargetKind.SpecialKey, o.Items[2].Kind);
            Assert.Equal(4, o.Items[2].LineNumber);

            Assert.Equal('Q', o.Items[3].Key);
            Assert.Equal("quaff", o.Items[3].Target);
            Assert.Equal(6, o.Items[3].LineNumber);
            Assert.Equal(7, o.Items[3].LastLineNumber);

            Assert.Equal(KeyBindingTestData.C('d'), o.Items[4].Key);
            Assert.Equal(GHBindingTargetKind.Nothing, o.Items[4].Kind);
            Assert.Equal(KeyBindingTestData.M('a'), o.Items[5].Key);
        }

        [Fact]
        public void OptionsFile_KeptItems()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings(OptionsText, Catalog);
            Assert.Equal(3, o.Kept.Count);
            Assert.Equal(5, o.Kept[0].LineNumber);
            Assert.Equal("a menu command", o.Kept[0].Reason);
            Assert.Equal(9, o.Kept[1].LineNumber);
            Assert.Equal(12, o.Kept[2].LineNumber);
            Assert.Equal("inside a CHOOSE section", o.Kept[2].Reason);
        }

        [Fact]
        public void OptionsFile_NumberPad()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings(OptionsText, Catalog);
            Assert.Equal(3, o.NumberPadSettings.Count);
            Assert.Equal(4, o.NumberPadSettings[0].Value);
            Assert.Equal(3, o.NumberPadSettings[1].Value);
            Assert.Equal(0, o.NumberPadSettings[2].Value);
            Assert.True(o.HasNumberPad);
            Assert.Equal(0, o.NumberPad);
            Assert.Equal(15, o.NumberPadLine);
        }

        [Fact]
        public void OptionsFile_AppliesNumberPadAndBindingsInOrder()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings("BINDINGS=Y:kick\nOPTIONS=number_pad:-1\n", Catalog);
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            o.ApplyTo(t);
            Assert.Equal("kick", t.GetCommand('Z'));  /* swap_yz moved the binding made before it */
            Assert.Equal("cast", t.GetCommand('Y'));
            Assert.True(t.Scheme.SwapYz);

            GHOptionsFileBindings o2 = GHKeyBindingFile.ParseOptionsFileBindings("OPTIONS=number_pad:-1\nBINDINGS=Y:kick\n", Catalog);
            GHEngineKeyTable t2 = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            o2.ApplyTo(t2);
            Assert.Equal("kick", t2.GetCommand('Y'));
            Assert.Equal(GHKeyBindingSource.OptionsFile, t2.GetOrigin('Y').Source);
            Assert.Equal(2, t2.GetOrigin('Y').Line);
        }

        [Theory]
        [InlineData("number_pad", true, 1)]
        [InlineData("number_pad:2", true, 2)]
        [InlineData("NUMBER_PAD:1", true, 1)]
        [InlineData("number_pad=4", true, 4)]
        [InlineData("number_pad:-2", true, -2)]
        [InlineData("number_pad:0", true, 0)]
        [InlineData("!number_pad", true, 0)]
        [InlineData("nonumber_pad", true, 0)]
        [InlineData(" number_pad : 2", true, 2)]
        [InlineData("number_pad:5", false, 0)]
        [InlineData("number_pad:x", false, 0)]
        [InlineData("number_pad: 0", false, 0)]
        [InlineData("!number_pad:2", false, 0)]
        [InlineData("number_pa", false, 0)]
        [InlineData("color", false, 0)]
        public void NumberPadOption_Forms(string option, bool ok, int value)
        {
            int v;
            Assert.Equal(ok, GHKeyBindingFile.TryParseNumberPadOption(option, out v));
            if (ok)
                Assert.Equal(value, v);
        }

        [Fact]
        public void KeyBindings_WriterOutputIsExact()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetCommand(',', "kick", false);
            e.SetCommand('s', "nothing", false);
            e.SetCommand(0x9F, "terrain", true);
            e.SetCommand(KeyBindingTestData.M('!'), "pray", false);
            e.SetCommand(' ', "search", false);
            e.SetCommand(KeyBindingTestData.M(','), "open", false);
            e.SetCommand(KeyBindingTestData.M(':'), "close", false);
            e.SetCommand(KeyBindingTestData.M(' '), "eat", false);
            e.SetSpecialKey("run", 'R');
            e.SetSpecialKey("getpos.door.next", ':');

            string expected = Header + "\r\n" +
                "BINDINGS=032:search\r\n" +
                "BINDINGS=044:kick\r\n" +
                "BINDINGS=s:nothing\r\n" +
                "BINDINGS=159:terrain\r\n" +
                "BINDINGS=160:eat\r\n" +
                "BINDINGS=M-!:pray\r\n" +
                "BINDINGS=172:open\r\n" +
                "BINDINGS=186:close\r\n" +
                "BINDINGS=058:getpos.door.next\r\n" +
                "BINDINGS=R:run\r\n";
            Assert.Equal(expected, GHKeyBindingFile.FormatKeyBindingsText(e, "\r\n"));
            Assert.Equal(expected.Replace("\r\n", "\n"), GHKeyBindingFile.FormatKeyBindingsText(e, "\n"));
        }

        [Fact]
        public void KeyBindings_RoundTrip()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetCommand(',', "kick", false);
            e.SetCommand('s', "nothing", false);
            e.SetCommand(0x9F, "terrain", true);
            e.SetCommand(KeyBindingTestData.M('!'), "pray", false);
            e.SetSpecialKey("run", 'R');

            GHKeyBindingsFileReadResult r = GHKeyBindingFile.ParseKeyBindingsText(GHKeyBindingFile.FormatKeyBindingsText(e, "\r\n"), Catalog);
            Assert.False(r.NeedsRewrite);
            Assert.Empty(r.Diagnostics);
            Assert.True(e.ContentEquals(r.Bindings));
            Assert.True(r.Bindings.IsInternal(0x9F));
            Assert.False(r.Bindings.IsInternal(KeyBindingTestData.M('!')));
            Assert.Equal(0x9F, r.Bindings.InternalKeyOf("terrain"));
        }

        [Fact]
        public void KeyBindings_DropsUnknownLines_AndMovesStaleInternalKeys()
        {
            string text = Header + "\n" +
                "BINDINGS=s:kick\n" +
                "BINDINGS=167:search\n" +
                "BINDINGS=k:frobnicate\n" +
                "BINDINGS=x:menu_next_page\n" +
                "OPTIONS=color\n";
            GHKeyBindingsFileReadResult r = GHKeyBindingFile.ParseKeyBindingsText(text, Catalog);
            Assert.True(r.NeedsRewrite);
            Assert.Equal(new string[] { "search" }, r.MovedInternalCommands.ToArray());
            Assert.Equal(4, r.Diagnostics.Count);
            string t;
            Assert.True(r.Bindings.TryGetCommand('s', out t));
            Assert.Equal("kick", t);
            Assert.Equal(1, r.Bindings.CommandCount);
            Assert.Equal(0, r.Bindings.SpecialKeyCount);
        }

        private static List<GHKeyMapEntry> SampleKeymap()
        {
            List<GHKeyMapEntry> list = new List<GHKeyMapEntry>();
            list.Add(new GHKeyMapEntry(KeyBindingTestData.F(6), GHKeyTarget.NothingTarget));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.Key('w'), GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.F(10), GHKeyTarget.FromGui(GHGuiAction.GameMenu)));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.Ctrl('1'), GHKeyTarget.FromKey(KeyBindingTestData.M('!'))));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.Key('x'), KeyBindingTestData.Name("getdir.self")));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.Key('i'), KeyBindingTestData.Name("getpos.all.next")));
            list.Add(new GHKeyMapEntry(GHKeyIdentity.FromCharacter(0xE4, false, false, false, GHPhysicalKey.None), KeyBindingTestData.Name("kick")));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.F(5, GHKeyModifiers.Shift), KeyBindingTestData.Name("run")));
            list.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), KeyBindingTestData.Name("search")));
            return list;
        }

        [Fact]
        public void Keymap_WriterOutputIsExact()
        {
            string expected = Header + "\n" +
                "KEYMAP=<f5>:search\n" +
                "KEYMAP=S-<f5>:run\n" +
                "KEYMAP=\u00E4:kick\n" +
                "KEYMAP=i:getpos.all.next\n" +
                "KEYMAP=x:getdir.self\n" +
                "KEYMAP=w:move.n\n" +
                "KEYMAP=C-1:key:M-!\n" +
                "KEYMAP=<f10>:gui.gamemenu\n" +
                "KEYMAP=<f6>:nothing\n";
            Assert.Equal(expected, GHKeyBindingFile.FormatKeymapText(SampleKeymap(), "\n"));
        }

        [Fact]
        public void Keymap_RoundTrip_AndDropsBadLines()
        {
            string text = GHKeyBindingFile.FormatKeymapText(SampleKeymap(), "\r\n")
                + "KEYMAP=<f99>:kick\r\n"
                + "KEYMAP=w\r\n"
                + "FOO=bar\r\n"
                + "KEYMAP=w:move.q\r\n";
            GHKeymapFileReadResult r = GHKeyBindingFile.ParseKeymapText(text);
            Assert.True(r.NeedsRewrite);
            Assert.Equal(4, r.Diagnostics.Count);
            Assert.Equal(9, r.Entries.Count);
            string again = GHKeyBindingFile.FormatKeymapText(r.Entries, "\r\n");
            Assert.Equal(GHKeyBindingFile.FormatKeymapText(SampleKeymap(), "\r\n"), again);
        }

        [Fact]
        public void Writers_CreateNoFileForAnEmptyModel()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                string km = Path.Combine(dir, GHKeyBindingFile.KeymapFileName);
                Assert.False(GHKeyBindingFile.WriteKeyBindingsFile(kb, new GHEngineBindings(), "\r\n"));
                Assert.False(GHKeyBindingFile.WriteKeymapFile(km, new List<GHKeyMapEntry>(), "\r\n"));
                Assert.False(File.Exists(kb));
                Assert.False(File.Exists(km));

                GHEngineBindings e = new GHEngineBindings();
                e.SetCommand('K', "kick", false);
                Assert.True(GHKeyBindingFile.WriteKeyBindingsFile(kb, e, "\r\n"));
                byte[] bytes = File.ReadAllBytes(kb);
                Assert.NotEqual(0xEF, bytes[0]);
                Assert.Equal(Header + "\r\nBINDINGS=K:kick\r\n", Encoding.UTF8.GetString(bytes));
                Assert.True(GHKeyBindingFile.ReadKeyBindingsFile(kb, Catalog).Bindings.ContentEquals(e));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ReadAll_MissingFilesReadAsEmpty()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(Path.Combine(dir, GHKeyBindingFile.OptionsFileName),
                    Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName), Path.Combine(dir, GHKeyBindingFile.KeymapFileName), Catalog);
                Assert.True(r.Succeeded);
                Assert.Null(r.FailedFileName);
                Assert.Empty(r.OptionsFile.Items);
                Assert.True(r.KeyBindings.Bindings.IsEmpty);
                Assert.Empty(r.Keymap.Entries);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ReadAll_NamesTheFileThatCannotBeRead()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                File.WriteAllText(kb, "BINDINGS=K:kick\r\n");
                using (FileStream locked = new FileStream(kb, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(Path.Combine(dir, GHKeyBindingFile.OptionsFileName), kb,
                        Path.Combine(dir, GHKeyBindingFile.KeymapFileName), Catalog);
                    Assert.False(r.Succeeded);
                    Assert.Equal(GHKeyBindingFile.KeyBindingsFileName, r.FailedFileName);
                    Assert.False(string.IsNullOrEmpty(r.FailureMessage));
                    Assert.Null(r.KeyBindings);
                    Assert.Null(r.Keymap);
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ReadAll_RetriesAFileThatIsReleasedSoon()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                File.WriteAllText(kb, "BINDINGS=K:kick\r\n");
                FileStream locked = new FileStream(kb, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                int waits = 0;
                try
                {
                    GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(Path.Combine(dir, GHKeyBindingFile.OptionsFileName), kb,
                        Path.Combine(dir, GHKeyBindingFile.KeymapFileName), Catalog, retry =>
                        {
                            waits++;
                            locked.Dispose();
                        });
                    Assert.True(r.Succeeded, r.FailureMessage);
                    Assert.Equal(1, waits);
                    string target;
                    Assert.True(r.KeyBindings.Bindings.TryGetCommand('K', out target));
                    Assert.Equal("kick", target);
                }
                finally
                {
                    locked.Dispose();
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Writers_KeepThePreviousFileAtTheBackupPath()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                File.WriteAllText(kb, "BINDINGS=K:nosuchcommand\r\n");
                GHEngineBindings e = new GHEngineBindings();
                e.SetCommand('K', "kick", false);
                Assert.True(GHKeyBindingFile.WriteKeyBindingsFile(kb, e, "\r\n", kb + GHKeyBindingFile.BackupSuffix));
                Assert.Equal("BINDINGS=K:nosuchcommand\r\n", File.ReadAllText(kb + GHKeyBindingFile.BackupSuffix));
                Assert.Contains("K:kick", File.ReadAllText(kb));

                string km = Path.Combine(dir, GHKeyBindingFile.KeymapFileName);
                File.WriteAllText(km, "KEYMAP=old\r\n");
                List<GHKeyMapEntry> entries = new List<GHKeyMapEntry> { new GHKeyMapEntry(KeyBindingTestData.Key('K'), GHKeyTarget.FromName("kick")) };
                Assert.True(GHKeyBindingFile.WriteKeymapFile(km, entries, "\r\n", km + GHKeyBindingFile.BackupSuffix));
                Assert.Equal("KEYMAP=old\r\n", File.ReadAllText(km + GHKeyBindingFile.BackupSuffix));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ReadAll_ReportsALineTheReaderDropped()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                File.WriteAllText(kb, "BINDINGS=K:nosuchcommand\r\n");
                GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(Path.Combine(dir, GHKeyBindingFile.OptionsFileName), kb,
                    Path.Combine(dir, GHKeyBindingFile.KeymapFileName), Catalog);
                Assert.True(r.Succeeded);
                Assert.True(r.KeyBindings.NeedsRewrite);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /* The reset the screen saves leaves both files with their header alone; DeleteFiles removes them and their
           backups, and nothing is left to save that would write them again */
        [Fact]
        public void DeleteFiles_AfterASavedResetLeavesNothingToSave()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string options = Path.Combine(dir, GHKeyBindingFile.OptionsFileName);
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                string km = Path.Combine(dir, GHKeyBindingFile.KeymapFileName);
                File.WriteAllText(options, "OPTIONS=color\n");
                GHEngineBindings e = new GHEngineBindings();
                e.SetCommand('K', "kick", false);
                GHKeyBindingFile.WriteKeyBindingsFile(kb, e, "\n");
                GHKeyBindingFile.WriteKeymapFile(km, new List<GHKeyMapEntry> { new GHKeyMapEntry(KeyBindingTestData.F(5), GHKeyTarget.FromName("search")) }, "\n");
                File.WriteAllText(kb + GHKeyBindingFile.BackupSuffix, "old");

                GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(options, kb, km, Catalog);
                GHKeyBindingEditor ed = new GHKeyBindingEditor(Catalog, r.OptionsFile, r.KeyBindings.Bindings, r.Keymap.Entries, true, false, false, null);
                Assert.True(ed.ResetAll().Succeeded);
                GHKeyBindingFile.WriteKeyBindingsFile(kb, ed.EngineBindings, "\n");
                GHKeyBindingFile.WriteKeymapFile(km, ed.FrontendEntries, "\n");
                ed.MarkSaved();
                Assert.Equal(Header + "\n", File.ReadAllText(kb));
                Assert.Equal(Header + "\n", File.ReadAllText(km));

                string[] paths = { kb, kb + GHKeyBindingFile.BackupSuffix, km, km + GHKeyBindingFile.BackupSuffix };
                Assert.Empty(GHKeyBindingFile.DeleteFiles(paths, null));
                Assert.Equal(new string[] { options }, Directory.GetFiles(dir));
                Assert.False(ed.NeedsSave);
                Assert.True(GHKeyBindingFile.ReadAll(options, kb, km, Catalog).KeyBindings.Bindings.IsEmpty);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void DeleteFiles_ReportsAHeldFileAndDeletesTheRest()
        {
            /* Only Windows refuses to delete an open file */
            if (!OperatingSystem.IsWindows())
                return;
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                string km = Path.Combine(dir, GHKeyBindingFile.KeymapFileName);
                File.WriteAllText(kb, "");
                File.WriteAllText(km, "");
                List<string> diagnostics = new List<string>();
                using (new FileStream(kb, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Assert.Equal(new string[] { kb }, GHKeyBindingFile.DeleteFiles(new string[] { kb, km, null }, diagnostics));
                Assert.StartsWith(GHKeyBindingFile.KeyBindingsFileName + ": ", Assert.Single(diagnostics));
                Assert.True(File.Exists(kb));
                Assert.False(File.Exists(km));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /* ---------- macros.gnh ---------- */

        [Fact]
        public void Macros_RoundTrip()
        {
            GHMacroSet set = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest).With(MacroTestData.ShowTerrain);
            string text = GHKeyBindingFile.FormatMacrosText(set, "\r\n");
            Assert.Equal(Header + "\r\nMACRO=3f2a9c01:kick,dir.w:Kick west\r\nMACRO=0a0b0c0d:5*search,terrain:Show terrain\r\n", text);
            GHMacrosFileReadResult r = GHKeyBindingFile.ParseMacrosText(text);
            Assert.Empty(r.Diagnostics);
            Assert.False(r.NeedsRewrite);
            Assert.True(r.Macros.ContentEquals(set));
            Assert.Equal(Header + "\n", GHKeyBindingFile.FormatMacrosText(GHMacroSet.BuiltInOnly, "\n"));
            Assert.Empty(GHKeyBindingFile.ParseMacrosText(null).Macros.UserMacros);
        }

        [Fact]
        public void Macros_ReportWhatTheReaderDrops()
        {
            GHMacrosFileReadResult r = GHKeyBindingFile.ParseMacrosText("# comment\n\n"
                + "MACRO=3f2a9c01:kick,dir.w:Kick west\n"
                + "MACRO=damaged\n"
                + "KEYMAP=<f5>:kick\n"
                + "MACRO=3f2a9c01:search:Again\n"
                + "macro=00000001:frobnicate:From a newer version\n");
            Assert.True(r.NeedsRewrite);
            Assert.Equal(3, r.Diagnostics.Count);
            Assert.Equal("line 4: cannot be read: MACRO=damaged", r.Diagnostics[0]);
            Assert.StartsWith("line 5: ", r.Diagnostics[1]);
            Assert.StartsWith("line 6: ", r.Diagnostics[2]);
            Assert.Equal(2, r.Macros.UserMacros.Count);
            Assert.Equal("Kick west", r.Macros.Find("3f2a9c01").Name);
            Assert.Equal("frobnicate", r.Macros.Find("00000001").Steps[0].ToText());
        }

        [Fact]
        public void Macros_FileIsWrittenOnlyWhenThereIsSomethingToWrite()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, GHKeyBindingFile.MacrosFileName);
                Assert.Empty(GHKeyBindingFile.ReadMacrosFile(path).Macros.UserMacros);
                Assert.False(GHKeyBindingFile.WriteMacrosFile(path, GHMacroSet.BuiltInOnly, "\r\n"));
                Assert.False(File.Exists(path));

                GHMacroSet set = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest);
                Assert.True(GHKeyBindingFile.WriteMacrosFile(path, set, "\r\n"));
                Assert.True(GHKeyBindingFile.ReadMacrosFile(path).Macros.ContentEquals(set));

                string old = File.ReadAllText(path);
                Assert.True(GHKeyBindingFile.WriteMacrosFile(path, GHMacroSet.BuiltInOnly, "\r\n", path + GHKeyBindingFile.BackupSuffix));
                Assert.Equal(Header + "\r\n", File.ReadAllText(path));
                Assert.Equal(old, File.ReadAllText(path + GHKeyBindingFile.BackupSuffix));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void WriteFiles_AndReadAll_WithMacros()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string options = Path.Combine(dir, GHKeyBindingFile.OptionsFileName);
                string kb = Path.Combine(dir, GHKeyBindingFile.KeyBindingsFileName);
                string km = Path.Combine(dir, GHKeyBindingFile.KeymapFileName);
                string mc = Path.Combine(dir, GHKeyBindingFile.MacrosFileName);
                GHMacroSet set = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest);
                GHKeyMapEntry[] entries = { new GHKeyMapEntry(KeyBindingTestData.F(5), MacroTestData.KickWest.Target) };

                GHKeyBindingFile.WriteFiles(kb, null, null, km, entries, null, mc, null, null, "\n");
                Assert.False(File.Exists(mc));
                GHKeyBindingFile.WriteFiles(kb, null, null, km, entries, null, mc, set, null, "\n");
                Assert.False(File.Exists(kb));
                Assert.Contains("KEYMAP=<f5>:macro.3f2a9c01\n", File.ReadAllText(km));

                GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(options, kb, km, mc, Catalog);
                Assert.True(r.Succeeded, r.FailureMessage);
                Assert.True(r.Macros.Macros.ContentEquals(set));
                Assert.Equal(MacroTestData.KickWest.Target, Assert.Single(r.Keymap.Entries).Target);
                Assert.Empty(GHKeyBindingFile.ReadAll(options, kb, km, Catalog).Macros.Macros.UserMacros);

                /* A failure after macros.gnh leaves its new content */
                File.Delete(km);
                Directory.CreateDirectory(km);
                GHMacroSet more = set.With(MacroTestData.ShowTerrain);
                Assert.ThrowsAny<Exception>(() => GHKeyBindingFile.WriteFiles(kb, null, null, km, entries, null, mc, more, null, "\n"));
                Assert.True(GHKeyBindingFile.ReadMacrosFile(mc).Macros.ContentEquals(more));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ReadAll_NamesMacrosWhenItCannotBeRead()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ghkb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string mc = Path.Combine(dir, GHKeyBindingFile.MacrosFileName);
                File.WriteAllText(mc, "");
                using (FileStream locked = new FileStream(mc, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    GHKeyBindingFilesReadResult r = GHKeyBindingFile.ReadAll(null, null, null, mc, Catalog, retry => { });
                    Assert.False(r.Succeeded);
                    Assert.Equal(GHKeyBindingFile.MacrosFileName, r.FailedFileName);
                    Assert.NotNull(r.Keymap);
                    Assert.Null(r.Macros);
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
