using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the editor: layer choice, toasts, special-key relocation, protected actions, scheme locks, internal keys,
       migration from the options file, pending changes, templates and undo */
    public class GHKeyBindingEditorTests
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

        private static GHKeyBindingEditor NewEditor(bool viKeys = false, string optionsText = null, GHEngineBindings engine = null,
            List<GHKeyMapEntry> frontend = null, bool running = false)
        {
            GHOptionsFileBindings options = optionsText != null ? GHKeyBindingFile.ParseOptionsFileBindings(optionsText, Catalog) : null;
            return new GHKeyBindingEditor(Catalog, options, engine, frontend, viKeys, false, running,
                running ? GHKeyBindingResolver.GuiScheme(viKeys) : null);
        }

        private static string EngineCommand(GHKeyBindingEditor ed, int b)
        {
            string t;
            return ed.EngineBindings.TryGetCommand(b, out t) ? t : null;
        }

        [Fact]
        public void Assign_ExtendedKey_GoesToTheFrontendLayer()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search"));
            Assert.True(r.Succeeded);
            Assert.True(r.Changed);
            Assert.Null(r.Toast);
            Assert.False(r.NeedsAttention);
            Assert.False(r.IsPending);
            Assert.Single(ed.FrontendEntries);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Equal(Name("search"), ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).Action);
            Assert.True(ed.NeedsSave);
            Assert.True(ed.FrontendLayerChanged);
            Assert.False(ed.EngineLayerChanged);
        }

        [Fact]
        public void Assign_ClassicKey_GoesToTheEngineLayer_AndGivesTheDisplacedCommandAnInternalKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.Succeeded);
            Assert.Equal("s was Search. Search now has no key.", r.Toast);
            Assert.True(r.NeedsAttention);
            Assert.Equal(Name("search"), r.DisplacedAction);
            Assert.Equal("kick", EngineCommand(ed, 's'));
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("search"));
            Assert.Empty(ed.FrontendEntries);
            Assert.Equal(GHKeyBindingSource.ThisScreen, ed.Resolver.Resolve(Key('s'), GHKeyContextKind.Play).Source);

            Assert.True(ed.Undo());
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.True(ed.CanRedo);
            Assert.True(ed.Redo());
            Assert.Equal("kick", EngineCommand(ed, 's'));
        }

        [Fact]
        public void Assign_ToastWhenTheDisplacedActionKeepsAKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('h'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.Succeeded);
            Assert.Equal("h was Help.", r.Toast);
            Assert.False(r.NeedsAttention);
            Assert.Equal(0, ed.EngineBindings.InternalKeyOf("help"));
        }

        [Fact]
        public void Assign_RelocatesASpecialKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('G'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.Succeeded);
            Assert.Single(r.Relocations);
            Assert.Equal(Name("run"), r.Relocations[0].Action);
            Assert.Equal(KeyBindingTestData.M('b'), r.Relocations[0].To.ClassicByte);
            Assert.Equal("G was Run (prefix). Run (prefix) moved to Alt+B.", r.Toast);
            Assert.True(r.NeedsAttention);
            int b;
            Assert.True(ed.EngineBindings.TryGetSpecialKey("run", out b));
            Assert.Equal(KeyBindingTestData.M('b'), b);
            Assert.Equal(Name("run"), ed.Resolver.Resolve(KeyBindingTestData.Alt('b'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void Assign_SpecialKeyMovesIt()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('R'), GHKeyContextKind.Play, Name("run"));
            Assert.True(r.Succeeded);
            Assert.Equal("R was Remove accessory. Remove accessory now has no key.", r.Toast);
            Assert.True(r.NeedsAttention);
            int b;
            Assert.True(ed.EngineBindings.TryGetSpecialKey("run", out b));
            Assert.Equal('R', b);
            Assert.NotEqual(0, ed.EngineBindings.InternalKeyOf("remove"));
            Assert.False(ed.Resolver.Resolve(Key('G'), GHKeyContextKind.Play).HasAction);

            GHKeyBindingEditResult wrong = ed.Assign(Key('v'), GHKeyContextKind.Play, Name("getpos.door.next"));
            Assert.False(wrong.Succeeded);
            Assert.Contains("while choosing a location", wrong.RefusalReason);
        }

        [Fact]
        public void Clear_SpecialKey_IsRefused()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Clear(Key('G'), GHKeyContextKind.Play);
            Assert.False(r.Succeeded);
            Assert.Contains("Run (prefix)", r.RefusalReason);
            Assert.False(ed.CanUndo);
        }

        [Fact]
        public void ProtectedActions_KeepAKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult hash = ed.Clear(Key('#'), GHKeyContextKind.Play);
            Assert.False(hash.Succeeded);
            Assert.Contains("(#)", hash.RefusalReason);
            GHKeyBindingEditResult hash2 = ed.Assign(Key('#'), GHKeyContextKind.Play, Name("kick"));
            Assert.False(hash2.Succeeded);

            GHKeyBindingEditResult menu = ed.Clear(KeyBindingTestData.F(10), GHKeyContextKind.Play);
            Assert.False(menu.Succeeded);
            Assert.Contains("Game Menu", menu.RefusalReason);

            Assert.True(ed.Assign(KeyBindingTestData.F(9), GHKeyContextKind.Play, GHKeyTarget.FromGui(GHGuiAction.GameMenu)).Succeeded);
            Assert.True(ed.Clear(KeyBindingTestData.F(10), GHKeyContextKind.Play).Succeeded);
            Assert.False(ed.Resolver.Resolve(KeyBindingTestData.F(10), GHKeyContextKind.Play).HasAction);
            Assert.False(ed.Resolver.Resolve(KeyBindingTestData.F(10, GHKeyModifiers.Shift), GHKeyContextKind.Play).HasAction);

            Assert.True(ed.RestoreDefault(KeyBindingTestData.F(10), GHKeyContextKind.Play).Succeeded);
            Assert.Equal(GHKeyTarget.FromGui(GHGuiAction.GameMenu),
                ed.Resolver.Resolve(KeyBindingTestData.F(10, GHKeyModifiers.Shift), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void SchemeKeysAndCountDigits_AreLocked()
        {
            GHKeyBindingEditor np = NewEditor();
            GHKeyBindingEditResult r = np.Assign(Key('8'), GHKeyContextKind.Play, Name("kick"));
            Assert.False(r.Succeeded);
            Assert.Contains("Movement keys", r.RefusalReason);
            Assert.False(np.Assign(KeyBindingTestData.Alt('1'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.False(np.Assign(Key('8'), GHKeyContextKind.Location, Name("getpos.door.next")).Succeeded);

            /* a key the scheme owns only in a location prompt takes a frontend entry */
            GHKeyBindingEditResult loc = np.Assign(Key('n'), GHKeyContextKind.Location, Name("getpos.door.next"));
            Assert.True(loc.Succeeded, loc.RefusalReason);
            Assert.True(np.EngineBindings.IsEmpty);
            Assert.Single(np.FrontendEntries);
            Assert.Equal(Name("getpos.door.next"), np.Resolver.Resolve(Key('n'), GHKeyContextKind.Location).Action);
            Assert.True(np.Assign(Key('y'), GHKeyContextKind.Location, GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Step)).Succeeded);

            GHKeyBindingEditor vi = NewEditor(viKeys: true);
            GHKeyBindingEditResult c = vi.Assign(Key('1'), GHKeyContextKind.Play, Name("kick"));
            Assert.False(c.Succeeded);
            Assert.Contains("count", c.RefusalReason);
            Assert.False(vi.Assign(Key('k'), GHKeyContextKind.Play, GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)).Succeeded);
        }

        [Fact]
        public void SetScheme_DropsTheScreensBindingsOnTheNewSchemesKeys()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('h'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            GHKeyBindingEditResult r = ed.SetScheme(true);
            Assert.True(r.Succeeded);
            Assert.True(ed.DefaultViKeys);
            Assert.Null(EngineCommand(ed, 'h'));
            Assert.Single(r.Notes);
            Assert.Equal("1 binding on h was removed: Vi-keys uses that key.", r.Notes[0]);
            Assert.True(r.NeedsAttention);
            Assert.True(ed.DefaultViKeysChanged);

            Assert.True(ed.Undo());
            Assert.False(ed.DefaultViKeys);
            Assert.Equal("kick", EngineCommand(ed, 'h'));
        }

        [Fact]
        public void SetScheme_IsRefusedWhenTheOptionsFileSetsNumberPad()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "OPTIONS=number_pad:2\n");
            Assert.True(ed.SchemeSetByOptionsFile);
            GHKeyBindingEditResult r = ed.SetScheme(true);
            Assert.False(r.Succeeded);
            Assert.Equal("Set by your options file (number_pad:2).", r.RefusalReason);
        }

        [Fact]
        public void InternalKeys_RunOut()
        {
            GHKeyBindingEditor ed = NewEditor();
            int expected = GHInternalKeys.FreeKeys(Catalog, Catalog.CreateDefaultTable(GHMovementSchemes.NumberPad)).Count;
            int successes = 0;
            string refusal = null;
            int guard;
            for (guard = 0; guard < 80 && refusal == null; guard++)
            {
                GHKeyBindingResolver r = ed.Resolver;
                GHKeyIdentity pick = default(GHKeyIdentity);
                foreach (GHCatalogCommand c in Catalog.Commands)
                {
                    int k = c.DefaultKey;
                    if (c.IsWizardMode || !GHKeyBindingCommandText.IsOffered(c) || !((k >= 'a' && k <= 'z') || (k >= 'A' && k <= 'Z')))
                        continue;
                    List<GHKeyIdentity> keys = r.KeysFor(Name(c.Name), GHKeyContextKind.Play);
                    if (keys.Count == 1 && keys[0] == Key(k))
                    {
                        pick = keys[0];
                        break;
                    }
                }
                Assert.False(pick.IsEmpty);
                GHKeyBindingEditResult res = ed.Clear(pick, GHKeyContextKind.Play);
                if (res.Succeeded)
                    successes++;
                else
                    refusal = res.RefusalReason;
            }
            Assert.Equal(GHKeyBindingEditor.NoInternalKeysLeftText, refusal);
            Assert.Equal(expected, successes);
            Assert.Equal(expected, ed.EngineBindings.InternalKeys.Count);
        }

        [Fact]
        public void InternalKeys_AreReleasedWhenAUsableByteReturns()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Clear(Key('s'), GHKeyContextKind.Play).Succeeded);
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("search"));
            GHKeyBindingEditResult r = ed.RestoreDefault(Key('s'), GHKeyContextKind.Play);
            Assert.True(r.Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);
        }

        [Fact]
        public void InternalKeys_ForACommandThatNeverHadAKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, Name("terrain")).Succeeded);
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("terrain"));
            Assert.Equal(0x9F, ed.Resolver.UsableByte("terrain"));
            Assert.True(ed.Clear(KeyBindingTestData.F(6), GHKeyContextKind.Play).Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Empty(ed.FrontendEntries);
        }

        [Fact]
        public void Load_MovesStaleInternalKeys_AndGivesNamedOrphansAKey()
        {
            GHKeyBindingsFileReadResult file = GHKeyBindingFile.ParseKeyBindingsText("BINDINGS=s:kick\nBINDINGS=167:search\n", Catalog);
            GHKeyBindingEditor ed = NewEditor(engine: file.Bindings);
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("search"));
            Assert.True(ed.NeedsSave);
            Assert.False(ed.CanUndo);

            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(new GHKeyMapEntry(KeyBindingTestData.F(7), Name("terrain")));
            GHKeyBindingEditor ed2 = NewEditor(frontend: fe);
            Assert.Equal(0x9F, ed2.EngineBindings.InternalKeyOf("terrain"));
            Assert.True(ed2.EngineLayerChanged);

            GHKeyBindingEditor ed3 = NewEditor();
            Assert.False(ed3.NeedsSave);
        }

        [Fact]
        public void Migrate_MovesTheOptionsFileBindings()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "BINDINGS=K:search\nOPTIONS=color\nBINDINGS=x:menu_next_page\n");
            Assert.Equal(GHKeyBindingSource.OptionsFile, ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Source);
            GHKeyBindingEditResult r = ed.MigrateFromOptionsFile();
            Assert.True(r.Succeeded);
            Assert.Equal("1 binding was moved from your options file.", r.Toast);
            Assert.False(r.NeedsAttention);
            Assert.Equal("search", EngineCommand(ed, 'K'));
            Assert.Equal(new int[] { 1 }, new List<int>(ed.OptionsFileLinesToComment).ToArray());
            Assert.Empty(ed.OptionsFile.Items);
            Assert.Single(ed.OptionsFile.Kept);
            Assert.Equal(GHKeyBindingSource.ThisScreen, ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Source);

            Assert.True(ed.Undo());
            Assert.Single(ed.OptionsFile.Items);
            Assert.Empty(ed.OptionsFileLinesToComment);
            Assert.True(ed.MigrateFromOptionsFile().Succeeded);
        }

        [Fact]
        public void Migrate_SavedClearsTheHistory()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "BINDINGS=K:search\n");
            Assert.True(ed.MigrateFromOptionsFile().Succeeded);
            Assert.True(ed.CanUndo);
            ed.MarkSaved();
            ed.ClearHistory();
            Assert.False(ed.CanUndo);
            Assert.False(ed.CanRedo);
            Assert.False(ed.Undo());
            Assert.False(ed.NeedsSave);
            Assert.Equal("search", EngineCommand(ed, 'K'));
            Assert.Empty(ed.OptionsFile.Items);
        }

        [Fact]
        public void Pending_InARunningGame()
        {
            GHKeyBindingEditor ed = NewEditor(running: true);
            GHKeyBindingEditResult r = ed.Assign(Key('K'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.IsPending);
            Assert.True(ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).IsPending);
            Assert.True(ed.HasPendingChanges);
            GHKeyBindingEditResult f = ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search"));
            Assert.False(f.IsPending);
            Assert.Equal(GHKeyBindingSource.ThisScreen, ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).Source);
        }

        [Fact]
        public void Swap_ExchangesActions()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Swap(Key('o'), Key('c'), GHKeyContextKind.Play);
            Assert.True(r.Succeeded);
            Assert.Equal("o and c were swapped.", r.Toast);
            Assert.False(r.NeedsAttention);
            Assert.Equal(Name("close"), ed.Resolver.Resolve(Key('o'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("open"), ed.Resolver.Resolve(Key('c'), GHKeyContextKind.Play).Action);
            Assert.Empty(ed.EngineBindings.InternalKeys);
        }

        [Fact]
        public void Movement_OnAClassicKeyGoesToTheFrontendLayer()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('w'), GHKeyContextKind.Play, GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step));
            Assert.True(r.Succeeded);
            Assert.Equal("w was Wield weapon. Wield weapon now has no key.", r.Toast);
            Assert.True(r.NeedsAttention);
            Assert.True(ed.EngineBindings.IsEmpty); /* wield keeps its byte 'w' in the engine */
            Assert.Single(ed.FrontendEntries);

            GHKeyBindingEditResult k = ed.Assign(Key('w'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(k.Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty); /* the movement entry hides the engine binding, so kick is a frontend entry */
            Assert.Equal(Name("kick"), ed.Resolver.Resolve(Key('w'), GHKeyContextKind.Play).Action);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), ed.Resolver.Resolve(Key('w'), GHKeyContextKind.Direction).Action);

            GHKeyBindingEditResult restore = ed.RestoreDefault(Key('w'), GHKeyContextKind.Play);
            Assert.True(restore.Succeeded);
            Assert.Empty(ed.FrontendEntries);
            Assert.Equal(Name("wield"), ed.Resolver.Resolve(Key('w'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void AltZero_TakesAFrontendEntry_AndCtrlShiftAliasDisplacesNothing()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(KeyBindingTestData.Alt('0'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Equal(Name("kick"), ed.Resolver.Resolve(KeyBindingTestData.Alt('0'), GHKeyContextKind.Play).Action);

            GHKeyBindingEditResult cs = ed.Assign(KeyBindingTestData.CtrlShift('w'), GHKeyContextKind.Play, Name("wield"));
            Assert.True(cs.Succeeded);
            Assert.Null(cs.Toast);
            Assert.Equal(GHKeyTargetKind.None, cs.DisplacedAction.Kind);
        }

        [Fact]
        public void SetKeyCode_WritesAKeyEntry()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.SetKeyCode(KeyBindingTestData.F(8), KeyBindingTestData.M('!'));
            Assert.True(r.Succeeded);
            Assert.Equal(GHKeyTarget.FromKey(KeyBindingTestData.M('!')), ed.Resolver.Resolve(KeyBindingTestData.F(8), GHKeyContextKind.Location).Action);
            Assert.False(ed.SetKeyCode(KeyBindingTestData.F(8), 0).Succeeded);
            Assert.Contains("KEYMAP=<f8>:key:M-!", ed.FormatKeymapText("\n"));
        }

        [Fact]
        public void ResetAll_RemovesEveryChange()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            GHKeyBindingEditResult r = ed.ResetAll();
            Assert.True(r.Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Empty(ed.FrontendEntries);
            Assert.True(ed.Undo());
            Assert.False(ed.EngineBindings.IsEmpty);
            Assert.Single(ed.FrontendEntries);
        }

        [Fact]
        public void ApplyTemplate_IsOneUndoStep()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.Wasd, new GHKeyBindingTemplateOptions(),
                GHKeyboardLayout.EnglishUs, ed.Resolver);
            GHKeyBindingEditResult r = ed.ApplyTemplate(plan);
            Assert.True(r.Succeeded);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), ed.Resolver.Resolve(Key('w'), GHKeyContextKind.Play).Action);
            Assert.True(ed.Resolver.HasKeyboardKey(Name("wield"), GHKeyContextKind.Play));
            Assert.True(ed.EngineBindings.IsEmpty);

            GHTemplatePlan vi = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.ViKeys, null, GHKeyboardLayout.EnglishUs, ed.Resolver);
            Assert.True(ed.ApplyTemplate(vi).Succeeded);
            Assert.True(ed.DefaultViKeys);
            foreach (GHKeyMapEntry e in ed.FrontendEntries)
                Assert.NotEqual(GHKeyTargetKind.Move, e.Target.Kind);

            Assert.True(ed.Undo());
            Assert.False(ed.DefaultViKeys);
            Assert.True(ed.Undo());
            Assert.Empty(ed.FrontendEntries);

            GHTemplatePlan def = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.GnollHackDefault, null, null, ed.Resolver);
            Assert.True(def.ResetAll);
        }
    }
}
