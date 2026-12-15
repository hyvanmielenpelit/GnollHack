using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers custom key binding templates: the file's text round-trips every kind of binding, the Movement keys, the
       saved time and a non-ASCII name; unreadable texts; the name rules and the first free name; and the store in its
       own folder under the system temp directory: create, list order, save, rename, delete, a missing folder, an
       unreadable file, skipped file names and invalid ids. Sharing: export file names, import names, the count of
       left-out bindings, the import summary, the shared copy and importing its bytes. */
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

            Assert.Equal("Type a name for the template.", Validate(existing, "", null, out trimmed));
            Assert.Equal("Type a name for the template.", Validate(existing, "   ", null, out trimmed));
            Assert.Equal("Type a name for the template.", Validate(existing, null, null, out trimmed));
            Assert.Equal("Use at most 40 characters.", Validate(existing, new string('x', 41), null, out trimmed));
            Assert.Null(Validate(existing, " " + new string('x', 40) + " ", null, out trimmed));
            Assert.Equal(new string('x', 40), trimmed);
            Assert.Equal("The name cannot contain control characters.", Validate(existing, "a\tb", null, out trimmed));
            Assert.Equal("A template named \"Mine\" already exists.", Validate(existing, " mINE ", null, out trimmed));
            Assert.Null(Validate(existing, " mINE ", Id('a'), out trimmed));
            Assert.Equal("mINE", trimmed);
            Assert.Equal("\"WASD\" is the name of a system template.", Validate(existing, "wasd", null, out trimmed));
            Assert.Equal("\"Vi-keys (classic NetHack)\" is the name of a system template.",
                Validate(existing, "vi-KEYS (classic nethack)", Id('a'), out trimmed));
            Assert.Null(Validate(existing, "  Laptop  ", null, out trimmed));
            Assert.Equal("Laptop", trimmed);
        }

        [Fact]
        public void FirstFreeName_SkipsTakenNames()
        {
            List<GHKeyBindingUserTemplate> existing = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("My template", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
            existing.Add(Template(Id('a'), "My template"));
            Assert.Equal("My template 2", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
            existing.Add(Template(Id('b'), "my TEMPLATE 2"));
            Assert.Equal("My template 3", GHKeyBindingUserTemplateFile.FirstFreeName(existing, SystemNames()));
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
            Assert.Equal("template.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(" . . "));
            Assert.Equal("template.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(""));
            Assert.Equal("template.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName(null));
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
            Assert.Equal("LPT0.gnhkeys", GHKeyBindingUserTemplateFile.ExportFileName("LPT0"));
        }

        [Fact]
        public void ImportName_CleansTheName()
        {
            List<GHKeyBindingUserTemplate> none = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("Laptop", ImportName(none, "  Lap\ttop\u0001 "));
            Assert.Equal("Laptop", ImportName(none, "Laptop (2)"));
            Assert.Equal("Laptop", ImportName(none, "Laptop (12) "));
            Assert.Equal("Laptop (2)", ImportName(none, "Laptop (2) (3)"));
            Assert.Equal("Laptop (x)", ImportName(none, "Laptop (x)"));
            Assert.Equal("Laptop ()", ImportName(none, "Laptop ()"));
            Assert.Equal("Laptop(2)", ImportName(none, "Laptop(2)"));
            Assert.Equal("(2)", ImportName(none, " (2)"));
        }

        [Fact]
        public void ImportName_EmptyGivesTheDefault()
        {
            List<GHKeyBindingUserTemplate> none = new List<GHKeyBindingUserTemplate>();
            Assert.Equal("Imported template", GHKeyBindingUserTemplateFile.DefaultImportName);
            Assert.Equal("Imported template", ImportName(none, ""));
            Assert.Equal("Imported template", ImportName(none, "   "));
            Assert.Equal("Imported template", ImportName(none, "\t\u0001"));
            Assert.Equal("Imported template", ImportName(none, null));
            Assert.Equal("Imported template", GHKeyBindingUserTemplateFile.ImportName("", null, null));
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
            Assert.Equal("Laptop (2)", ImportName(existing, "Laptop (5)"));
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
            Assert.Equal("Imported 2 templates: \"A\" and \"B\".", Summary(new[] { "A", "B" }, null, null, null, 0));
            Assert.Equal("Imported 3 templates: \"A\", \"B\" and \"C\".",
                Summary(new[] { "A", "B", "C" }, null, null, null, 0));
            Assert.Equal("Imported 12 templates: \"A\", \"B\", \"C\" and 9 more.",
                Summary(new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L" }, null, null, null, 0));
        }

        [Fact]
        public void Summary_SkippedBindings()
        {
            Assert.Equal("2 of the bindings in \"Laptop (2)\" were left out because this version of GnollHack cannot "
                + "use them.", Summary(null, new[] { Skip("Laptop (2)", 2), Skip("Desk", 0) }, null, null, 0));
            Assert.Equal("1 of the bindings in \"Desk\" were left out because this version of GnollHack cannot use "
                + "them.", Summary(null, new[] { Skip("Desk", 1) }, null, null, 0));
            Assert.Equal("Some bindings were left out of 3 templates because this version of GnollHack cannot use "
                + "them.", Summary(null, new[] { Skip("A", 1), Skip("B", 0), Skip("C", 4), Skip("D", 2) }, null,
                null, 0));
            Assert.Equal("", Summary(null, new[] { Skip("A", 0) }, null, null, 0));
        }

        [Fact]
        public void Summary_FilesNotImported()
        {
            Assert.Equal("\"notes.txt\" is not a GnollHack key binding template.",
                Summary(null, null, null, new[] { "notes.txt" }, 0));
            Assert.Equal("2 files are not GnollHack key binding templates: \"a.txt\" and \"b.ini\".",
                Summary(null, null, null, new[] { "a.txt", "b.ini" }, 0));
            Assert.Equal("3 files are not GnollHack key binding templates: \"a.txt\", \"b.ini\" and 1 more.",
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
            Assert.Equal("2 files were not imported: you can have at most 100 custom templates.",
                Summary(null, null, null, null, 2));
            Assert.Equal("1 file was not imported: you can have at most 100 custom templates.",
                Summary(null, null, null, null, 1));
        }

        [Fact]
        public void Summary_NeverMoreThanFourLines()
        {
            string[] imported = Names("T", 100);
            imported[0] = "Two\nlines";
            KeyValuePair<string, int>[] skipped = { Skip("T1", 1), Skip("T2", 2), Skip("T3", 3) };
            string text = Summary(imported, skipped, Names("F", 50), Names("N", 50), 5);
            Assert.Equal("Imported 100 templates: \"Two lines\", \"T1\", \"T2\" and 97 more.\n"
                + "Some bindings were left out of 3 templates because this version of GnollHack cannot use them.\n"
                + "100 files could not be imported: \"F0\", \"F1\" and 98 more.\n"
                + "5 files were not imported: you can have at most 100 custom templates.", text);
            Assert.Equal(4, text.Split('\n').Length);
            Assert.DoesNotContain("\r", text);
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
    }
}
