using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers custom key binding templates: the file's text round-trips every kind of binding, the Movement keys, the
       saved time and a non-ASCII name; unreadable texts; the name rules, invisible characters in names and the first
       free name; replacing the NAME line; and the store in its own folder under the system temp directory: create,
       list order, save, rename, delete, a missing folder, an unreadable file, skipped file names and invalid ids.
       Sharing: export file names, import names, the count of left-out bindings, the import summary, the shared copy
       and importing its bytes. */
    public class GHKeyBindingUserTemplateTests : IDisposable
    {
        private readonly string _root;
        private readonly string _dir;

        public GHKeyBindingUserTemplateTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "GnollHackKeyTemplateTests", Guid.NewGuid().ToString("N"));
            _dir = Path.Combine(_root, "keytemplates");
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_root))
                    Directory.Delete(_root, true);
            }
            catch
            {
                /* Left for the system's temp cleanup */
            }
        }

        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static readonly DateTime Saved = new DateTime(2026, 12, 14, 18, 3, 11, DateTimeKind.Utc);

        private static IEnumerable<string> SystemNames()
        {
            foreach (GHKeyBindingTemplate t in GHKeyBindingTemplates.All)
                yield return t.DisplayName;
        }

        /* Commands, nothing, an internal key and a special key in the engine layer; names in every context, movement,
           a key code, an interface action and nothing in the frontend layer */
        private static GHKeyBindingSnapshot FullSnapshot(bool viKeys)
        {
            GHEngineBindings engine = new GHEngineBindings();
            engine.SetCommand('K', "kick", false);
            engine.SetCommand('x', GHKeyCode.NothingTargetName, false);
            engine.SetCommand(0x9F, "search", true);
            engine.SetSpecialKey("run", KeyBindingTestData.M('b'));

            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), GHKeyTarget.FromName("search")));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(6), GHKeyTarget.FromName("getpos.door.next")));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(7), GHKeyTarget.FromName("getdir.self")));
            GHKeyTarget north = GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step);
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.Key('w'), north));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(8), GHKeyTarget.FromKey(KeyBindingTestData.M('!'))));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(9), GHKeyTarget.FromGui(GHGuiAction.GameMenu)));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(11), GHKeyTarget.NothingTarget));
            return new GHKeyBindingSnapshot(viKeys, engine, frontend);
        }

        private static GHKeyBindingSnapshot SmallSnapshot()
        {
            GHEngineBindings engine = new GHEngineBindings();
            engine.SetCommand('K', "kick", false);
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), GHKeyTarget.FromName("search")));
            return new GHKeyBindingSnapshot(false, engine, frontend);
        }

        private static void AssertSameSnapshot(GHKeyBindingSnapshot expected, GHKeyBindingSnapshot actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.ViKeys, actual.ViKeys);
            Assert.True(expected.Engine.ContentEquals(actual.Engine));
            Assert.Equal(GHKeyBindingFile.FormatKeyBindingsText(expected.Engine, "\n"),
                GHKeyBindingFile.FormatKeyBindingsText(actual.Engine, "\n"));
            Assert.Equal(GHKeyBindingFile.FormatKeymapText(expected.Frontend, "\n"),
                GHKeyBindingFile.FormatKeymapText(actual.Frontend, "\n"));
        }

        private static GHKeyBindingUserTemplate Template(string id, string name)
        {
            return new GHKeyBindingUserTemplate(id, name, Saved, SmallSnapshot());
        }

        private static string Validate(List<GHKeyBindingUserTemplate> existing, string name, string exceptId,
            out string trimmed)
        {
            return GHKeyBindingUserTemplateFile.ValidateName(name, existing, SystemNames(), exceptId, out trimmed);
        }

        private static string Id(char c)
        {
            return new string(c, GHKeyBindingUserTemplateStore.IdLength);
        }

        /* ---------- File text ---------- */

        [Fact]
        public void Format_ThenParse_RoundTrips()
        {
            foreach (bool viKeys in new bool[] { false, true })
            {
                GHKeyBindingSnapshot snapshot = FullSnapshot(viKeys);
                string name = "Näppäimet Åå ⚔";
                string text = GHKeyBindingUserTemplateFile.Format(name, Saved, snapshot, "\r\n");
                Assert.Contains("SAVED=2026-12-14T18:03:11Z\r\n", text);
                Assert.Contains("VIKEYS=" + (viKeys ? "1" : "0") + "\r\n", text);
                Assert.Contains("BINDINGS=159:search\r\n", text);

                string parsedName;
                DateTime? saved;
                GHKeyBindingSnapshot parsed;
                List<string> diagnostics = new List<string>();
                Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out parsedName, out saved, out parsed,
                    diagnostics));
                Assert.Empty(diagnostics);
                Assert.Equal(name, parsedName);
                Assert.True(saved.HasValue);
                Assert.Equal(Saved, saved.Value);
                Assert.Equal(DateTimeKind.Utc, saved.Value.Kind);
                AssertSameSnapshot(snapshot, parsed);
                Assert.Equal(0x9F, parsed.Engine.InternalKeyOf("search"));
                Assert.Equal(7, parsed.Frontend.Count);
            }
        }

        [Fact]
        public void Format_LeavesOutTheInnerHeaders()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, FullSnapshot(false), "\n");
            Assert.DoesNotContain(GHKeyBindingFile.HeaderComment, text);
            int comments = 0;
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("#", StringComparison.Ordinal))
                    comments++;
            }
            Assert.Equal(1, comments);
            Assert.StartsWith(GHKeyBindingUserTemplateFile.HeaderComment + "\nVERSION=1\nNAME=Mine\n", text);
        }

        [Fact]
        public void Parse_OtherVersionOrNoNameIsUnreadable()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            List<string> diagnostics = new List<string>();

            Assert.False(GHKeyBindingUserTemplateFile.TryParse(text.Replace("VERSION=1", "VERSION=2"), Catalog, out name,
                out saved, out snapshot, diagnostics));
            Assert.Null(name);
            Assert.Null(snapshot);
            Assert.NotEmpty(diagnostics);

            Assert.False(GHKeyBindingUserTemplateFile.TryParse(text.Replace("NAME=Mine\n", ""), Catalog, out name,
                out saved, out snapshot, null));
            Assert.Null(name);
            Assert.Null(snapshot);

            Assert.False(GHKeyBindingUserTemplateFile.TryParse(text.Replace("NAME=Mine", "NAME=   "), Catalog, out name,
                out saved, out snapshot, null));
            Assert.False(GHKeyBindingUserTemplateFile.TryParse(null, Catalog, out name, out saved, out snapshot, null));
        }

        [Fact]
        public void Parse_MissingSavedIsNull()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n")
                .Replace("SAVED=2026-12-14T18:03:11Z\n", "");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out snapshot, null));
            Assert.Equal("Mine", name);
            Assert.False(saved.HasValue);
            AssertSameSnapshot(SmallSnapshot(), snapshot);
        }

        /* ---------- Names ---------- */

        [Fact]
        public void ValidateName_Rules()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            existing.Add(Template(Id('a'), "Mine"));
            existing.Add(new GHKeyBindingUserTemplate(Id('b'), null, Saved, null));
            string trimmed;

            Assert.Equal("Type a name for the preset.", Validate(existing, "", null, out trimmed));
            Assert.Equal("Type a name for the preset.", Validate(existing, "   ", null, out trimmed));
            Assert.Equal("Type a name for the preset.", Validate(existing, null, null, out trimmed));
            Assert.Equal("Use at most 40 characters.", Validate(existing, new string('x', 41), null, out trimmed));
            Assert.Null(Validate(existing, " " + new string('x', 40) + " ", null, out trimmed));
            Assert.Equal(new string('x', 40), trimmed);
            Assert.Null(Validate(existing, "a\tb", null, out trimmed));
            Assert.Equal("ab", trimmed);
            Assert.Equal("A preset named \"Mine\" already exists.", Validate(existing, " mINE ", null, out trimmed));
            Assert.Null(Validate(existing, " mINE ", Id('a'), out trimmed));
            Assert.Equal("mINE", trimmed);
            Assert.Equal("\"WASD\" is the name of a built-in preset.", Validate(existing, "wasd", null, out trimmed));
            Assert.Equal("\"Vi-keys (classic NetHack)\" is the name of a built-in preset.",
                Validate(existing, "vi-KEYS (classic nethack)", Id('a'), out trimmed));
            Assert.Null(Validate(existing, "  Laptop  ", null, out trimmed));
            Assert.Equal("Laptop", trimmed);
        }

        [Fact]
        public void FirstFreeName_SkipsTakenNames()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("My preset", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
            existing.Add(Template(Id('a'), "My preset"));
            Assert.Equal("My preset 2", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
            existing.Add(Template(Id('b'), "my PRESET 2"));
            Assert.Equal("My preset 3", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
        }

        [Fact]
        public void FirstFreeCopyName_AddsCopyAndThenANumber()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("WASD copy", GHKeyBindingUserTemplateFile.FirstFreeCopyName("WASD", existing, SystemNames()));
            existing.Add(Template(Id('a'), "wasd COPY"));
            Assert.Equal("WASD copy 2", GHKeyBindingUserTemplateFile.FirstFreeCopyName("WASD", existing, SystemNames()));
            existing.Add(Template(Id('b'), "WASD copy 2"));
            Assert.Equal("WASD copy 3", GHKeyBindingUserTemplateFile.FirstFreeCopyName("WASD", existing, SystemNames()));
            Assert.Equal("Mine copy", GHKeyBindingUserTemplateFile.FirstFreeCopyName("  Mine ", existing, SystemNames()));
        }

        [Fact]
        public void FirstFreeCopyName_ShortensTheSourceAndKeepsTheSuffix()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            string source = new string('x', 40);
            string name = GHKeyBindingUserTemplateFile.FirstFreeCopyName(source, existing, SystemNames());
            Assert.Equal(new string('x', 35) + " copy", name);
            Assert.Equal(GHKeyBindingUserTemplateFile.MaxNameLength, name.Length);

            existing.Add(Template(Id('a'), name));
            name = GHKeyBindingUserTemplateFile.FirstFreeCopyName(source, existing, SystemNames());
            Assert.Equal(new string('x', 33) + " copy 2", name);

            /* A space left at the cut is trimmed */
            string spaced = new string('x', 34) + " yyyyy";
            Assert.Equal(new string('x', 34) + " copy",
                GHKeyBindingUserTemplateFile.FirstFreeCopyName(spaced, new List<GHKeyBindingUserTemplate>(), SystemNames()));
        }

        [Fact]
        public void FirstFreeCopyName_DoesNotSplitASurrogatePair()
        {
            /* U+1F5E1 is a surrogate pair: the cut goes before it or after it, never between its halves */
            string dagger = char.ConvertFromUtf32(0x1F5E1);
            string source = new string('x', 34) + dagger + "zzz";
            string name = GHKeyBindingUserTemplateFile.FirstFreeCopyName(source, new List<GHKeyBindingUserTemplate>(),
                SystemNames());
            Assert.Equal(new string('x', 34) + " copy", name);
            Assert.False(char.IsHighSurrogate(name[33]));
            Assert.True(name.Length <= GHKeyBindingUserTemplateFile.MaxNameLength);

            source = new string('x', 33) + dagger + "zzz";
            name = GHKeyBindingUserTemplateFile.FirstFreeCopyName(source, new List<GHKeyBindingUserTemplate>(), SystemNames());
            Assert.Equal(new string('x', 33) + dagger + " copy", name);
        }

        /* ---------- Store ---------- */

        [Fact]
        public void IsValidId_TakesLowerCaseHexOnly()
        {
            Assert.True(GHKeyBindingUserTemplateStore.IsValidId(Guid.NewGuid().ToString("N")));
            Assert.True(GHKeyBindingUserTemplateStore.IsValidId(Id('0')));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(Id('A')));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(Id('g')));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(new string('a', 31)));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(new string('a', 33)));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(""));
            Assert.False(GHKeyBindingUserTemplateStore.IsValidId(null));
        }

        [Fact]
        public void Store_CreateAndListByName()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate beta = store.Create("beta", SmallSnapshot());
            GHKeyBindingUserTemplate alpha = store.Create(" Alpha ", FullSnapshot(true));
            GHKeyBindingUserTemplate alpha2 = store.Create("alpha 2", SmallSnapshot());

            Assert.True(GHKeyBindingUserTemplateStore.IsValidId(beta.Id));
            Assert.Equal("Alpha", alpha.Name);
            Assert.True(File.Exists(Path.Combine(_dir, alpha.Id + GHKeyBindingUserTemplateStore.FileExtension)));

            List<string> diagnostics = new List<string>();
            List<GHKeyBindingUserTemplate> list = store.List(diagnostics);
            Assert.Empty(diagnostics);
            Assert.Equal(3, list.Count);
            Assert.Equal("Alpha", list[0].Name);
            Assert.Equal("alpha 2", list[1].Name);
            Assert.Equal("beta", list[2].Name);
            Assert.True(list[0].IsReadable);
            Assert.Equal(alpha.Id, list[0].Id);
            Assert.Equal(alpha.SavedUtc, list[0].SavedUtc);
            AssertSameSnapshot(FullSnapshot(true), list[0].Snapshot);
            Assert.Equal(alpha2.Id, list[1].Id);

            GHKeyBindingUserTemplate found = store.Find(beta.Id, null);
            Assert.Equal("beta", found.Name);
            AssertSameSnapshot(SmallSnapshot(), found.Snapshot);
            Assert.Null(store.Find(Id('c'), null));
        }

        [Fact]
        public void Store_SaveKeepsTheNameAndMovesSaved()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string path = Path.Combine(_dir, t.Id + GHKeyBindingUserTemplateStore.FileExtension);
            DateTime old = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            File.WriteAllText(path, GHKeyBindingUserTemplateFile.Format("Mine", old, SmallSnapshot(), "\n"));

            store.Save(t.Id, FullSnapshot(false));
            GHKeyBindingUserTemplate saved = store.Find(t.Id, null);
            Assert.Equal("Mine", saved.Name);
            Assert.True(saved.SavedUtc > old);
            AssertSameSnapshot(FullSnapshot(false), saved.Snapshot);
        }

        [Fact]
        public void Store_RenameKeepsTheSnapshotAndSaved()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string path = Path.Combine(_dir, t.Id + GHKeyBindingUserTemplateStore.FileExtension);
            File.WriteAllText(path, GHKeyBindingUserTemplateFile.Format("Mine", Saved, FullSnapshot(true), "\n"));

            store.Rename(t.Id, " Laptop ");
            GHKeyBindingUserTemplate renamed = store.Find(t.Id, null);
            Assert.Equal("Laptop", renamed.Name);
            Assert.Equal(Saved, renamed.SavedUtc);
            AssertSameSnapshot(FullSnapshot(true), renamed.Snapshot);
            Assert.Single(store.List(null));
        }

        [Fact]
        public void Store_Delete()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            store.Delete(t.Id);
            Assert.False(File.Exists(Path.Combine(_dir, t.Id + GHKeyBindingUserTemplateStore.FileExtension)));
            Assert.Empty(store.List(null));
            store.Delete(t.Id);
        }

        [Fact]
        public void Store_MissingFolderListsEmpty()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            Assert.False(Directory.Exists(_dir));
            Assert.Empty(store.List(new List<string>()));
            Assert.Null(store.Find(Id('a'), null));
        }

        [Fact]
        public void Store_ListsAnUnreadableFile()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, Id('a') + ".gnh"), "garbage\nVERSION=1\n");
            string newer = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n");
            File.WriteAllText(Path.Combine(_dir, Id('b') + ".gnh"), newer.Replace("VERSION=1", "VERSION=2"));
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate readable = store.Create("Zed", SmallSnapshot());

            List<string> diagnostics = new List<string>();
            List<GHKeyBindingUserTemplate> list = store.List(diagnostics);
            Assert.Equal(3, list.Count);
            Assert.Equal(readable.Id, list[0].Id);
            Assert.False(list[1].IsReadable);
            Assert.Null(list[1].Name);
            Assert.Null(list[1].Snapshot);
            Assert.Equal(Id('a'), list[1].Id);
            Assert.False(list[2].IsReadable);
            Assert.Equal(Id('b'), list[2].Id);
            Assert.NotEmpty(diagnostics);

            Assert.Throws<InvalidDataException>(() => store.Save(Id('a'), SmallSnapshot()));
            Assert.Throws<InvalidDataException>(() => store.Rename(Id('b'), "Other"));
            store.Delete(Id('a'));
            Assert.Equal(2, store.List(null).Count);
        }

        [Fact]
        public void Store_MissingSavedFallsBackToTheFileTime()
        {
            Directory.CreateDirectory(_dir);
            string path = Path.Combine(_dir, Id('c') + ".gnh");
            File.WriteAllText(path, GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n")
                .Replace("SAVED=2026-12-14T18:03:11Z\n", ""));
            DateTime fileTime = new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, fileTime);

            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            List<GHKeyBindingUserTemplate> list = store.List(null);
            Assert.Single(list);
            Assert.True(list[0].IsReadable);
            Assert.Equal(fileTime, list[0].SavedUtc);
        }

        [Fact]
        public void Store_SkipsOtherFileNames()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string text = GHKeyBindingUserTemplateFile.Format("Other", Saved, SmallSnapshot(), "\n");
            File.WriteAllText(Path.Combine(_dir, "foo.gnh"), text);
            File.WriteAllText(Path.Combine(_dir, Id('A') + ".gnh"), text);
            File.WriteAllText(Path.Combine(_dir, Id('d') + ".gnh.1234abcd.tmp"), text);
            File.WriteAllText(Path.Combine(_dir, Id('e') + ".gnh.bak"), text);
            File.WriteAllText(Path.Combine(_dir, Id('f') + ".txt"), text);

            List<GHKeyBindingUserTemplate> list = store.List(null);
            Assert.Single(list);
            Assert.Equal(t.Id, list[0].Id);
        }

        [Fact]
        public void Store_InvalidIdThrows()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            Assert.Throws<ArgumentException>(() => store.Find("foo", null));
            Assert.Throws<ArgumentException>(() => store.Find(null, null));
            string outside = ".." + Path.DirectorySeparatorChar + Id('a');
            Assert.Throws<ArgumentException>(() => store.Save(outside, SmallSnapshot()));
            Assert.Throws<ArgumentException>(() => store.Rename(Id('A'), "Mine"));
            Assert.Throws<ArgumentException>(() => store.Delete(Id('a') + ".gnh"));
            Assert.False(Directory.Exists(_dir));
        }

        /* ---------- Sharing: names ---------- */

        private const string Emoji = "😀";

        private static string ImportName(List<GHKeyBindingUserTemplate> existing, string name)
        {
            return GHKeyBindingUserTemplateFile.ImportName(name, existing, SystemNames());
        }

        [Fact]
        public void ExportFileName_ReplacesForbiddenAndControlCharacters()
        {
            Assert.Equal("Laptop.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("Laptop"));
            Assert.Equal("a_b_c_d_e_f_g_h_i_j.gnhkeys",
                GHKeyBindingUserTemplateFile.ExportFileName("a\\b/c:d*e?f\"g<h>i|j"));
            Assert.Equal("a_b_c.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("a\tb\u0001c"));
            Assert.Equal("___.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("***"));
            Assert.Equal("Näppäimet ⚔.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("Näppäimet ⚔"));
        }

        [Fact]
        public void ExportFileName_TrimsDotsAndSpacesAtTheEnds()
        {
            Assert.Equal("My keys.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(" .. My keys. . "));
            Assert.Equal("a.b.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("a.b"));
            Assert.Equal("preset.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(" . . "));
            Assert.Equal("preset.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(""));
            Assert.Equal("preset.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(null));
        }

        [Fact]
        public void ExportFileName_CutsWithoutSplittingASurrogatePair()
        {
            Assert.Equal(60, GHKeyBindingUserTemplateFile.MaxExportFileNameLength);
            Assert.Equal(new string('x', 60) + ".gnhkeys",
                GHKeyBindingUserTemplateFile.ExportFileName(new string('x', 70)));
            Assert.Equal(new string('x', 59) + ".gnhkeys",
                GHKeyBindingUserTemplateFile.ExportFileName(new string('x', 59) + Emoji + "yyy"));
            Assert.Equal(new string('x', 58) + Emoji + ".gnhkeys",
                GHKeyBindingUserTemplateFile.ExportFileName(new string('x', 58) + Emoji + "y"));
        }

        [Fact]
        public void ExportFileName_PrefixesWindowsDeviceNames()
        {
            Assert.Equal("_con.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("con"));
            Assert.Equal("_LPT1.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("LPT1"));
            Assert.Equal("_Com9.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("Com9"));
            Assert.Equal("_nul.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(" nul. "));
            Assert.Equal("_PRN.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("PRN"));
            Assert.Equal("_aux.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("aux"));
            Assert.Equal("CONSOLE.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("CONSOLE"));
            Assert.Equal("COM10.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("COM10"));
            Assert.Equal("_LPT0.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("LPT0"));
        }

        [Fact]
        public void ImportName_CleansTheName()
        {
            List<GHKeyBindingUserTemplate> none = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("Laptop", ImportName(none, "  Lap\ttop\u0001 "));
            Assert.Equal("Laptop (2)", ImportName(none, "Laptop (2)"));
            Assert.Equal("Laptop (12)", ImportName(none, "Laptop (12) "));
            Assert.Equal("Laptop (2) (3)", ImportName(none, "Laptop (2) (3)"));
            Assert.Equal("Laptop (x)", ImportName(none, "Laptop (x)"));
            Assert.Equal("Laptop ()", ImportName(none, "Laptop ()"));
            Assert.Equal("Laptop(2)", ImportName(none, "Laptop(2)"));
            Assert.Equal("(2)", ImportName(none, " (2)"));
        }

        [Fact]
        public void ImportName_EmptyGivesTheDefault()
        {
            List<GHKeyBindingUserTemplate> none = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("Imported preset", GHKeyBindingUserTemplateFile.DefaultImportName);
            Assert.Equal("Imported preset", ImportName(none, ""));
            Assert.Equal("Imported preset", ImportName(none, "   "));
            Assert.Equal("Imported preset", ImportName(none, "\t\u0001"));
            Assert.Equal("Imported preset", ImportName(none, null));
            Assert.Equal("Imported preset", GHKeyBindingUserTemplateFile.ImportName("", null, null));
        }

        [Fact]
        public void ImportName_CutsWithoutSplittingASurrogatePair()
        {
            List<GHKeyBindingUserTemplate> none = new List<GHKeyBindingUserTemplate>();
            Assert.Equal(new string('x', 40), ImportName(none, new string('x', 45)));
            Assert.Equal(new string('x', 39), ImportName(none, new string('x', 39) + Emoji));
            Assert.Equal(new string('x', 38) + Emoji, ImportName(none, new string('x', 38) + Emoji));
            Assert.Equal(new string('x', 39), ImportName(none, new string('x', 39) + " abc"));
        }

        [Fact]
        public void ImportName_NumbersATakenName()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            existing.Add(Template(Id('a'), "Laptop"));
            existing.Add(new GHKeyBindingUserTemplate(Id('b'), null, Saved, null));

            Assert.Equal("Laptop (2)", ImportName(existing, "Laptop"));
            Assert.Equal("lAPTOP (2)", ImportName(existing, "lAPTOP"));
            Assert.Equal("Laptop (5)", ImportName(existing, "Laptop (5)"));
            existing.Add(Template(Id('c'), "laptop (2)"));
            Assert.Equal("Laptop (3)", ImportName(existing, "Laptop (2)"));
            Assert.Equal("Desk", ImportName(existing, "Desk"));

            Assert.Equal("wasd (2)", ImportName(existing, "wasd"));
            existing.Add(Template(Id('d'), "WASD (2)"));
            Assert.Equal("wasd (3)", ImportName(existing, "wasd"));
        }

        [Fact]
        public void ImportName_ANumberedNameStillFits()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            string full = new string('y', 40);
            existing.Add(Template(Id('a'), full));
            string numbered = ImportName(existing, full);
            Assert.Equal(new string('y', 36) + " (2)", numbered);
            Assert.Equal(40, numbered.Length);

            string spaced = new string('a', 35) + " bbbb";
            existing.Add(Template(Id('b'), spaced));
            Assert.Equal(new string('a', 35) + " (2)", ImportName(existing, spaced));

            string pair = new string('x', 35) + Emoji + "zzz";
            existing.Add(Template(Id('c'), pair));
            Assert.Equal(new string('x', 35) + " (2)", ImportName(existing, pair));

            int n;
            for (n = 2; n <= 9; n++)
                existing.Add(Template(Guid.NewGuid().ToString("N"), new string('y', 36) + " (" + n + ")"));
            string tenth = ImportName(existing, full);
            Assert.Equal(new string('y', 35) + " (10)", tenth);
            Assert.Equal(40, tenth.Length);

            string trimmed;
            Assert.Null(Validate(existing, tenth, null, out trimmed));
        }

        /* ---------- Names: invisible characters ---------- */

        /* U+E0041 TAG LATIN CAPITAL LETTER A, a format character outside the Basic Multilingual Plane */
        private const string Tag = "\uDB40\uDC41";

        /* A family emoji: two people joined by U+200D */
        private const string Family = "\uD83D\uDC68\u200D\uD83D\uDC69";

        [Fact]
        public void CleanName_RemovesInvisibleCharacters()
        {
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\u200Bb"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\u202Eb"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("\u2066a\u2067\u2068b\u2069"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\u00ADb\uFEFF"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\u2028b\u2029"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\tb"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\uD800b"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\uDC00b"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a\u034Fb\u3164"));
            Assert.Equal("ab", GHKeyBindingUserTemplateFile.CleanName("a" + Tag + "b"));
            Assert.Equal(Family, GHKeyBindingUserTemplateFile.CleanName(Family));
            Assert.Equal("\u2694\uFE0F", GHKeyBindingUserTemplateFile.CleanName("\u2694\uFE0F"));
            Assert.Equal("Mine", GHKeyBindingUserTemplateFile.CleanName(" \u200DMine\u200C "));
            Assert.Equal("", GHKeyBindingUserTemplateFile.CleanName("\uFE0F\u200D"));
            Assert.Equal("", GHKeyBindingUserTemplateFile.CleanName(" \u200B "));
            Assert.Equal("", GHKeyBindingUserTemplateFile.CleanName(null));
        }

        [Fact]
        public void NamesEqual_IgnoresJoinersAndCase()
        {
            Assert.True(GHKeyBindingUserTemplateFile.NamesEqual("WASD\u200D", "wasd"));
            Assert.True(GHKeyBindingUserTemplateFile.NamesEqual("WASD\uFE0F", "wasd"));
            Assert.True(GHKeyBindingUserTemplateFile.NamesEqual("WASD" + Tag, "wasd"));
            Assert.True(GHKeyBindingUserTemplateFile.NamesEqual("W\u200DASD", "WASD"));
            Assert.False(GHKeyBindingUserTemplateFile.NamesEqual("Mine", "Mine 2"));
        }

        [Fact]
        public void ValidateName_InvisibleLookalikes()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            existing.Add(Template(Id('a'), "Mine"));
            string trimmed;
            Assert.Equal("\"WASD\" is the name of a built-in preset.",
                Validate(existing, "WASD\u200B", null, out trimmed));
            Assert.Equal("A preset named \"Mine\" already exists.",
                Validate(existing, "\u202EMine", null, out trimmed));
            Assert.Equal("Type a name for the preset.", Validate(existing, "\u200B\u200D", null, out trimmed));
        }

        [Fact]
        public void ImportName_InvisibleLookalikeIsNumbered()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("WASD (2)", ImportName(existing, "\u202EWASD\u200B"));
            existing.Add(Template(Id('a'), "Foo (2)"));
            Assert.Equal("Foo", ImportName(existing, "Foo\u200D (2)"));
        }

        [Fact]
        public void Format_NormalizesTheName()
        {
            string text = GHKeyBindingUserTemplateFile.Format(" A\tB ", Saved, SmallSnapshot(), "\n");
            Assert.Contains("\nNAME=AB\n", text);
            Assert.Throws<ArgumentException>(() => GHKeyBindingUserTemplateFile.Format("\u200B", Saved, SmallSnapshot(),
                "\n"));
        }

        [Fact]
        public void TryParse_NormalizesTheName()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;

            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text.Replace("NAME=Mine", "NAME=A\tB"), Catalog, out name,
                out saved, out snapshot, null));
            Assert.Equal("AB", name);
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text.Replace("NAME=Mine", "NAME=" + new string('x', 50)),
                Catalog, out name, out saved, out snapshot, null));
            Assert.Equal(new string('x', 40), name);
            Assert.False(GHKeyBindingUserTemplateFile.TryParse(text.Replace("NAME=Mine", "NAME=\u200B"), Catalog,
                out name, out saved, out snapshot, null));
            Assert.Null(name);
        }

        [Fact]
        public void TryParse_SavedMustBeExact()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n")
                .Replace("SAVED=2026-12-14T18:03:11Z", "SAVED=12/14/2026");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out snapshot, null));
            Assert.Equal("Mine", name);
            Assert.False(saved.HasValue);
        }

        /* ---------- Replacing the name line ---------- */

        private static string ReplaceName(string text, string name)
        {
            return GHKeyBindingUserTemplateFile.ReplaceName(text, name);
        }

        [Fact]
        public void ReplaceName_Rules()
        {
            Assert.Equal("# c\r\nVERSION=1\r\nNAME=New\r\nX=1\r\n",
                ReplaceName("# c\r\nVERSION=1\r\nNAME=Old\r\nX=1\r\n", "New"));
            Assert.Equal("VERSION=1\nNAME=New\nX=1\n", ReplaceName("VERSION=1\nname=Old\nX=1\nNAME=Other", "New"));
            Assert.Equal("VERSION=1\r\nNAME=New\nX=1", ReplaceName("VERSION=1\r\n  NAME=Old  \nX=1", "New"));
            Assert.Equal("# c\nVERSION=1\nNAME=New\nX=1\n", ReplaceName("# c\nVERSION=1\nX=1\n", "New"));
            Assert.Equal("# c\r\nVERSION=1\r\nNAME=New\r\n", ReplaceName("# c\r\nVERSION=1", "New"));
            Assert.Equal("\n# c\n# d\nNAME=New\nX=1\n", ReplaceName("\n# c\n# d\nX=1\n", "New"));
            Assert.Equal("NAME=New\n", ReplaceName("", "New"));

            Assert.Throws<ArgumentNullException>(() => ReplaceName(null, "New"));
            Assert.Throws<ArgumentException>(() => ReplaceName("NAME=Old\n", ""));
            Assert.Throws<ArgumentException>(() => ReplaceName("NAME=Old\n", " New"));
            Assert.Throws<ArgumentException>(() => ReplaceName("NAME=Old\n", "a\u200Bb"));
        }

        /* ---------- Sharing: left-out bindings ---------- */

        [Fact]
        public void TryParse_CountsLeftOutBindingsOnly()
        {
            string plain = GHKeyBindingUserTemplateFile.Format("Mine", Saved, FullSnapshot(true), "\n");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            int skipped;
            List<string> diagnostics = new List<string>();
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(plain, Catalog, out name, out saved, out snapshot,
                diagnostics, out skipped));
            Assert.Equal(0, skipped);
            Assert.Empty(diagnostics);

            string text = plain
                + "BINDINGS=k:frobnicate\n"
                + "KEYMAP=w\n"
                + "VIKEYS=x\n"
                + "# a comment\n"
                + "FOO=bar\n";
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out snapshot,
                diagnostics, out skipped));
            Assert.Equal(2, skipped);
            Assert.Equal(3, diagnostics.Count);
            Assert.Equal("Mine", name);
            AssertSameSnapshot(FullSnapshot(true), snapshot);

            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out snapshot, null,
                out skipped));
            Assert.Equal(2, skipped);

            Assert.False(GHKeyBindingUserTemplateFile.TryParse(text.Replace("VERSION=1", "VERSION=2"), Catalog,
                out name, out saved, out snapshot, null, out skipped));
            Assert.Equal(0, skipped);
        }

        /* ---------- Sharing: import summary ---------- */

        private static string Summary(string[] imported, KeyValuePair<string, int>[] skipped, string[] failed,
            string[] notTemplates, int limitRefused)
        {
            return GHKeyBindingImportSummary.Text(imported, skipped, failed, notTemplates, limitRefused);
        }

        private static string[] Names(string prefix, int count)
        {
            string[] names = new string[count];
            int i;
            for (i = 0; i < count; i++)
                names[i] = prefix + i;
            return names;
        }

        private static KeyValuePair<string, int> Skip(string name, int count)
        {
            return new KeyValuePair<string, int>(name, count);
        }

        [Fact]
        public void Summary_Imports()
        {
            Assert.Equal("", Summary(null, null, null, null, 0));
            Assert.Equal("", Summary(new string[0], new KeyValuePair<string, int>[0], new string[0], new string[0], 0));
            Assert.Equal("Imported \"Laptop (2)\".", Summary(new[] { "Laptop (2)" }, null, null, null, 0));
            Assert.Equal("Imported 2 presets: \"A\" and \"B\".", Summary(new[] { "A", "B" }, null, null, null, 0));
            Assert.Equal("Imported 3 presets: \"A\", \"B\" and \"C\".",
                Summary(new[] { "A", "B", "C" }, null, null, null, 0));
            Assert.Equal("Imported 12 presets: \"A\", \"B\", \"C\" and 9 more.",
                Summary(new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L" }, null, null, null, 0));
        }

        [Fact]
        public void Summary_SkippedBindings()
        {
            Assert.Equal("2 of the bindings in \"Laptop (2)\" were left out because this version of GnollHack cannot "
                + "use them.", Summary(null, new[] { Skip("Laptop (2)", 2), Skip("Desk", 0) }, null, null, 0));
            Assert.Equal("1 of the bindings in \"Desk\" were left out because this version of GnollHack cannot use "
                + "them.", Summary(null, new[] { Skip("Desk", 1) }, null, null, 0));
            Assert.Equal("Some bindings were left out of 3 presets because this version of GnollHack cannot use "
                + "them.", Summary(null, new[] { Skip("A", 1), Skip("B", 0), Skip("C", 4), Skip("D", 2) }, null,
                null, 0));
            Assert.Equal("", Summary(null, new[] { Skip("A", 0) }, null, null, 0));
        }

        [Fact]
        public void Summary_FilesNotImported()
        {
            Assert.Equal("\"notes.txt\" is not a GnollHack key binding preset.",
                Summary(null, null, null, new[] { "notes.txt" }, 0));
            Assert.Equal("2 files are not GnollHack key binding presets: \"a.txt\" and \"b.ini\".",
                Summary(null, null, null, new[] { "a.txt", "b.ini" }, 0));
            Assert.Equal("3 files are not GnollHack key binding presets: \"a.txt\", \"b.ini\" and 1 more.",
                Summary(null, null, null, new[] { "a.txt", "b.ini", "c.png" }, 0));
            Assert.Equal("\"big.gnhkeys\" could not be imported.",
                Summary(null, null, new[] { "big.gnhkeys" }, null, 0));
            Assert.Equal("2 files could not be imported: \"big.gnhkeys\" and \"notes.txt\".",
                Summary(null, null, new[] { "big.gnhkeys" }, new[] { "notes.txt" }, 0));
            Assert.Equal("3 files could not be imported: \"a\", \"b\" and 1 more.",
                Summary(null, null, new[] { "a" }, new[] { "b", "c" }, 0));
        }

        [Fact]
        public void Summary_Limit()
        {
            Assert.Equal("2 files were not imported: you can have at most 100 presets of your own.",
                Summary(null, null, null, null, 2));
            Assert.Equal("1 file was not imported: you can have at most 100 presets of your own.",
                Summary(null, null, null, null, 1));
        }

        [Fact]
        public void Summary_NeverMoreThanFourLines()
        {
            string[] imported = Names("T", 100);
            imported[0] = "Two\nlines";
            KeyValuePair<string, int>[] skipped = { Skip("T1", 1), Skip("T2", 2), Skip("T3", 3) };
            string text = Summary(imported, skipped, Names("F", 50), Names("N", 50), 5);
            Assert.Equal("Imported 100 presets: \"Two lines\", \"T1\", \"T2\" and 97 more.\n"
                + "Some bindings were left out of 3 presets because this version of GnollHack cannot use them.\n"
                + "100 files could not be imported: \"F0\", \"F1\" and 98 more.\n"
                + "5 files were not imported: you can have at most 100 presets of your own.", text);
            Assert.Equal(4, text.Split('\n').Length);
            Assert.DoesNotContain("\r", text);
        }

        [Fact]
        public void Summary_DropsFormatCharactersFromFileNames()
        {
            Assert.Equal("\"evilsyek.txt\" could not be imported.",
                Summary(null, null, new[] { "evil\u202Esyek.txt" }, null, 0));
            Assert.Equal("Imported \"" + Family + "\".", Summary(new[] { Family }, null, null, null, 0));
        }

        /* ---------- Sharing: the shared copy ---------- */

        private string ArchiveDir()
        {
            string dir = Path.Combine(_root, "archive");
            Directory.CreateDirectory(dir);
            return dir;
        }

        /* A stored template whose file holds the given name, SAVED and snapshot */
        private GHKeyBindingUserTemplate StoreTemplate(GHKeyBindingUserTemplateStore store, string name, DateTime saved,
            GHKeyBindingSnapshot snapshot)
        {
            GHKeyBindingUserTemplate t = store.Create(name, snapshot);
            File.WriteAllText(Path.Combine(_dir, t.Id + GHKeyBindingUserTemplateStore.FileExtension),
                GHKeyBindingUserTemplateFile.Format(name, saved, snapshot, "\r\n"));
            return t;
        }

        private static byte[] Utf8(string text)
        {
            return new UTF8Encoding(false).GetBytes(text);
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] result = new byte[a.Length + b.Length];
            Array.Copy(a, result, a.Length);
            Array.Copy(b, 0, result, a.Length, b.Length);
            return result;
        }

        [Fact]
        public void WriteExportCopy_WritesTheStoredTemplate()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = StoreTemplate(store, "Lap:top", Saved, FullSnapshot(true));
            string dir = ArchiveDir();

            string path = store.WriteExportCopy(t.Id, dir);
            Assert.Equal(Path.Combine(dir, "Lap_top.gnhkeys"), path);
            byte[] bytes = File.ReadAllBytes(path);
            Assert.DoesNotContain((byte)0x0D, bytes);
            Assert.NotEqual(0xEF, bytes[0]);
            string text = new UTF8Encoding(false, true).GetString(bytes);
            Assert.Equal(GHKeyBindingUserTemplateFile.Format("Lap:top", Saved, FullSnapshot(true), "\n"), text);

            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out snapshot, null));
            Assert.Equal("Lap:top", name);
            Assert.Equal(Saved, saved.Value);
            AssertSameSnapshot(FullSnapshot(true), snapshot);
        }

        [Fact]
        public void WriteExportCopy_ReplacesAnEarlierCopy()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = StoreTemplate(store, "Laptop", Saved, FullSnapshot(false));
            string dir = ArchiveDir();
            string first = store.WriteExportCopy(t.Id, dir);

            store.Save(t.Id, SmallSnapshot());
            string second = store.WriteExportCopy(t.Id, dir);
            Assert.Equal(first, second);
            Assert.Single(Directory.GetFiles(dir));

            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(File.ReadAllText(second), Catalog, out name, out saved,
                out snapshot, null));
            Assert.Equal("Laptop", name);
            AssertSameSnapshot(SmallSnapshot(), snapshot);
        }

        [Fact]
        public void WriteExportCopy_Throws()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string dir = ArchiveDir();
            File.WriteAllText(Path.Combine(_dir, Id('a') + ".gnh"), "garbage\nVERSION=1\n");

            Assert.Throws<ArgumentException>(() => store.WriteExportCopy("foo", dir));
            Assert.Throws<ArgumentException>(() => store.WriteExportCopy(t.Id, ""));
            Assert.Throws<FileNotFoundException>(() => store.WriteExportCopy(Id('c'), dir));
            Assert.Throws<InvalidDataException>(() => store.WriteExportCopy(Id('a'), dir));
            string missing = Path.Combine(_root, "missing");
            Assert.ThrowsAny<IOException>(() => store.WriteExportCopy(t.Id, missing));
            Assert.False(Directory.Exists(missing));
            Assert.Empty(Directory.GetFiles(dir));
        }

        private string StoredPath(string id)
        {
            return Path.Combine(_dir, id + GHKeyBindingUserTemplateStore.FileExtension);
        }

        /* A stored template whose file ends with a line this version ignores and a binding it cannot use, written
           with "\r\n" line ends; returns its text */
        private string StoreTemplateWithUnknownLines(GHKeyBindingUserTemplateStore store, out string id)
        {
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, FullSnapshot(true), "\r\n")
                + "FUTURE=1\r\nBINDINGS=a:no-such-command\r\n";
            File.WriteAllText(StoredPath(t.Id), text);
            id = t.Id;
            return text;
        }

        [Fact]
        public void Store_RenameKeepsEveryOtherLine()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            string id;
            string before = StoreTemplateWithUnknownLines(store, out id);

            store.Rename(id, " Laptop\u200B ");
            Assert.Equal(before.Replace("\r\nNAME=Mine\r\n", "\r\nNAME=Laptop\r\n"), File.ReadAllText(StoredPath(id)));
            GHKeyBindingUserTemplate renamed = store.Find(id, null);
            Assert.Equal("Laptop", renamed.Name);
            Assert.Equal(Saved, renamed.SavedUtc);
            AssertSameSnapshot(FullSnapshot(true), renamed.Snapshot);
            Assert.Throws<ArgumentException>(() => store.Rename(id, "\u200B"));
        }

        [Fact]
        public void WriteExportCopy_KeepsLinesItDoesNotUnderstand()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            string id;
            string before = StoreTemplateWithUnknownLines(store, out id);

            byte[] bytes = File.ReadAllBytes(store.WriteExportCopy(id, ArchiveDir()));
            Assert.DoesNotContain((byte)0x0D, bytes);
            string text = new UTF8Encoding(false, true).GetString(bytes);
            Assert.Equal(before.Replace("\r\n", "\n"), text);
            Assert.Contains("\nFUTURE=1\n", text);
            Assert.Contains("\nBINDINGS=a:no-such-command\n", text);
        }

        [Fact]
        public void Store_HandEditedNameCanBeSavedAndShared()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("Mine", SmallSnapshot());
            string path = StoredPath(t.Id);
            File.WriteAllText(path, GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n")
                .Replace("NAME=Mine", "NAME=A\tB"));
            Assert.Equal("AB", store.List(null)[0].Name);

            string copy = store.WriteExportCopy(t.Id, ArchiveDir());
            Assert.Equal(Path.Combine(ArchiveDir(), "AB.gnhkeys"), copy);
            Assert.Contains("\nNAME=AB\n", File.ReadAllText(copy));

            store.Save(t.Id, FullSnapshot(false));
            Assert.Contains("NAME=AB" + Environment.NewLine, File.ReadAllText(path));
            Assert.Equal("AB", store.Find(t.Id, null).Name);
        }

        [Fact]
        public void Store_CreateNormalizesTheName()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate t = store.Create("A\u202EB", SmallSnapshot());
            Assert.Equal("AB", t.Name);
            Assert.Equal("AB", store.List(null)[0].Name);
            Assert.Throws<ArgumentException>(() => store.Create("\u200B", SmallSnapshot()));
        }

        [Fact]
        public void ExportFileName_RemovesFormatCharactersAndDeviceStems()
        {
            Assert.Equal("abcdef.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("abc\u202Edef"));
            Assert.Equal("ab.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("a" + Tag + "b"));
            Assert.Equal("a_b.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("a\u2028b"));
            Assert.Equal("_CON.backup.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("CON.backup"));
            Assert.Equal("_con .x.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("con .x"));
            Assert.Equal("_CONIN$.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("CONIN$"));
            Assert.Equal("_conout$.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("conout$"));
            Assert.Equal("_COM0.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("COM0"));
            Assert.Equal("_COM\u00B9.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("COM\u00B9"));
            Assert.Equal("_lpt\u00B3.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("lpt\u00B3"));
            Assert.Equal("CONSOLE.x.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("CONSOLE.x"));
            Assert.Equal("_CON." + new string('x', 55) + ".gnhkeys",
                GHKeyBindingUserTemplateFile.ExportFileName("CON." + new string('x', 56)));
        }

        /* ---------- Sharing: import ---------- */

        [Fact]
        public void ImportBytes_ASharedCopyImportsAsANewTemplate()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            DateTime old = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            GHKeyBindingUserTemplate t = StoreTemplate(store, "Laptop", old, FullSnapshot(true));
            byte[] bytes = File.ReadAllBytes(store.WriteExportCopy(t.Id, ArchiveDir()));

            List<GHKeyBindingUserTemplate> existing = store.List(null);
            List<string> diagnostics = new List<string>();
            GHKeyBindingImportResult r = store.ImportBytes(bytes, existing, SystemNames(), diagnostics);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal(0, r.SkippedBindings);
            Assert.Empty(diagnostics);
            Assert.NotNull(r.Template);
            Assert.NotEqual(t.Id, r.Template.Id);
            Assert.Equal("Laptop (2)", r.Template.Name);
            Assert.True(r.Template.SavedUtc > old);
            AssertSameSnapshot(FullSnapshot(true), r.Template.Snapshot);
            Assert.Equal(2, existing.Count);
            Assert.Same(r.Template, existing[1]);

            GHKeyBindingUserTemplate found = store.Find(r.Template.Id, null);
            Assert.Equal("Laptop (2)", found.Name);
            AssertSameSnapshot(FullSnapshot(true), found.Snapshot);

            GHKeyBindingImportResult again = store.ImportBytes(bytes, existing, SystemNames(), null);
            Assert.Equal(GHKeyBindingImportFailure.None, again.Failure);
            Assert.Equal("Laptop (3)", again.Template.Name);
            Assert.Equal(3, existing.Count);
            Assert.Equal(3, store.List(null).Count);
        }

        [Fact]
        public void ImportBytes_RejectsWhatIsNotATemplate()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n");
            List<string> diagnostics = new List<string>();

            GHKeyBindingImportResult r = store.ImportBytes(new byte[GHKeyBindingUserTemplateFile.MaxImportBytes + 1],
                existing, SystemNames(), diagnostics);
            Assert.Equal(GHKeyBindingImportFailure.TooLarge, r.Failure);
            Assert.Null(r.Template);
            Assert.Equal(GHKeyBindingImportFailure.TooLarge,
                store.ImportBytes(null, existing, SystemNames(), diagnostics).Failure);

            byte[] withNul = Utf8(text.Replace("NAME=Mine", "NAME=Mi\0ne"));
            byte[] invalid = Concat(Utf8(text), new byte[] { 0xC3, 0x28, 0x0A });
            string[] notTemplates =
            {
                text.Replace("VERSION=1\n", ""),
                text.Replace("VERSION=1", "VERSION=2"),
                "NAME=Laptop\n",
                "[General]\nname=foo\nwidth=3\n",
                "",
            };
            Assert.Equal(GHKeyBindingImportFailure.NotATemplate,
                store.ImportBytes(withNul, existing, SystemNames(), diagnostics).Failure);
            Assert.Equal(GHKeyBindingImportFailure.NotATemplate,
                store.ImportBytes(invalid, existing, SystemNames(), diagnostics).Failure);
            foreach (string s in notTemplates)
            {
                r = store.ImportBytes(Utf8(s), existing, SystemNames(), null);
                Assert.Equal(GHKeyBindingImportFailure.NotATemplate, r.Failure);
                Assert.Null(r.Template);
                Assert.Equal(0, r.SkippedBindings);
            }
            Assert.NotEmpty(diagnostics);
            Assert.Empty(existing);
            Assert.Empty(store.List(null));
        }

        [Fact]
        public void ImportBytes_SkipsAByteOrderMarkAndReadsCrLf()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            byte[] bom = { 0xEF, 0xBB, 0xBF };

            GHKeyBindingImportResult r = store.ImportBytes(Concat(bom, Utf8("VERSION=1\nNAME=Bom\n")), existing,
                SystemNames(), null);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal("Bom", r.Template.Name);

            r = store.ImportBytes(Concat(bom, Utf8("VERSION=2\nNAME=Bom two\n")), existing, SystemNames(), null);
            Assert.Equal(GHKeyBindingImportFailure.NotATemplate, r.Failure);

            r = store.ImportBytes(Utf8(GHKeyBindingUserTemplateFile.Format("Crlf", Saved, FullSnapshot(false), "\r\n")),
                existing, SystemNames(), null);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal("Crlf", r.Template.Name);
            AssertSameSnapshot(FullSnapshot(false), r.Template.Snapshot);
            Assert.Equal(2, existing.Count);
            Assert.Equal(2, store.List(null).Count);
        }

        [Fact]
        public void ImportBytes_LimitCountsUnreadableTemplates()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            byte[] bytes = Utf8(GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n"));
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            existing.Add(new GHKeyBindingUserTemplate(Id('b'), null, Saved, null));
            int n;
            for (n = 1; n < GHKeyBindingUserTemplateStore.MaxTemplates; n++)
                existing.Add(Template(Guid.NewGuid().ToString("N"), "T" + n));

            List<string> diagnostics = new List<string>();
            GHKeyBindingImportResult r = store.ImportBytes(bytes, existing, SystemNames(), diagnostics);
            Assert.Equal(GHKeyBindingImportFailure.LimitReached, r.Failure);
            Assert.Null(r.Template);
            Assert.Equal(GHKeyBindingUserTemplateStore.MaxTemplates, existing.Count);
            Assert.False(Directory.Exists(_dir));

            existing.RemoveAt(existing.Count - 1);
            r = store.ImportBytes(bytes, existing, SystemNames(), diagnostics);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal("Mine", r.Template.Name);
            Assert.Equal(GHKeyBindingUserTemplateStore.MaxTemplates, existing.Count);
        }

        [Fact]
        public void ImportBytes_CountsLeftOutBindings()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, SmallSnapshot(), "\n")
                + "BINDINGS=k:frobnicate\n"
                + "KEYMAP=w\n";
            List<string> diagnostics = new List<string>();

            GHKeyBindingImportResult r = store.ImportBytes(Utf8(text), existing, SystemNames(), diagnostics);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal(2, r.SkippedBindings);
            Assert.Equal(2, diagnostics.Count);
            AssertSameSnapshot(SmallSnapshot(), r.Template.Snapshot);
        }

        /* ---------- Macros ---------- */

        /* F5 and F6 run macros of the player's own, F7 a built-in one and F8 one that is missing */
        private static GHKeyBindingSnapshot MacroSnapshot()
        {
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), MacroTestData.KickWest.Target));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(6), MacroTestData.ShowTerrain.Target));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(7), GHKeyTarget.FromName("macro.rest")));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(8), GHKeyTarget.FromName("macro.ffffffff")));
            GHMacroSet macros = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest).With(MacroTestData.ShowTerrain)
                .With(MacroTestData.Make("00000001", "Unused", MacroTestData.Do("kick")));
            return new GHKeyBindingSnapshot(false, null, frontend, macros.All);
        }

        private static void AssertSameMacros(GHKeyBindingSnapshot expected, GHKeyBindingSnapshot actual)
        {
            Assert.True(new GHMacroSet(expected.Macros).ContentEquals(new GHMacroSet(actual.Macros)));
        }

        [Fact]
        public void Snapshot_HoldsTheMacrosItsKeysName()
        {
            GHKeyBindingSnapshot snapshot = MacroSnapshot();
            Assert.Equal(2, snapshot.Macros.Count);
            Assert.Equal("Kick west", snapshot.Macros[0].Name);
            Assert.Equal("Show terrain", snapshot.Macros[1].Name);
            Assert.Empty(FullSnapshot(false).Macros);
        }

        [Fact]
        public void Macros_RoundTripInAPreset()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, MacroSnapshot(), "\r\n");
            Assert.EndsWith("KEYMAP=<f8>:macro.ffffffff\r\n"
                + "MACRO=3f2a9c01:kick,dir.w:Kick west\r\nMACRO=0a0b0c0d:5*search,terrain:Show terrain\r\n", text);
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot parsed;
            List<string> diagnostics = new List<string>();
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out parsed, diagnostics));
            Assert.Empty(diagnostics);
            AssertSameSnapshot(MacroSnapshot(), parsed);
            AssertSameMacros(MacroSnapshot(), parsed);
        }

        [Fact]
        public void Parse_ADamagedMacroLineIsReportedAndItsKeyStays()
        {
            string text = GHKeyBindingUserTemplateFile.Format("Mine", Saved, MacroSnapshot(), "\n")
                .Replace("5*search,terrain", "0*search,terrain");
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot parsed;
            int skipped;
            List<string> diagnostics = new List<string>();
            Assert.True(GHKeyBindingUserTemplateFile.TryParse(text, Catalog, out name, out saved, out parsed, diagnostics, out skipped));
            Assert.Contains("MACRO=0a0b0c0d", Assert.Single(diagnostics));
            Assert.Equal(0, skipped);
            Assert.Equal("Kick west", Assert.Single(parsed.Macros).Name);
            AssertSameSnapshot(MacroSnapshot(), parsed);
        }

        [Fact]
        public void Store_KeepsMacrosThroughCreateSaveRenameShareAndImport()
        {
            GHKeyBindingUserTemplateStore store = new GHKeyBindingUserTemplateStore(_dir, Catalog);
            GHKeyBindingUserTemplate created = store.Create("Mine", MacroSnapshot());
            AssertSameMacros(MacroSnapshot(), store.Find(created.Id, null).Snapshot);

            store.Save(created.Id, SmallSnapshot());
            Assert.Empty(store.Find(created.Id, null).Snapshot.Macros);
            store.Save(created.Id, MacroSnapshot());
            store.Rename(created.Id, "Renamed");
            AssertSameMacros(MacroSnapshot(), store.Find(created.Id, null).Snapshot);

            string shared = store.WriteExportCopy(created.Id, _root);
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            GHKeyBindingImportResult r = store.ImportBytes(File.ReadAllBytes(shared), existing, SystemNames(), null);
            Assert.Equal(GHKeyBindingImportFailure.None, r.Failure);
            Assert.Equal(0, r.SkippedBindings);
            AssertSameMacros(MacroSnapshot(), store.Find(r.Template.Id, null).Snapshot);
            AssertSameSnapshot(MacroSnapshot(), r.Template.Snapshot);
        }
    }
}
