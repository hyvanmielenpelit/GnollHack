using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers custom key binding templates: the file's text round-trips every kind of binding, the Movement keys, the
       saved time and a non-ASCII name; unreadable texts; the name rules and the first free name; and the store in its
       own folder under the system temp directory: create, list order, save, rename, delete, a missing folder, an
       unreadable file, skipped file names and invalid ids. */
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
    }
}
