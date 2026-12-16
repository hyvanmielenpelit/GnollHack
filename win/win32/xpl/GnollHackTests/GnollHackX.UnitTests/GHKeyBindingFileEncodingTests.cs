using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the bytes of keybindings.gnh and keymap.gnh: what the engine reads from the first one for every key byte,
       the UTF-8 round trip of every layout's characters in the second one, line endings and a byte order mark in
       both, and the text of X keysyms, which the Linux layout reader uses when it has no libxkbcommon */
    public class GHKeyBindingFileEncodingTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static string NewPath()
        {
            return Path.Combine(Path.GetTempPath(), "gnh-key-encoding-" + Guid.NewGuid().ToString("N") + ".gnh");
        }

        /* ---------- The engine's reading of a line ---------- */

        /* trimspaces() and txt2key() of src/cmd.c, on bytes; 0 when the engine rejects the key */
        private static int Txt2Key(string txt)
        {
            txt = txt.Trim(' ', '\t');
            if (txt.Length == 0)
                return 0;
            if (txt.Length == 1)
                return txt[0];
            if (txt == "<enter>")
                return '\n';
            if (txt == "<space>")
                return ' ';
            if (txt == "<esc>")
                return 27;
            char first = txt[0];
            if (first == 'm' || first == 'M' || first == 'c' || first == 'C' || first == '^')
            {
                string rest = txt.Substring(1);
                if (rest[0] == '-' && rest.Length > 1)
                    rest = rest.Substring(1);
                if (rest.Length > 1)
                    return 0;
                return first == 'm' || first == 'M' ? (rest[0] - 128) & 0xFF : KeyBindingTestData.C(rest[0]);
            }
            if (first >= '0' && first <= '9')
            {
                int key = 0;
                int i;
                for (i = 0; i < 3; i++)
                {
                    if (i >= txt.Length || txt[i] < '0' || txt[i] > '9')
                        return 0;
                    key = (10 * key + txt[i] - '0') & 0xFF;
                }
                return key;
            }
            return 0;
        }

        /* proc_keybindings_line() of src/files.c and parsebindings() of src/options.c for a line of one binding: the
           key byte and the target, or 0 when the engine does not read exactly one binding */
        private static int EngineReadsLine(string line, out string target)
        {
            target = null;
            string s = line.TrimStart(' ', '\t');
            if (s.Length == 0 || s[0] == '#')
                return 0;
            int eq = s.IndexOf('=');
            int colon = s.IndexOf(':');
            int sep = eq < 0 || (colon >= 0 && colon < eq) ? colon : eq;
            if (sep < 0 || s.Substring(0, sep) != "BINDINGS")
                return 0;
            s = s.Substring(sep + 1);
            if (s.IndexOf(',') >= 0)
                return 0;
            colon = s.IndexOf(':');
            if (colon < 0)
                return 0;
            target = s.Substring(colon + 1).Trim(' ', '\t');
            return Txt2Key(s.Substring(0, colon));
        }

        [Theory]
        [InlineData(false, "\n")]
        [InlineData(false, "\r\n")]
        [InlineData(true, "\n")]
        [InlineData(true, "\r\n")]
        public void KeyBindingsFile_IsPrintableAsciiTheEngineReads(bool isInternal, string newline)
        {
            GHEngineBindings bindings = new GHEngineBindings();
            int b;
            for (b = 1; b <= 255; b++)
                bindings.SetCommand(b, b % 2 == 0 ? "kick" : "nothing", isInternal);

            string path = NewPath();
            try
            {
                Assert.True(GHKeyBindingFile.WriteKeyBindingsFile(path, bindings, newline));
                byte[] bytes = File.ReadAllBytes(path);
                foreach (byte x in bytes)
                    Assert.True((x >= 0x20 && x <= 0x7E) || newline.IndexOf((char)x) >= 0, "byte 0x" + x.ToString("X2"));

                string[] lines = Encoding.ASCII.GetString(bytes).Split(new string[] { newline }, StringSplitOptions.None);
                Assert.Equal(257, lines.Length);
                Assert.StartsWith("#", lines[0]);
                Assert.Equal("", lines[256]);
                for (b = 1; b <= 255; b++)
                {
                    string target;
                    Assert.True(EngineReadsLine(lines[b], out target) == b, lines[b]);
                    Assert.Equal(b % 2 == 0 ? "kick" : "nothing", target);
                    Assert.False(lines[b].EndsWith("\\"), lines[b]); /* a continuation line in parse_conf_file() */
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        /* The C# reader and the engine agree on every key text of one to four characters that starts as a key does */
        [Fact]
        public void TryParseClassic_AgreesWithTheEngineOnShortTexts()
        {
            const string alphabet = "mMcC^-019aZ@? <\\";
            List<string> texts = new List<string>();
            texts.Add("");
            int start = 0;
            int length;
            for (length = 1; length <= 4; length++)
            {
                int end = texts.Count;
                int i;
                for (i = start; i < end; i++)
                {
                    foreach (char c in alphabet)
                        texts.Add(texts[i] + c);
                }
                start = end;
            }
            foreach (string text in texts)
            {
                int key;
                bool ok = GHKeyCode.TryParseClassic(text, out key);
                int engine = Txt2Key(text);
                Assert.True(ok == (engine != 0) && key == engine, "\"" + text + "\" is " + key + ", the engine reads " + engine);
            }
        }

        /* ---------- Bytes the engine never runs ---------- */

        /* rhack() runs no command for byte 13, whatever it is bound to, so that Ctrl+M is a key of keymap.gnh */
        [Fact]
        public void CtrlM_TakesNoEngineBinding()
        {
            GHKeyBindingEditor editor = new GHKeyBindingEditor(Catalog, null, null, null, false, false, false, null);
            GHKeyIdentity ctrlM = KeyBindingTestData.Ctrl('m');
            Assert.True(editor.Assign(ctrlM, GHKeyContextKind.Play, GHKeyTarget.FromName("pray")).Succeeded);
            string target;
            Assert.False(editor.EngineBindings.TryGetCommand(13, out target));
            Assert.Contains("KEYMAP=C-m:pray", GHKeyBindingFile.FormatKeymapText(editor.FrontendEntries, "\n"));
            Assert.Equal(GHKeyTarget.FromName("pray"), editor.Resolver.Resolve(ctrlM, GHKeyContextKind.Play).Action);
        }

        /* rhack() ignores byte 13, and Space while rest_on_space is off */
        [Fact]
        public void ChooseUsableByte_SkipsBytesTheEngineIgnores()
        {
            Assert.Equal('.', GHMovementSchemes.ChooseUsableByte(new List<int> { ' ', '.' }, GHMovementSchemes.NumberPad, null));
            Assert.Equal(0, GHMovementSchemes.ChooseUsableByte(new List<int> { 13 }, GHMovementSchemes.NumberPad, null));
        }

        /* ---------- Writing both files ---------- */

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WriteFiles_RestoresTheFirstFileWhenTheSecondFails(bool hadFile)
        {
            string path = NewPath();
            string keymapPath = NewPath();
            try
            {
                if (hadFile)
                    File.WriteAllText(path, "BINDINGS=p:pray\n");
                Directory.CreateDirectory(keymapPath); /* a directory cannot be replaced by the file */
                GHEngineBindings bindings = new GHEngineBindings();
                bindings.SetCommand('p', "kick", false);
                GHKeyMapEntry entry = new GHKeyMapEntry(KeyBindingTestData.F(5), GHKeyTarget.FromName("pray"));
                Assert.ThrowsAny<Exception>(() => GHKeyBindingFile.WriteFiles(path, bindings, null, keymapPath,
                    new GHKeyMapEntry[] { entry }, null, "\n"));
                Assert.Equal(hadFile, File.Exists(path));
                if (hadFile)
                    Assert.Equal("BINDINGS=p:pray\n", File.ReadAllText(path));

                Directory.Delete(keymapPath);
                GHKeyBindingFile.WriteFiles(path, bindings, null, keymapPath, new GHKeyMapEntry[] { entry }, null, "\n");
                Assert.Contains("BINDINGS=p:kick", File.ReadAllText(path));
                Assert.Contains("KEYMAP=<f5>:pray", File.ReadAllText(keymapPath));
            }
            finally
            {
                File.Delete(path);
                if (Directory.Exists(keymapPath))
                    Directory.Delete(keymapPath);
                File.Delete(keymapPath);
            }
        }

        /* ---------- keymap.gnh ---------- */

        [Fact]
        public void KeymapFile_RoundTripsEveryKeyAndEveryLayoutCharacter()
        {
            Dictionary<GHKeyIdentity, GHKeyTarget> expected = new Dictionary<GHKeyIdentity, GHKeyTarget>();
            GHKeyTarget target = GHKeyTarget.FromName("kick");
            GHNamedKey k;
            int m;
            for (k = GHNamedKey.F1; k <= GHNamedKey.DownRight; k++)
            {
                for (m = 0; m < 8; m++)
                    expected[GHKeyIdentity.FromNamed(k, (GHKeyModifiers)m, GHPhysicalKey.None)] = target;
            }
            foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
            {
                foreach (GHPhysicalKey key in layout.Keys)
                {
                    int level;
                    for (level = 0; level < GHKeyboardLayout.LevelCount; level++)
                    {
                        string text = layout.GetText(key, (GHKeyboardLevel)level);
                        if (text == null)
                            continue;
                        for (m = 0; m < 4; m++)
                        {
                            GHKeyIdentity id = GHKeyIdentity.FromCharacter(char.ConvertToUtf32(text, 0), (m & 1) != 0, (m & 2) != 0,
                                (level & 1) != 0, key);
                            if (!id.IsEmpty && !id.IsPassThrough)
                                expected[id] = target;
                        }
                    }
                }
            }

            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>();
            foreach (KeyValuePair<GHKeyIdentity, GHKeyTarget> kv in expected)
                entries.Add(new GHKeyMapEntry(kv.Key, kv.Value));
            string path = NewPath();
            try
            {
                Assert.True(GHKeyBindingFile.WriteKeymapFile(path, entries, "\r\n"));
                byte[] bytes = File.ReadAllBytes(path);
                Assert.Equal((byte)'#', bytes[0]); /* no byte order mark */
                GHKeymapFileReadResult read = GHKeyBindingFile.ReadKeymapFile(path);
                Assert.Empty(read.Diagnostics);
                Assert.False(read.NeedsRewrite);
                Assert.Equal(expected.Count, read.Entries.Count);
                foreach (GHKeyMapEntry e in read.Entries)
                    Assert.True(expected.Remove(e.Key), e.ToString());
                Assert.Empty(expected);
            }
            finally
            {
                File.Delete(path);
            }
        }

        /* ---------- Line endings and the byte order mark ---------- */

        [Theory]
        [InlineData("\n", false)]
        [InlineData("\r\n", false)]
        [InlineData("\n", true)]
        [InlineData("\r\n", true)]
        public void Readers_TakeEveryLineEndingAndAByteOrderMark(string newline, bool bom)
        {
            string path = NewPath();
            try
            {
                /* The first line is a binding, so that a byte order mark would spoil it */
                File.WriteAllText(path, "BINDINGS=M-a:kick" + newline + "BINDINGS=^d:nothing" + newline, new UTF8Encoding(bom));
                GHKeyBindingsFileReadResult bindings = GHKeyBindingFile.ReadKeyBindingsFile(path, Catalog);
                Assert.Empty(bindings.Diagnostics);
                Assert.Equal(2, bindings.Bindings.CommandCount);

                File.WriteAllText(path, "KEYMAP=ö:kick" + newline + "KEYMAP=<f5>:nothing" + newline, new UTF8Encoding(bom));
                GHKeymapFileReadResult keymap = GHKeyBindingFile.ReadKeymapFile(path);
                Assert.Empty(keymap.Diagnostics);
                Assert.Equal(2, keymap.Entries.Count);
                Assert.Equal('ö', keymap.Entries[0].Key.CodePoint);
            }
            finally
            {
                File.Delete(path);
            }
        }

        /* ---------- X keysyms ---------- */

        /* Latin-1, Unicode keysyms and the euro sign need no libxkbcommon */
        [Theory]
        [InlineData(0xE5L, "å")]
        [InlineData(0x1000451L, "ё")]
        [InlineData(0x10003B1L, "α")]
        [InlineData(0x20ACL, "€")]
        public void XKeysyms_WithADirectCharacter(long keysym, string expected)
        {
            bool isDead;
            Assert.Equal(expected, GHKeyboardLayout.TextOfXKeysym(keysym, out isDead));
            Assert.False(isDead);
        }

        /* The legacy sets of keysymdef.h have no table here: only libxkbcommon knows their characters */
        [Theory]
        [InlineData(0x1B1L)] /* Latin 2: a with ogonek */
        [InlineData(0x6C6L)] /* Cyrillic: ef */
        [InlineData(0x7E1L)] /* Greek: alpha */
        public void XKeysyms_OfTheLegacySetsNeedLibXkbCommon(long keysym)
        {
            bool isDead;
            Assert.Null(GHKeyboardLayout.TextOfXKeysym(keysym, out isDead));
        }
    }
}
