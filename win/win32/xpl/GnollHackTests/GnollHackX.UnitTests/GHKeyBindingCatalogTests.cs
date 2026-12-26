using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* The engine catalog snapshot and key helpers shared by the key binding tests */
    internal static class KeyBindingTestData
    {
        private static readonly Lazy<GHKeyBindingCatalog> _catalog = new Lazy<GHKeyBindingCatalog>(
            () => GHKeyBindingCatalog.Load(Path.Combine(AppContext.BaseDirectory, "TestData", "KeyBindingCatalog.txt")));

        public static GHKeyBindingCatalog Catalog
        {
            get { return _catalog.Value; }
        }

        public static int M(int c)
        {
            return 0x80 | c;
        }

        public static int C(int c)
        {
            return (0x40 & c) != 0 ? (0x1f & c) : (0x80 | (0x1f & c));
        }

        public static GHKeyIdentity Key(int b)
        {
            return GHKeyIdentity.FromClassicByte(b);
        }

        public static GHKeyIdentity Alt(char c)
        {
            return GHKeyIdentity.FromCharacter(c, false, true, c >= 'A' && c <= 'Z', GHPhysicalKey.None);
        }

        public static GHKeyIdentity Ctrl(char c)
        {
            return GHKeyIdentity.FromCharacter(c, true, false, false, GHPhysicalKey.None);
        }

        public static GHKeyIdentity CtrlShift(char c)
        {
            return GHKeyIdentity.FromCharacter(c, true, false, true, GHPhysicalKey.None);
        }

        public static GHKeyIdentity F(int n, GHKeyModifiers mods = GHKeyModifiers.None)
        {
            return GHKeyIdentity.FromNamed(GHNamedKey.F1 + (n - 1), mods, GHPhysicalKey.None);
        }

        public static GHKeyTarget Name(string name)
        {
            return GHKeyTarget.FromName(name);
        }

        public static GHKeyBindingResolver Resolver(bool viKeys = false, GHOptionsFileBindings options = null, GHEngineBindings engine = null,
            IList<GHKeyMapEntry> frontend = null, GHMovementScheme running = null, GHEngineBindings runningEngine = null,
            bool grip = false, bool steam = false)
        {
            GHKeyBindingResolverInput input = new GHKeyBindingResolverInput();
            input.Catalog = Catalog;
            input.DefaultViKeys = viKeys;
            input.OptionsFile = options;
            input.EngineBindings = engine;
            input.FrontendEntries = frontend;
            input.RunningScheme = running;
            input.RunningEngineBindings = runningEngine;
            input.GripBridgeActive = grip;
            input.Steam = steam;
            input.Platform = GHKeyBindingPlatform.Windows;
            return new GHKeyBindingResolver(input);
        }
    }

    /* Covers GHKeyBindingCatalog against the engine snapshot, the engine table it builds as commands_init() and
       reset_commands() do, and GHKeyBindingCommandText */
    public class GHKeyBindingCatalogTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static int M(int c)
        {
            return KeyBindingTestData.M(c);
        }

        private static int C(int c)
        {
            return KeyBindingTestData.C(c);
        }

        [Fact]
        public void Parse_ReadsTheSnapshot()
        {
            Assert.True(Catalog.Commands.Count > 150);
            GHCatalogCommand kick = Catalog.GetCommand("kick");
            Assert.NotNull(kick);
            Assert.Equal(C('d'), kick.DefaultKey);
            Assert.Equal("kick something", kick.Description);
            Assert.Equal("#", Catalog.Commands[0].Name);
            Assert.Equal(0, Catalog.Commands[0].Index);

            Assert.Equal('h', Catalog.ExtraBindings[0].Key);
            Assert.Equal("help", Catalog.ExtraBindings[0].CommandName);

            Assert.True(Catalog.GetCommand("wizwish").IsWizardMode);
            Assert.True(Catalog.GetCommand("shell").IsNotAvailable);
            Assert.False(Catalog.GetCommand("kick").IsWizardMode);
        }

        [Fact]
        public void SpecialKeys_HaveNhkfAndContext()
        {
            Assert.Equal(4, Catalog.GetSpecialKeyNhkf("run"));
            Assert.Equal(48, Catalog.GetSpecialKeyNhkf("getpos.menu"));
            Assert.Equal(-1, Catalog.GetSpecialKeyNhkf("kick"));
            Assert.Equal(-1, Catalog.GetSpecialKeyNhkf(""));
            Assert.True(Catalog.IsSpecialKey("getdir.self"));
            Assert.False(Catalog.IsSpecialKey("kick"));
            Assert.True(Catalog.IsCommand("kick"));
            Assert.False(Catalog.IsCommand("run"));

            Assert.Equal(GHKeyContextKind.Location, Catalog.GetSpecialKey("getpos.door.next").Context);
            Assert.Equal(GHKeyContextKind.Direction, Catalog.GetSpecialKey("getdir.self2").Context);
            Assert.Equal(GHKeyContextKind.Play, Catalog.GetSpecialKey("run").Context);

            int unnamed = 0;
            foreach (GHCatalogSpecialKey s in Catalog.SpecialKeys)
            {
                if (!s.IsNamed)
                    unnamed++;
            }
            Assert.Equal(9, unnamed); /* NHKF_ESC and the eight travel and click keys */
        }

        [Fact]
        public void ClassifyTarget_PutsSpecialKeysFirst()
        {
            Assert.Equal(GHBindingTargetKind.SpecialKey, Catalog.ClassifyTarget("redraw"));
            Assert.Equal(GHBindingTargetKind.Command, Catalog.ClassifyTarget("kick"));
            Assert.Equal(GHBindingTargetKind.Nothing, Catalog.ClassifyTarget("nothing"));
            Assert.Equal(GHBindingTargetKind.Unknown, Catalog.ClassifyTarget("menu_next_page"));
        }

        [Fact]
        public void Parse_RejectsOtherVersions()
        {
            Assert.Throws<FormatException>(() => GHKeyBindingCatalog.Parse("V\t2\nC\tkick\t0\t4\tkick something\n"));
            Assert.Throws<FormatException>(() => GHKeyBindingCatalog.Parse("C\tkick\t0\t4\tkick something\n"));
            Assert.Throws<FormatException>(() => GHKeyBindingCatalog.Parse(""));
            Assert.NotNull(GHKeyBindingCatalog.Parse("V\t1\nC\tkick\t0\t4\tkick something\n"));
        }

        [Fact]
        public void AllDefaultKeyBytes_IncludesEveryRow()
        {
            ICollection<int> keys = Catalog.AllDefaultKeyBytes();
            Assert.Contains(0xA7, keys);   /* repeat.alternate */
            Assert.Contains(0xAA, keys);   /* M('*'), an extra default of a command the build lacks */
            Assert.Contains(0xDC, keys);   /* an unnamed click key */
            Assert.Contains(0xFC, keys);   /* CMD_TRAVEL */
            Assert.Contains(27, keys);     /* NHKF_ESC */
            Assert.Contains('h', keys);    /* help, an extra default */
            Assert.DoesNotContain(0x9F, keys);
            Assert.DoesNotContain(0, keys);
        }

        [Fact]
        public void DefaultTable_NumberPad()
        {
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            Assert.Equal("help", t.GetCommand('h'));
            Assert.Equal("kick", t.GetCommand('k'));
            Assert.Equal("kick", t.GetCommand(C('d')));
            Assert.Equal("jump", t.GetCommand('j'));
            Assert.Equal("loot", t.GetCommand('l'));
            Assert.Equal("untrap", t.GetCommand('u'));
            Assert.Equal("annotate", t.GetCommand(C('n')));
            Assert.Equal("handedness", t.GetCommand(M('1')));
            Assert.Equal(t.GetCommand('I'), t.GetCommand(M('0')));
            Assert.Equal("inventtype", t.GetCommand(M('0')));
            Assert.Null(t.GetCommand('8'));
            Assert.Null(t.GetCommand(M('3')));  /* bars is not in this build */
            Assert.Equal('G', t.GetSpecialKey("run"));
            Assert.Equal(GHKeyBindingSource.Default, t.GetOrigin('h').Source);
            Assert.True(t.Scheme.NumPad);
        }

        [Fact]
        public void DefaultTable_ViKeys()
        {
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementSchemes.ViKeys);
            Assert.Null(t.GetCommand('h'));
            Assert.Null(t.GetCommand('k'));
            Assert.Null(t.GetCommand('j'));
            Assert.Null(t.GetCommand('l'));
            Assert.Null(t.GetCommand('y'));
            Assert.Null(t.GetCommand('b'));
            Assert.Null(t.GetCommand('n'));
            Assert.Null(t.GetCommand('u'));
            Assert.Equal("kick", t.GetCommand(C('d')));
            Assert.Equal("help", t.GetCommand('?'));
            Assert.Null(t.GetCommand(M('0')));
            Assert.Equal("lootin", t.GetCommand('Y'));
        }

        [Fact]
        public void ApplyScheme_SwapsPcHackKeys()
        {
            GHEngineKeyTable t = Catalog.CreateBaseTable();
            t.BindKey('5', "kick", GHBindingOrigin.Default);
            t.ApplyScheme(GHMovementSchemes.NumberPad);
            Assert.Null(t.GetCommand('5'));
            Assert.Equal("kick", t.GetCommand(M('5')));

            t.ApplyScheme(GHMovementScheme.FromNumberPadOption(1));
            Assert.Equal("kick", t.GetCommand('5'));
            Assert.Null(t.GetCommand(M('5')));
            Assert.Null(t.GetCommand(M('0')));
        }

        [Fact]
        public void ApplyScheme_SwapsYAndZ()
        {
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementScheme.FromNumberPadOption(-1));
            Assert.Equal("zap", t.GetCommand('y'));
            Assert.Null(t.GetCommand('z'));        /* a direction key of the swapped scheme */
            Assert.Equal("cast", t.GetCommand('Y'));
            Assert.Equal("lootin", t.GetCommand('Z'));
            Assert.Equal("yell", t.GetCommand(M('z')));
        }

        [Fact]
        public void ApplyScheme_SwapsPhoneDigits()
        {
            GHEngineKeyTable t = Catalog.CreateBaseTable();
            t.BindKey(M('1'), "kick", GHBindingOrigin.Default);
            t.ApplyScheme(GHMovementScheme.FromNumberPadOption(3));
            Assert.Equal("kick", t.GetCommand(M('7')));
            Assert.Null(t.GetCommand(M('1')));
        }

        [Fact]
        public void ApplyScheme_RestoresTheDirectionKeysOfTheLastScheme()
        {
            GHEngineKeyTable t = Catalog.CreateDefaultTable(GHMovementSchemes.ViKeys);
            Assert.Null(t.GetCommand('h'));
            t.ApplyScheme(GHMovementSchemes.NumberPad);
            Assert.Equal("help", t.GetCommand('h'));
            Assert.Equal("lootout", t.GetCommand('y'));
        }

        [Fact]
        public void PlaySpecialKeyBytes_FollowTheScheme()
        {
            GHEngineKeyTable np = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            ICollection<int> b = np.PlaySpecialKeyBytes();
            Assert.Contains('G', b);
            Assert.Contains('F', b);
            Assert.Contains('m', b);
            Assert.Contains('g', b);
            Assert.Contains('5', b);
            Assert.Contains('0', b);
            Assert.Contains(']', b);
            Assert.Contains('n', b);
            Assert.Contains(1, b);
            Assert.Contains(0xA7, b);
            Assert.Contains(0xFC, b);
            Assert.DoesNotContain(18, b);  /* redraw is a prompt key */
            Assert.DoesNotContain('.', b); /* getdir.self */

            GHEngineKeyTable vi = Catalog.CreateDefaultTable(GHMovementSchemes.ViKeys);
            ICollection<int> v = vi.PlaySpecialKeyBytes();
            Assert.Contains('G', v);
            Assert.DoesNotContain('0', v);
            Assert.DoesNotContain(']', v);
            Assert.DoesNotContain('5', v);
        }

        [Fact]
        public void UsableByte_SkipsSchemeKeysAndSpecialKeys()
        {
            GHEngineKeyTable np = Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad);
            Assert.Equal(M('h'), np.UsableByte("handedness"));
            Assert.Equal(C('n'), np.UsableByte("annotate"));
            Assert.Equal(0, np.UsableByte("seeworn"));   /* ']' is doseeworn with number_pad */

            GHEngineKeyTable vi = Catalog.CreateDefaultTable(GHMovementSchemes.ViKeys);
            Assert.Equal(M('A'), vi.UsableByte("annotate"));
            Assert.Equal(']', vi.UsableByte("seeworn"));
            Assert.Equal(0, vi.UsableByte("terrain"));
        }

        [Fact]
        public void CommandText_CoversEveryNonWizardCommand()
        {
            List<string> missing = new List<string>();
            foreach (GHCatalogCommand c in Catalog.Commands)
            {
                if (c.IsWizardMode)
                {
                    Assert.Equal(GHKeyBindingCategory.Debug, GHKeyBindingCommandText.Category(c));
                    continue;
                }
                if (!GHKeyBindingCommandText.HasDisplayName(c.Name))
                    missing.Add(c.Name + " (name)");
                GHKeyBindingCategory cat = GHKeyBindingCommandText.Category(c);
                if (cat == GHKeyBindingCategory.Other && !new List<string>(GHKeyBindingCommandText.DeliberatelyOther).Contains(c.Name))
                    missing.Add(c.Name + " (category)");
            }
            Assert.Empty(missing);
        }

        [Fact]
        public void CommandText_CoversEveryNamedSpecialKey()
        {
            foreach (GHCatalogSpecialKey s in Catalog.SpecialKeys)
            {
                if (!s.IsNamed)
                    continue;
                Assert.NotEqual(s.Name, GHKeyBindingCommandText.SpecialKeyDisplayName(s.Name));
                Assert.NotEqual(GHKeyBindingCategory.Other, GHKeyBindingCommandText.SpecialKeyCategory(s.Name));
            }
        }

        [Fact]
        public void CommandText_OfferedCommands()
        {
            Assert.False(GHKeyBindingCommandText.IsOffered(Catalog.GetCommand("shell")));
            Assert.False(GHKeyBindingCommandText.IsOffered(Catalog.GetCommand("suspend")));
            Assert.False(GHKeyBindingCommandText.IsOffered(Catalog.GetCommand("deletesavedgame")));
            Assert.True(GHKeyBindingCommandText.IsOffered(Catalog.GetCommand("kick")));
            Assert.True(GHKeyBindingCommandText.IsOffered(Catalog.GetCommand("wizwish")));
            Assert.Equal("Debug", GHKeyBindingCommandText.CategoryDisplayName(GHKeyBindingCategory.Debug));
            Assert.Equal("Wield weapon", GHKeyBindingCommandText.DisplayName("wield"));
            Assert.Equal("frobnicate", GHKeyBindingCommandText.DisplayName("frobnicate"));
            Assert.Equal(GHKeyBindingCategory.Other, GHKeyBindingCommandText.Category("frobnicate"));
        }

        [Fact]
        public void CommandText_MovementNames()
        {
            Assert.Equal("Move north", GHKeyBindingCommandText.MoveDisplayName(GHMoveDir.N, GHMoveMode.Step));
            Assert.Equal("Move far north-west", GHKeyBindingCommandText.MoveDisplayName(GHMoveDir.NW, GHMoveMode.Far));
            Assert.Equal("Run south", GHKeyBindingCommandText.MoveDisplayName(GHMoveDir.S, GHMoveMode.Run));
            Assert.Equal("Go up", GHKeyBindingCommandText.MoveDisplayName(GHMoveDir.Up, GHMoveMode.Step));
            Assert.Equal("Go down", GHKeyBindingCommandText.MoveDisplayName(GHMoveDir.Down, GHMoveMode.Far));
            Assert.Equal("Run (prefix)", GHKeyBindingCommandText.ActionDisplayName(GHKeyTarget.FromName("run"), false));
            Assert.Equal("Game menu", GHKeyBindingCommandText.ActionDisplayName(GHKeyTarget.FromGui(GHGuiAction.GameMenu), false));
            Assert.Equal(GHKeyBindingCategory.Movement, GHKeyBindingCommandText.ActionCategory(GHKeyTarget.FromMove(GHMoveDir.E, GHMoveMode.Run), Catalog));
            Assert.Equal(GHKeyBindingCategory.Debug, GHKeyBindingCommandText.ActionCategory(GHKeyTarget.FromName("wizwish"), Catalog));
        }

        [Fact]
        public void ShortNames_FitTheKeycaps()
        {
            int max = GHKeyBindingCommandText.MaxShortNameLength;
            List<string> tooLong = new List<string>();
            foreach (GHCatalogCommand c in Catalog.Commands)
            {
                if (!GHKeyBindingCommandText.IsOffered(c) || c.IsWizardMode)
                    continue;
                string s = GHKeyBindingCommandText.ShortName(c.Name);
                if (s.Length == 0 || s.Length > max)
                    tooLong.Add(c.Name + " \"" + s + "\"");
            }
            foreach (GHCatalogSpecialKey k in Catalog.SpecialKeys)
            {
                if (!k.IsNamed)
                    continue;
                string s = GHKeyBindingCommandText.SpecialKeyShortName(k.Name);
                if (s.Length == 0 || s.Length > max)
                    tooLong.Add(k.Name + " \"" + s + "\"");
            }
            foreach (GHGuiAction a in Enum.GetValues(typeof(GHGuiAction)))
            {
                if (a == GHGuiAction.None)
                    continue;
                string s = GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromGui(a), false);
                if (s.Length == 0 || s.Length > max)
                    tooLong.Add("gui." + a + " \"" + s + "\"");
            }
            foreach (GHMoveDir d in Enum.GetValues(typeof(GHMoveDir)))
            {
                if (GHKeyBindingCommandText.DirectionAbbreviation(d).Length == 0)
                    continue;
                foreach (GHMoveMode m in Enum.GetValues(typeof(GHMoveMode)))
                {
                    string s = GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromMove(d, m), false);
                    if (s.Length == 0 || s.Length > max)
                        tooLong.Add("move " + d + " " + m + " \"" + s + "\"");
                }
            }
            Assert.Empty(tooLong);
            Assert.Equal("Take Out", GHKeyBindingCommandText.ShortName("itemsout"));
            Assert.Equal("Loot Out", GHKeyBindingCommandText.ShortName("lootout"));
            Assert.Equal("Menu", GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromGui(GHGuiAction.GameMenu), false));
            Assert.Equal("Zoom +", GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromGui(GHGuiAction.ZoomIn), false));
            Assert.Equal("Zoom -", GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromGui(GHGuiAction.ZoomOut), false));
        }

        [Fact]
        public void ShortNames_KeypadOperatorsShowTheirCharacter()
        {
            int[] operators = { '+', '-', '*', '/', '.', '0', '5' };
            foreach (int b in operators)
            {
                GHKeyTarget target = GHKeyTarget.FromKey(b);
                string s = GHKeyBindingCommandText.ActionShortName(target, false);
                Assert.Equal(((char)b).ToString(), s);
                Assert.Equal("Send key " + (char)b, GHKeyBindingCommandText.ActionDisplayName(target, false));
            }
        }

        [Fact]
        public void KeyDisplayText_Forms()
        {
            Assert.Equal("Shift+F5", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.F(5, GHKeyModifiers.Shift), false));
            Assert.Equal("F5", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.F(5), false));
            Assert.Equal("Ctrl+Shift+W", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.CtrlShift('w'), false));
            Assert.Equal("Alt+W", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Alt('w'), false));
            Assert.Equal("Option+W", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Alt('w'), true));
            Assert.Equal("Alt+Shift+W", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Alt('W'), false));
            Assert.Equal("Ctrl+D", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Key(C('d')), false));
            Assert.Equal("w", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Key('w'), false));
            Assert.Equal("W", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Key('W'), false));
            Assert.Equal("?", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Key('?'), false));
            Assert.Equal("Alt+!", GHKeyBindingCommandText.KeyDisplayText(KeyBindingTestData.Key(M('!')), false));
            Assert.Equal("Num 7", GHKeyBindingCommandText.KeyDisplayText(GHKeyIdentity.FromNamed(GHNamedKey.Kp7, GHKeyModifiers.None, GHPhysicalKey.None), false));
            Assert.Equal("Ctrl+Alt+Page Up", GHKeyBindingCommandText.KeyDisplayText(
                GHKeyIdentity.FromNamed(GHNamedKey.PageUp, GHKeyModifiers.Ctrl | GHKeyModifiers.Alt, GHPhysicalKey.None), false));
            Assert.Equal("159", GHKeyBindingCommandText.ClassicKeyDisplayText(0x9F, false));
        }

        [Fact]
        public void Categories_HaveDistinctNames_AndMacrosIsBetweenInterfaceAndDebug()
        {
            HashSet<string> names = new HashSet<string>();
            foreach (GHKeyBindingCategory c in Enum.GetValues(typeof(GHKeyBindingCategory)))
                Assert.True(names.Add(GHKeyBindingCommandText.CategoryDisplayName(c)), c.ToString());
            Assert.Equal("Macros", GHKeyBindingCommandText.CategoryDisplayName(GHKeyBindingCategory.Macros));
            Assert.Equal((int)GHKeyBindingCategory.Interface + 1, (int)GHKeyBindingCategory.Macros);
            Assert.Equal((int)GHKeyBindingCategory.Macros + 1, (int)GHKeyBindingCategory.Debug);
        }

        [Fact]
        public void CommandText_MacroNames()
        {
            GHKeyTarget rest = GHKeyTarget.FromName("macro.rest");
            Assert.Equal("Rest", GHKeyBindingCommandText.ActionDisplayName(rest, false));
            Assert.Equal("Rest", GHKeyBindingCommandText.ActionShortName(rest, false));
            Assert.Equal("Search 20", GHKeyBindingCommandText.ShortName("macro.search20"));
            Assert.Equal(GHKeyBindingCategory.Macros, GHKeyBindingCommandText.ActionCategory(rest, Catalog));
            Assert.Equal(GHKeyBindingCategory.Macros, GHKeyBindingCommandText.ActionCategory(rest, null));
            foreach (GHMacro macro in GHMacroSet.BuiltInOnly.BuiltIns)
                Assert.InRange(macro.Name.Length, 1, GHKeyBindingCommandText.MaxShortNameLength);

            GHKeyTarget mine = MacroTestData.KickWest.Target;
            Assert.Equal("Missing macro", GHKeyBindingCommandText.DisplayName("macro.ffffffff"));
            Assert.Equal("Missing macro", GHKeyBindingCommandText.ActionShortName(GHKeyTarget.FromName("macro.ffffffff"), false));
            Assert.Equal(GHKeyBindingCategory.Macros, GHKeyBindingCommandText.ActionCategory(GHKeyTarget.FromName("macro.ffffffff"), Catalog));
            GHMacroSet set = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest);
            try
            {
                GHKeyBindingCommandText.Macros = set;
                Assert.Same(set, GHKeyBindingCommandText.Macros);
                Assert.Equal("Kick west", GHKeyBindingCommandText.ActionDisplayName(mine, false));
                Assert.Equal("Kick west", GHKeyBindingCommandText.ActionShortName(mine, false));
            }
            finally
            {
                GHKeyBindingCommandText.Macros = null;
            }
            Assert.NotNull(GHKeyBindingCommandText.Macros);
        }
    }
}
