using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the engine rules the binding model follows from rhack(), ch2spkeys() and parsebindings(): the travel and
       click bytes, reqmenu after a prefix, the first special key on a byte, redraw, swaps and restores of special
       keys, per-layer saved marks and the catalog's flags */
    public class GHKeyBindingEngineRulesTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static GHKeyIdentity Key(int b)
        {
            return KeyBindingTestData.Key(b);
        }

        private static GHKeyTarget Name(string name)
        {
            return GHKeyTarget.FromName(name);
        }

        private static GHKeyBindingEditor NewEditor(bool viKeys = false, string optionsText = null)
        {
            GHOptionsFileBindings options = optionsText != null ? GHKeyBindingFile.ParseOptionsFileBindings(optionsText, Catalog) : null;
            return new GHKeyBindingEditor(Catalog, options, null, null, viKeys, false, false, null);
        }

        private static int SpecialKeyByte(GHKeyBindingEditor ed, string name)
        {
            return ed.Resolver.EffectiveTable.GetSpecialKey(name);
        }

        /* ---------- H2: the eight travel and click bytes ---------- */

        [Fact]
        public void ClickAndTravelBytes_AreReservedWhilePlaying()
        {
            ICollection<int> bytes = Catalog.ClickAndTravelKeyBytes();
            Assert.True(new HashSet<int> { 0xDC, 0xDD, 0xDE, 0xE0, 0xFB, 0xFC, 0xFD, 0xFE }.SetEquals(bytes));
            foreach (bool vi in new bool[] { false, true })
            {
                GHKeyBindingResolver r = KeyBindingTestData.Resolver(viKeys: vi);
                foreach (int b in bytes)
                {
                    GHKeyBindingDisplay d = r.Resolve(Key(b), GHKeyContextKind.Play);
                    Assert.True(d.IsLocked, "0x" + b.ToString("X2"));
                    Assert.True((d.Flags & GHKeyBindingFlags.Reserved) != 0);
                    Assert.Equal(GHKeyBindingResolver.ClickAndTravelOwner, d.ReservedOwner);
                    Assert.False(GHKeyBindingTemplates.IsFree(r, Key(b), GHKeyContextKind.Play));
                    Assert.True((r.Resolve(Key(b), GHKeyContextKind.Location).Flags & GHKeyBindingFlags.Reserved) == 0);
                }
            }
        }

        [Fact]
        public void DisplacedDoSeeWorn_IsNotRelocatedOntoAClickByte()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key(']'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Single(r.Relocations);
            Assert.Equal(Name("doseeworn"), r.Relocations[0].Action);
            int to = r.Relocations[0].To.ClassicByte;
            Assert.NotEqual(KeyBindingTestData.M(']'), to);
            Assert.DoesNotContain(to, Catalog.ClickAndTravelKeyBytes());
            Assert.Equal(to, SpecialKeyByte(ed, "doseeworn"));
        }

        [Fact]
        public void AssignOnAClickByte_IsRefused()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(KeyBindingTestData.Alt('^'), GHKeyContextKind.Play, Name("pray"));
            Assert.False(r.Succeeded);
            Assert.Contains("map clicks", r.RefusalReason);
            Assert.False(ed.CanUndo);
            Assert.False(ed.Assign(KeyBindingTestData.Alt('^'), GHKeyContextKind.Play, Name("run")).Succeeded);
        }

        [Fact]
        public void BindingOnAClickByte_IsDroppedOnLoad()
        {
            GHKeyBindingsFileReadResult r = GHKeyBindingFile.ParseKeyBindingsText("BINDINGS=M-^:pray\nBINDINGS=s:kick\n", Catalog);
            Assert.True(r.NeedsRewrite);
            Assert.Single(r.Diagnostics);
            Assert.Contains("map clicks", r.Diagnostics[0]);
            string t;
            Assert.False(r.Bindings.TryGetCommand(KeyBindingTestData.M('^'), out t));
            Assert.True(r.Bindings.TryGetCommand('s', out t));
            Assert.Equal(1, r.Bindings.CommandCount);
        }

        /* ---------- M2: reqmenu ---------- */

        [Fact]
        public void NoPickupTakesReqMenuAlong_InOneUndoStep()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('x'), GHKeyContextKind.Play, Name("nopickup"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal('x', SpecialKeyByte(ed, "nopickup"));
            Assert.Equal('x', SpecialKeyByte(ed, "reqmenu"));
            Assert.True(ed.Resolver.EffectiveTable.IsReqMenuEffective());
            Assert.True(ed.Resolver.HasKeyboardKey(Name("reqmenu"), GHKeyContextKind.Play));

            Assert.True(ed.Undo());
            Assert.False(ed.CanUndo);
            Assert.Equal('m', SpecialKeyByte(ed, "nopickup"));
            Assert.Equal('m', SpecialKeyByte(ed, "reqmenu"));
        }

        [Fact]
        public void ReqMenu_OnlyOnAPrefixKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult refused = ed.Assign(Key('k'), GHKeyContextKind.Play, Name("reqmenu"));
            Assert.False(refused.Succeeded);
            Assert.Equal(GHKeyBindingEditor.ReqMenuNeedsPrefixText, refused.RefusalReason);

            GHKeyBindingEditResult onRun = ed.Assign(Key('G'), GHKeyContextKind.Play, Name("reqmenu"));
            Assert.True(onRun.Succeeded, onRun.RefusalReason);
            Assert.Empty(onRun.Relocations);
            Assert.Equal('G', SpecialKeyByte(ed, "reqmenu"));
            Assert.Equal('G', SpecialKeyByte(ed, "run"));
            Assert.True(ed.Resolver.EffectiveTable.IsReqMenuEffective());
        }

        [Fact]
        public void ReqMenuWithoutAPrefix_IsNotShown()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetSpecialKey("reqmenu", 'K');
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(engine: e);
            Assert.False(r.EffectiveTable.IsReqMenuEffective());
            Assert.False(r.HasKeyboardKey(Name("reqmenu"), GHKeyContextKind.Play));
            Assert.DoesNotContain('K', r.EffectiveTable.PlaySpecialKeyBytes());

            GHKeyBindingResolver def = KeyBindingTestData.Resolver();
            Assert.True(def.EffectiveTable.IsReqMenuEffective());
            Assert.True(def.HasKeyboardKey(Name("reqmenu"), GHKeyContextKind.Play));
        }

        /* ---------- L2: the first special key of ch2spkeys() on a byte ---------- */

        [Fact]
        public void InactiveSpecialKey_ShadowsALaterOne_AndIsMovedOff()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetSpecialKey("nopickup", '-');
            GHKeyBindingResolver shadowed = KeyBindingTestData.Resolver(viKeys: true, engine: e);
            Assert.Empty(shadowed.EffectiveTable.SpecialKeysOn('-', GHKeyContextKind.Play)); /* fight.numpad is first, and off */
            Assert.DoesNotContain('-', shadowed.EffectiveTable.PlaySpecialKeyBytes());

            GHKeyBindingEditor ed = NewEditor(viKeys: true);
            GHKeyBindingEditResult r = ed.Assign(Key('-'), GHKeyContextKind.Play, Name("nopickup"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal('-', SpecialKeyByte(ed, "nopickup"));
            Assert.NotEqual('-', SpecialKeyByte(ed, "fight.numpad"));
            Assert.Contains(r.Relocations, x => x.Action == Name("fight.numpad"));
            Assert.True(HasNamed(ed.Resolver.EffectiveTable.SpecialKeysOn('-', GHKeyContextKind.Play), "nopickup"));
            Assert.Contains(Key('-'), ed.Resolver.KeysFor(Name("nopickup")));
        }

        private static bool HasNamed(List<GHCatalogSpecialKey> keys, string name)
        {
            foreach (GHCatalogSpecialKey k in keys)
            {
                if (k.Name == name)
                    return true;
            }
            return false;
        }

        /* ---------- L3: redraw ---------- */

        [Fact]
        public void Redraw_TakesAFrontendEntry_OrIsRefused()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('K'), GHKeyContextKind.Play, Name("redraw"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Contains(ed.FrontendEntries, x => x.Key == Key('K') && x.Target == Name("redraw"));
            int dummy;
            Assert.False(ed.EngineBindings.TryGetSpecialKey("redraw", out dummy));
            GHKeyBindingDisplay d = ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play);
            Assert.Equal(Name("redraw"), d.Action);
            Assert.Equal(GHKeyBindingLayer.Frontend, d.Layer);
            GHEngineKeyTable t = ed.Resolver.EffectiveTable;
            Assert.Equal("redraw", t.GetCommand(t.GetSpecialKey("redraw"))); /* the byte the entry sends runs redraw */

            GHKeyBindingEditor ed2 = NewEditor();
            Assert.True(ed2.Assign(KeyBindingTestData.Ctrl('r'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            GHKeyBindingEditResult refused = ed2.Assign(Key('K'), GHKeyContextKind.Play, Name("redraw"));
            Assert.False(refused.Succeeded);
            Assert.Contains("Ctrl+R", refused.RefusalReason);
        }

        /* ---------- L4: swap and restore ---------- */

        [Fact]
        public void Swap_SpecialKeyWithAnEmptyExtendedKey_IsRefused()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Swap(Key('G'), KeyBindingTestData.F(5), GHKeyContextKind.Play);
            Assert.False(r.Succeeded);
            Assert.Contains("Run (prefix)", r.RefusalReason);
            Assert.False(ed.CanUndo);
            Assert.Equal(Name("run"), ed.Resolver.Resolve(Key('G'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void RestoreDefault_ReportsTheCommandThatLostItsKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult a = ed.Assign(Key('F'), GHKeyContextKind.Play, Name("pray"));
            Assert.True(a.Succeeded, a.RefusalReason);
            Assert.Single(a.Relocations);
            GHKeyIdentity fightKey = a.Relocations[0].To;

            GHKeyBindingEditResult r = ed.RestoreDefault(fightKey, GHKeyContextKind.Play);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Contains("Pray lost F.", r.Toast);
            Assert.Contains("Pray lost F.", r.Notes);
            Assert.Equal(Name("fight"), ed.Resolver.Resolve(Key('F'), GHKeyContextKind.Play).Action);
        }

        /* ---------- L5: per-layer saved marks ---------- */

        [Fact]
        public void FailedSecondWrite_LeavesOnlyTheFrontendLayerToSave()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            ed.MarkEngineSaved();
            Assert.False(ed.EngineLayerChanged);
            Assert.True(ed.FrontendLayerChanged);
            Assert.True(ed.NeedsSave);
            ed.MarkFrontendSaved();
            Assert.False(ed.FrontendLayerChanged);
            Assert.False(ed.NeedsSave);
        }

        /* ---------- L16 and the CASUALMODECMD flag ---------- */

        [Fact]
        public void Catalog_ReadsFlagsAboveBit32()
        {
            GHKeyBindingCatalog c = GHKeyBindingCatalog.Parse("V\t1\nC\tkick\t100000000\t4\tkick something\nC\tall\tffffffffffffffff\t0\tall flags\n");
            Assert.Equal(0x100000000UL, c.GetCommand("kick").Flags);
            Assert.Equal(ulong.MaxValue, c.GetCommand("all").Flags);
            Assert.False(c.GetCommand("kick").IsWizardMode);
            Assert.True(c.GetCommand("all").IsWizardMode);
        }

        [Fact]
        public void CasualModeCommands_AreNotOffered()
        {
            GHKeyBindingCatalog c = GHKeyBindingCatalog.Parse("V\t1\nC\tcasual\t400\t0\tcasual only\nC\tkick\t0\t4\tkick something\n");
            Assert.True(c.GetCommand("casual").IsCasualMode);
            Assert.False(GHKeyBindingCommandText.IsOffered(c.GetCommand("casual")));
            Assert.True(GHKeyBindingCommandText.IsOffered(c.GetCommand("kick")));
            Assert.True(Catalog.GetCommand("deletesavedgame").IsCasualMode);
        }

        /* ---------- Repeat and Fight buttons ---------- */

        private static int[] SpecialKeys(GHKeyBindingEditor ed)
        {
            int[] keys = new int[GHKeyBindingCatalog.NhkfFight + 1];
            keys[GHKeyBindingCatalog.NhkfDoAgain] = SpecialKeyByte(ed, "repeat");
            keys[GHKeyBindingCatalog.NhkfFight] = SpecialKeyByte(ed, "fight");
            return keys;
        }

        [Fact]
        public void RepeatAndFightButtons_FollowTheirMovedKeys()
        {
            Assert.Equal(GHKeyBindingCatalog.NhkfDoAgain, Catalog.GetSpecialKeyNhkf("repeat"));
            Assert.Equal(GHKeyBindingCatalog.NhkfFight, Catalog.GetSpecialKeyNhkf("fight"));

            GHKeyBindingEditor ed = NewEditor();
            Assert.Equal(1, GHKeyBindingCatalog.ButtonSpecialKeyByte(1, SpecialKeys(ed)));
            Assert.Equal('F', GHKeyBindingCatalog.ButtonSpecialKeyByte('F', SpecialKeys(ed)));

            Assert.True(ed.Assign(Key(1), GHKeyContextKind.Play, Name("apply")).Succeeded);
            Assert.True(ed.Assign(Key('F'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            int repeat = GHKeyBindingCatalog.ButtonSpecialKeyByte(1, SpecialKeys(ed));
            int fight = GHKeyBindingCatalog.ButtonSpecialKeyByte('F', SpecialKeys(ed));
            Assert.Equal(SpecialKeyByte(ed, "repeat"), repeat);
            Assert.Equal(SpecialKeyByte(ed, "fight"), fight);
            Assert.True(repeat > 1);
            Assert.True(fight > 0 && fight != 'F');
        }

        [Fact]
        public void ButtonSpecialKeyByte_IsZeroWhenNotKnown()
        {
            int[] keys = SpecialKeys(NewEditor());
            Assert.Equal(0, GHKeyBindingCatalog.ButtonSpecialKeyByte('a', keys));
            Assert.Equal(0, GHKeyBindingCatalog.ButtonSpecialKeyByte(1, null));
            Assert.Equal(0, GHKeyBindingCatalog.ButtonSpecialKeyByte(1, new int[1]));
            keys[GHKeyBindingCatalog.NhkfDoAgain] = 0;
            keys[GHKeyBindingCatalog.NhkfFight] = 256;
            Assert.Equal(0, GHKeyBindingCatalog.ButtonSpecialKeyByte(1, keys));
            Assert.Equal(0, GHKeyBindingCatalog.ButtonSpecialKeyByte('F', keys));
        }

        /* ---------- The command a key runs while playing ---------- */

        private sealed class TableLookups : IGHKeyResolveLookups
        {
            private readonly GHEngineKeyTable _table;

            public TableLookups(GHEngineKeyTable table)
            {
                _table = table;
            }

            public int GetUsableCommandByte(string commandName)
            {
                return _table.UsableByte(commandName);
            }

            public int GetSpecialKeyNhkf(string specialKeyName)
            {
                return Catalog.GetSpecialKeyNhkf(specialKeyName);
            }

            public bool IsClickOrTravelByte(int b)
            {
                return Catalog.ClickAndTravelKeyBytes().Contains(b);
            }
        }

        /* The key's command by the editor's bindings and further keymap.gnh lines, while a location prompt is waiting */
        private static string CommandInPlay(GHKeyBindingEditor ed, GHKeyIdentity id, string keymapLines = "")
        {
            GHEngineKeyTable table = ed.Resolver.EffectiveTable;
            GHKeyMapResolver map = GHKeyMapResolver.Create(GHKeyBindingFile.ParseKeymapText(ed.FormatKeymapText("\n") + keymapLines).Entries);
            byte[] state = new byte[24];
            state[0] = 2; /* in_getpos */
            string command = map.CommandInPlay(id, state, true, new TableLookups(table), b => table.GetCommand(b));
            Assert.Equal(2, state[0]);
            return command;
        }

        [Fact]
        public void CommandInPlay_FollowsTheBindings()
        {
            GHKeyIdentity ctrlP = Key(KeyBindingTestData.C('p'));
            GHKeyIdentity f5 = KeyBindingTestData.F(5);
            GHKeyIdentity altM = Key(KeyBindingTestData.M('m'));

            GHKeyBindingEditor ed = NewEditor();
            Assert.Equal("prevmsg", CommandInPlay(ed, ctrlP));
            Assert.NotEqual("prevmsg", CommandInPlay(ed, f5));
            Assert.Null(CommandInPlay(ed, Key(27)));
            Assert.Null(CommandInPlay(ed, default(GHKeyIdentity)));

            foreach (GHKeyIdentity id in new GHKeyIdentity[] { f5, altM })
                Assert.True(ed.Assign(id, GHKeyContextKind.Play, Name("prevmsg")).Succeeded);
            foreach (GHKeyIdentity id in new GHKeyIdentity[] { ctrlP, f5, altM })
                Assert.Equal("prevmsg", CommandInPlay(ed, id));

            foreach (GHKeyIdentity id in new GHKeyIdentity[] { ctrlP, f5, altM })
            {
                Assert.True(ed.Assign(id, GHKeyContextKind.Play, Name("kick")).Succeeded);
                Assert.Equal("kick", CommandInPlay(ed, id));
            }
        }

        [Fact]
        public void CommandInPlay_FollowsPositionalLettersAndKeyEntries()
        {
            GHKeyIdentity altRussianP = GHKeyIdentity.From(GHPhysicalKey.KeyP, "\u0437", false, false, true);
            GHKeyBindingEditor ed = NewEditor();
            Assert.Equal("pray", CommandInPlay(ed, altRussianP));
            Assert.True(ed.Assign(Key(KeyBindingTestData.M('p')), GHKeyContextKind.Play, Name("prevmsg")).Succeeded);
            Assert.Equal("prevmsg", CommandInPlay(ed, altRussianP));

            GHKeyIdentity f8 = KeyBindingTestData.F(8);
            Assert.Equal("prevmsg", CommandInPlay(NewEditor(), f8, "KEYMAP=<f8>:key:^p\n"));
            Assert.Equal("wield", CommandInPlay(NewEditor(), f8, "KEYMAP=<f8>:key:w\n"));
        }

        /* ---------- Nits ---------- */

        [Fact]
        public void KeyPhrase_NamesTheKeyOfACode()
        {
            Assert.Equal("key +", GHKeyBindingCommandText.KeyPhrase('+', false));
            Assert.Equal("key Alt+!", GHKeyBindingCommandText.KeyPhrase(KeyBindingTestData.M('!'), false));
            Assert.Equal("key Option+!", GHKeyBindingCommandText.KeyPhrase(KeyBindingTestData.M('!'), true));
            Assert.Equal("key 159", GHKeyBindingCommandText.KeyPhrase(0x9F, false));
            Assert.Equal("Send key +", GHKeyBindingCommandText.ActionDisplayName(GHKeyTarget.FromKey('+'), false));
        }

        [Fact]
        public void Input_IsADeepCopy()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetCommand('K', "kick", false);
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), Name("search")));
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(engine: e, frontend: fe);

            GHKeyBindingResolverInput copy = r.Input;
            copy.EngineBindings.SetCommand('J', "jump", false);
            copy.FrontendEntries.Add(new GHKeyMapEntry(KeyBindingTestData.F(6), Name("kick")));

            string t;
            Assert.False(r.Input.EngineBindings.TryGetCommand('J', out t));
            Assert.Single(r.Input.FrontendEntries);
        }
    }
}
