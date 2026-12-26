using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the editor: layer choice, toasts, special-key relocation, protected actions, scheme locks, internal keys,
       pending changes, templates and undo */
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
            List<GHKeyMapEntry> frontend = null, bool running = false, string activeTemplateId = null, GHMacroSet macros = null)
        {
            GHOptionsFileBindings options = optionsText != null ? GHKeyBindingFile.ParseOptionsFileBindings(optionsText, Catalog) : null;
            return new GHKeyBindingEditor(Catalog, options, engine, frontend, viKeys, false, running,
                running ? GHKeyBindingResolver.GuiScheme(viKeys) : null, activeTemplateId: activeTemplateId,
                macros: macros ?? GHMacroSet.BuiltInOnly);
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
        public void OptionsFileBinding_IsOverriddenButNotChanged()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "BINDINGS=K:search\n");
            Assert.Equal(GHKeyBindingSource.OptionsFile, ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Source);
            Assert.True(ed.Assign(Key('K'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            GHKeyBindingDisplay d = ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play);
            Assert.Equal(GHKeyBindingSource.ThisScreen, d.Source);
            Assert.Equal(Name("kick"), d.Action);
            Assert.Equal('K', Assert.Single(ed.OptionsFile.Items).Key);

            Assert.True(ed.ResetAll().Succeeded);
            Assert.Equal(GHKeyBindingSource.OptionsFile, ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Source);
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
        public void Clear_OfAnAddedMovementKey_DoesNotWarnWhenTheMovementHasNoKeyByDefault()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('a'), GHKeyContextKind.Play, GHKeyTarget.FromMove(GHMoveDir.Up, GHMoveMode.Step)).Succeeded);

            GHKeyBindingEditResult r = ed.Clear(Key('a'), GHKeyContextKind.Play);
            Assert.True(r.Succeeded);
            Assert.Equal("a was Go up.", r.Toast);
            Assert.False(r.NeedsAttention);
            Assert.Equal(Name("apply"), ed.Resolver.Resolve(Key('a'), GHKeyContextKind.Play).Action);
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

        /* ---------- Custom templates ---------- */

        private const string IdA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string IdB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        /* K kicks in the engine layer, and F7 shows the terrain from the frontend layer, which gives terrain an
           internal key */
        private static GHKeyBindingSnapshot OtherSnapshot()
        {
            GHKeyBindingEditor other = NewEditor();
            Assert.True(other.Assign(Key('K'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(other.Assign(KeyBindingTestData.F(7), GHKeyContextKind.Play, Name("terrain")).Succeeded);
            return other.CurrentSnapshot();
        }

        [Fact]
        public void LoadSnapshot_ReplacesBothLayersAndSetsTheIdInOneStep()
        {
            GHKeyBindingSnapshot snapshot = OtherSnapshot();
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            string engineBefore = ed.FormatKeyBindingsText("\n");
            string keymapBefore = ed.FormatKeymapText("\n");

            GHKeyBindingEditResult r = ed.LoadSnapshot(snapshot, IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Null(r.Toast);
            Assert.Empty(r.Notes);
            Assert.False(r.NeedsAttention);
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.True(ed.EngineBindings.ContentEquals(snapshot.Engine));
            Assert.Equal(GHKeyBindingFile.FormatKeymapText(snapshot.Frontend, "\n"), ed.FormatKeymapText("\n"));
            Assert.Equal(Name("kick"), ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("search"), ed.Resolver.Resolve(Key('s'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("terrain"), ed.Resolver.Resolve(KeyBindingTestData.F(7), GHKeyContextKind.Play).Action);
            Assert.True(ed.Matches(snapshot));

            Assert.True(ed.Undo());
            Assert.Null(ed.ActiveTemplateId);
            Assert.Equal(engineBefore, ed.FormatKeyBindingsText("\n"));
            Assert.Equal(keymapBefore, ed.FormatKeymapText("\n"));
            Assert.True(ed.Redo());
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.True(ed.Matches(snapshot));
        }

        [Fact]
        public void LoadSnapshot_SameSnapshotAndIdIsNoChange()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            GHKeyBindingSnapshot current = ed.CurrentSnapshot();
            Assert.True(ed.Matches(current));

            /* Only the active template changes */
            GHKeyBindingEditResult r = ed.LoadSnapshot(current, IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.False(r.NeedsAttention);
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.Single(ed.FrontendEntries);

            GHKeyBindingEditResult again = ed.LoadSnapshot(current, IdA, null);
            Assert.True(again.Succeeded);
            Assert.False(again.Changed);

            Assert.True(ed.Undo());
            Assert.Null(ed.ActiveTemplateId);
            Assert.Single(ed.FrontendEntries);
            Assert.False(ed.LoadSnapshot(null, IdA, null).Succeeded);
        }

        [Fact]
        public void LoadSnapshot_NeedsAttentionOnlyWithNotes()
        {
            GHKeyBindingEditor quiet = NewEditor();
            GHKeyBindingEditResult r = quiet.LoadSnapshot(OtherSnapshot(), IdA, new string[0]);
            Assert.True(r.Changed);
            Assert.Empty(r.Notes);
            Assert.False(r.NeedsAttention);

            GHKeyBindingEditor noted = NewEditor();
            string[] extra = new string[] { "A key could not be read." };
            GHKeyBindingEditResult n = noted.LoadSnapshot(OtherSnapshot(), IdA, extra);
            Assert.True(n.Changed);
            Assert.Single(n.Notes);
            Assert.Equal("A key could not be read.", n.Notes[0]);
            Assert.True(n.NeedsAttention);
        }

        [Fact]
        public void Matches_FalseAfterAnEditOrAMovementKeysChange()
        {
            GHKeyBindingSnapshot snapshot = OtherSnapshot();
            GHKeyBindingEditor ed = NewEditor();
            Assert.False(ed.Matches(snapshot));
            Assert.True(ed.LoadSnapshot(snapshot, IdA, null).Succeeded);
            Assert.True(ed.Matches(snapshot));

            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            Assert.False(ed.Matches(snapshot));
            Assert.True(ed.Undo());
            Assert.True(ed.Matches(snapshot));

            Assert.True(ed.SetScheme(true).Succeeded);
            Assert.False(ed.Matches(snapshot));
            Assert.False(ed.Matches(null));
        }

        [Fact]
        public void LoadSnapshot_OptionsFileNumberPadKeepsTheMovementKeys()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "OPTIONS=number_pad:2\n");
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), Name("search")));
            GHKeyBindingSnapshot snapshot = new GHKeyBindingSnapshot(true, new GHEngineBindings(), frontend);

            GHKeyBindingEditResult r = ed.LoadSnapshot(snapshot, IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Single(r.Notes);
            Assert.Equal("Set by your options file (number_pad:2): the Movement keys are not changed.", r.Notes[0]);
            Assert.True(r.NeedsAttention);
            Assert.False(ed.DefaultViKeys);
            Assert.Equal(Name("search"), ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).Action);
            Assert.True(ed.Matches(snapshot));
        }

        [Fact]
        public void LoadSnapshot_DropsBindingsOnTheNewSchemesKeys()
        {
            GHEngineBindings engine = new GHEngineBindings();
            engine.SetCommand('h', "kick", false);
            GHKeyBindingSnapshot snapshot = new GHKeyBindingSnapshot(true, engine, null);
            GHKeyBindingEditor ed = NewEditor();

            GHKeyBindingEditResult r = ed.LoadSnapshot(snapshot, IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.True(ed.DefaultViKeys);
            Assert.True(ed.DefaultViKeysChanged);
            Assert.Null(EngineCommand(ed, 'h'));
            Assert.Single(r.Notes);
            Assert.Equal("1 binding on h was removed: Vi-keys uses that key.", r.Notes[0]);
            Assert.True(r.NeedsAttention);
            Assert.True(ed.Matches(snapshot));
        }

        [Fact]
        public void ForgetTemplate_ClearsTheIdOutsideTheSavedState()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.False(ed.ActiveTemplateChanged);
            Assert.False(ed.NeedsSave);

            ed.ForgetTemplate(IdB);
            Assert.Equal(IdA, ed.ActiveTemplateId);
            ed.ForgetTemplate(IdA);
            Assert.Null(ed.ActiveTemplateId);
            Assert.True(ed.ActiveTemplateChanged);
            Assert.True(ed.NeedsSave);
            Assert.False(ed.LayersNeedSave);
            Assert.False(ed.CanUndo);

            ed.MarkSaved();
            Assert.False(ed.NeedsSave);
            Assert.Null(NewEditor(activeTemplateId: "").ActiveTemplateId);
        }

        [Fact]
        public void ForgetTemplate_ClearsTheIdInTheUndoHistory()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.LoadSnapshot(OtherSnapshot(), IdA, null).Changed);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, Name("pray")).Succeeded);
            Assert.True(ed.Undo());
            Assert.Equal(IdA, ed.ActiveTemplateId);

            ed.ForgetTemplate(IdA);
            Assert.Null(ed.ActiveTemplateId);
            Assert.True(ed.Redo());
            Assert.Null(ed.ActiveTemplateId);
            Assert.True(ed.Undo());
            Assert.True(ed.Undo());
            Assert.Null(ed.ActiveTemplateId);
            Assert.Equal(Name("kick"), ed.Resolver.Resolve(Key('K'), GHKeyContextKind.Play).Action);
            Assert.True(ed.Undo());
            Assert.Null(ed.ActiveTemplateId);
            Assert.False(ed.CanUndo);
        }

        [Fact]
        public void ActiveTemplateChanged_FollowsTheSavedState()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.True(ed.LoadSnapshot(ed.CurrentSnapshot(), IdB, null).Changed);
            Assert.Equal(IdB, ed.ActiveTemplateId);
            Assert.True(ed.ActiveTemplateChanged);
            Assert.True(ed.NeedsSave);
            Assert.False(ed.LayersNeedSave);

            ed.MarkSaved();
            Assert.False(ed.ActiveTemplateChanged);
            Assert.False(ed.NeedsSave);
            Assert.True(ed.Undo());
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.True(ed.ActiveTemplateChanged);
            Assert.True(ed.Redo());
            Assert.False(ed.ActiveTemplateChanged);

            /* A system template applied on top keeps the active template */
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.Wasd, new GHKeyBindingTemplateOptions(),
                GHKeyboardLayout.EnglishUs, ed.Resolver);
            Assert.True(ed.ApplyTemplate(plan).Succeeded);
            Assert.Equal(IdB, ed.ActiveTemplateId);
            Assert.False(ed.ActiveTemplateChanged);
            Assert.True(ed.LayersNeedSave);
            Assert.True(ed.NeedsSave);
        }

        [Fact]
        public void SnapshotFromBuiltIn_Wasd_EqualsApplyingItAfterReset()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            string engineBefore = ed.FormatKeyBindingsText("\n");
            string keymapBefore = ed.FormatKeymapText("\n");
            GHKeyBindingTemplateOptions options = new GHKeyBindingTemplateOptions();

            List<string> notes = new List<string>();
            GHKeyBindingSnapshot snapshot = ed.SnapshotFromBuiltIn(GHKeyBindingTemplates.Wasd, options,
                GHKeyboardLayout.EnglishUs, notes);
            Assert.Empty(notes);
            Assert.NotEmpty(snapshot.Frontend);

            /* The editor's state and history are as they were */
            Assert.Equal(engineBefore, ed.FormatKeyBindingsText("\n"));
            Assert.Equal(keymapBefore, ed.FormatKeymapText("\n"));
            Assert.Null(ed.ActiveTemplateId);
            Assert.False(ed.CanRedo);
            Assert.True(ed.Undo());
            Assert.Empty(ed.FrontendEntries);
            Assert.Equal("kick", EngineCommand(ed, 's'));
            Assert.True(ed.Undo());
            Assert.False(ed.CanUndo);
            Assert.True(ed.Redo());
            Assert.True(ed.Redo());

            GHKeyBindingEditor applied = NewEditor();
            Assert.True(applied.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(applied.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            Assert.True(applied.ResetAll().Succeeded);
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.Wasd, options, GHKeyboardLayout.EnglishUs,
                applied.Resolver);
            Assert.True(applied.ApplyTemplate(plan).Succeeded);
            Assert.Equal(applied.DefaultViKeys, snapshot.ViKeys);
            Assert.True(applied.EngineBindings.ContentEquals(snapshot.Engine));
            Assert.Equal(applied.FormatKeymapText("\n"), GHKeyBindingFile.FormatKeymapText(snapshot.Frontend, "\n"));

            Assert.True(ed.LoadSnapshot(snapshot, IdA, null).Succeeded);
            Assert.Equal(applied.FormatKeyBindingsText("\n"), ed.FormatKeyBindingsText("\n"));
            Assert.Equal(applied.FormatKeymapText("\n"), ed.FormatKeymapText("\n"));
            Assert.True(ed.Matches(snapshot));
        }

        [Fact]
        public void SnapshotFromBuiltIn_ViKeysAndDefault()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            GHKeyBindingSnapshot vi = ed.SnapshotFromBuiltIn(GHKeyBindingTemplates.ViKeys, null, null, null);
            Assert.True(vi.ViKeys);
            Assert.Empty(vi.Frontend);
            Assert.True(vi.Engine.IsEmpty);
            Assert.False(ed.DefaultViKeys);

            GHKeyBindingSnapshot def = ed.SnapshotFromBuiltIn(GHKeyBindingTemplates.GnollHackDefault, null, null, null);
            Assert.False(def.ViKeys);
            Assert.Empty(def.Frontend);
            Assert.True(def.Engine.IsEmpty);

            /* The options file decides the Movement keys */
            GHKeyBindingEditor np = NewEditor(optionsText: "OPTIONS=number_pad:2\n");
            List<string> notes = new List<string>();
            GHKeyBindingSnapshot npVi = np.SnapshotFromBuiltIn(GHKeyBindingTemplates.ViKeys, null, null, notes);
            Assert.False(npVi.ViKeys);
            Assert.Single(notes);
            Assert.Equal("Set by your options file (number_pad:2): the Movement keys are not changed.", notes[0]);
        }

        /* ---------- System templates as active templates ---------- */

        private const string NumberPadNote = "Set by your options file (number_pad:2): the Movement keys are not changed.";

        private static readonly string[] SystemIds =
        {
            GHKeyBindingTemplates.GnollHackDefaultActiveId, GHKeyBindingTemplates.ViKeysActiveId,
            GHKeyBindingTemplates.WasdActiveId, GHKeyBindingTemplates.WasdNearActiveId,
        };

        [Fact]
        public void ActiveId_RoundTripsTheSystemTemplates()
        {
            Assert.Equal("system:default", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.GnollHackDefault, null));
            Assert.Equal("system:vikeys", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.ViKeys, null));
            Assert.Equal("system:wasd", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.Wasd, null));
            Assert.Equal("system:wasd", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.Wasd, new GHKeyBindingTemplateOptions()));
            GHKeyBindingTemplateOptions near = new GHKeyBindingTemplateOptions();
            near.ShiftMovesFar = false;
            Assert.Equal("system:wasd-near", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.Wasd, near));
            Assert.Equal("system:default", GHKeyBindingTemplates.ActiveId(GHKeyBindingTemplates.GnollHackDefault, near));

            GHKeyBindingTemplateKind[] kinds =
            {
                GHKeyBindingTemplateKind.GnollHackDefault, GHKeyBindingTemplateKind.ViKeys,
                GHKeyBindingTemplateKind.Wasd, GHKeyBindingTemplateKind.Wasd,
            };
            int i;
            for (i = 0; i < SystemIds.Length; i++)
            {
                GHKeyBindingTemplate template;
                GHKeyBindingTemplateOptions options;
                Assert.True(GHKeyBindingTemplates.IsSystemActiveId(SystemIds[i]));
                Assert.True(GHKeyBindingTemplates.TryParseActiveId(SystemIds[i], out template, out options));
                Assert.Equal(kinds[i], template.Kind);
                Assert.NotNull(options);
                Assert.Equal(SystemIds[i], GHKeyBindingTemplates.ActiveId(template, options));
            }
        }

        [Fact]
        public void IsSystemActiveId_AndTryParseActiveId_OtherIds()
        {
            Assert.False(GHKeyBindingTemplates.IsSystemActiveId(IdA));
            Assert.False(GHKeyBindingTemplates.IsSystemActiveId(null));
            Assert.False(GHKeyBindingTemplates.IsSystemActiveId(""));
            Assert.True(GHKeyBindingTemplates.IsSystemActiveId("system:unknown"));

            string[] ids = { IdA, null, "", "system:unknown", "system:" };
            foreach (string id in ids)
            {
                GHKeyBindingTemplate template;
                GHKeyBindingTemplateOptions options;
                Assert.False(GHKeyBindingTemplates.TryParseActiveId(id, out template, out options));
                Assert.Null(template);
                Assert.Null(options);
            }
        }

        [Theory]
        [InlineData(GHKeyBindingTemplates.GnollHackDefaultActiveId)]
        [InlineData(GHKeyBindingTemplates.ViKeysActiveId)]
        [InlineData(GHKeyBindingTemplates.WasdActiveId)]
        [InlineData(GHKeyBindingTemplates.WasdNearActiveId)]
        public void ActivateBuiltIn_SetsTheIdAndTheBindings_AndUndoRestoresThePrevious(string id)
        {
            GHKeyBindingTemplate template;
            GHKeyBindingTemplateOptions options;
            Assert.True(GHKeyBindingTemplates.TryParseActiveId(id, out template, out options));
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            string engineBefore = ed.FormatKeyBindingsText("\n");
            string keymapBefore = ed.FormatKeymapText("\n");
            GHKeyBindingSnapshot snapshot = ed.SnapshotFromBuiltIn(template, options, GHKeyboardLayout.EnglishUs, null);

            GHKeyBindingEditResult r = ed.ActivateBuiltIn(template, options, GHKeyboardLayout.EnglishUs);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Equal(template.DisplayName + " is active.", r.Toast);
            Assert.Empty(r.Notes);
            Assert.False(r.NeedsAttention);
            Assert.Equal(id, ed.ActiveTemplateId);
            Assert.True(ed.Matches(snapshot));
            Assert.Equal(snapshot.ViKeys, ed.DefaultViKeys);
            Assert.True(ed.EngineBindings.ContentEquals(snapshot.Engine));
            Assert.Equal(GHKeyBindingFile.FormatKeymapText(snapshot.Frontend, "\n"), ed.FormatKeymapText("\n"));

            Assert.True(ed.Undo());
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.False(ed.DefaultViKeys);
            Assert.Equal(engineBefore, ed.FormatKeyBindingsText("\n"));
            Assert.Equal(keymapBefore, ed.FormatKeymapText("\n"));
            Assert.True(ed.Redo());
            Assert.Equal(id, ed.ActiveTemplateId);

            GHKeyBindingEditResult again = ed.ActivateBuiltIn(template, options, GHKeyboardLayout.EnglishUs);
            Assert.True(again.Succeeded);
            Assert.False(again.Changed);
            Assert.Equal(id, ed.ActiveTemplateId);
        }

        [Fact]
        public void ActivateBuiltIn_MatchingBindingsWithACustomTemplateActive_ChangesOnlyTheId()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            GHKeyBindingEditResult r = ed.ActivateBuiltIn(GHKeyBindingTemplates.GnollHackDefault, null, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Equal(GHKeyBindingTemplates.GnollHackDefaultActiveId, ed.ActiveTemplateId);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Empty(ed.FrontendEntries);
            Assert.False(ed.LayersNeedSave);
            Assert.True(ed.ActiveTemplateChanged);

            Assert.True(ed.Undo());
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.False(ed.CanUndo);
        }

        [Fact]
        public void ActivateBuiltIn_SetsTheMovementKeys()
        {
            GHKeyBindingEditor ed = NewEditor(viKeys: true);
            Assert.True(ed.ActivateBuiltIn(GHKeyBindingTemplates.GnollHackDefault, null, null).Changed);
            Assert.False(ed.DefaultViKeys);
            Assert.True(ed.ActivateBuiltIn(GHKeyBindingTemplates.ViKeys, null, null).Changed);
            Assert.True(ed.DefaultViKeys);
            Assert.Equal(GHKeyBindingTemplates.ViKeysActiveId, ed.ActiveTemplateId);
            Assert.True(ed.ActivateBuiltIn(GHKeyBindingTemplates.Wasd, null, GHKeyboardLayout.EnglishUs).Changed);
            Assert.False(ed.DefaultViKeys);
        }

        [Fact]
        public void ActivateBuiltIn_OptionsFileNumberPadKeepsTheMovementKeys()
        {
            GHKeyBindingEditor ed = NewEditor(optionsText: "OPTIONS=number_pad:2\n");
            GHKeyBindingEditResult r = ed.ActivateBuiltIn(GHKeyBindingTemplates.ViKeys, null, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.False(ed.DefaultViKeys);
            Assert.Equal(GHKeyBindingTemplates.ViKeysActiveId, ed.ActiveTemplateId);
            Assert.Single(r.Notes);
            Assert.Equal(NumberPadNote, r.Notes[0]);
            Assert.True(r.NeedsAttention);

            /* A stored Vi-keys setting stays too, and the note is given once */
            GHKeyBindingEditor vi = NewEditor(viKeys: true, optionsText: "OPTIONS=number_pad:2\n");
            GHKeyBindingEditResult rv = vi.ActivateBuiltIn(GHKeyBindingTemplates.ViKeys, null, null);
            Assert.True(rv.Succeeded, rv.RefusalReason);
            Assert.True(vi.DefaultViKeys);
            Assert.Single(rv.Notes);
            Assert.Equal(NumberPadNote, rv.Notes[0]);

            GHKeyBindingEditResult rd = vi.ActivateBuiltIn(GHKeyBindingTemplates.GnollHackDefault, null, null);
            Assert.True(rd.Succeeded, rd.RefusalReason);
            Assert.True(rd.Changed);
            Assert.True(vi.DefaultViKeys);
            Assert.Equal(GHKeyBindingTemplates.GnollHackDefaultActiveId, vi.ActiveTemplateId);
            Assert.Single(rd.Notes);
            Assert.Equal(NumberPadNote, rd.Notes[0]);
        }

        [Fact]
        public void ResetAll_MakesGnollHackDefaultActive()
        {
            GHKeyBindingEditor ed = NewEditor(viKeys: true, activeTemplateId: IdA);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            GHKeyBindingEditResult r = ed.ResetAll();
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Equal("All key bindings are back to the game's defaults.", r.Toast);
            Assert.Equal(GHKeyBindingTemplates.GnollHackDefaultActiveId, ed.ActiveTemplateId);
            Assert.False(ed.DefaultViKeys);
            Assert.Empty(ed.FrontendEntries);

            Assert.True(ed.Undo());
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.True(ed.DefaultViKeys);
            Assert.Equal(Name("search"), ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).Action);
            Assert.True(ed.Redo());
            Assert.False(ed.ResetAll().Changed);
        }

        [Fact]
        public void ApplyTemplate_ResetAllMakesGnollHackDefaultActive()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.GnollHackDefault, null, null, ed.Resolver);
            Assert.True(ed.ApplyTemplate(plan).Succeeded);
            Assert.Equal(GHKeyBindingTemplates.GnollHackDefaultActiveId, ed.ActiveTemplateId);
            Assert.Empty(ed.FrontendEntries);
        }

        [Fact]
        public void ResolveStoredActiveTemplateId_StoredIdOrTheSystemTemplateOfEmptyLayers()
        {
            GHEngineBindings engine = new GHEngineBindings();
            engine.SetCommand('K', "kick", false);
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), Name("search")));

            Assert.Equal(IdA, GHKeyBindingEditor.ResolveStoredActiveTemplateId(IdA, false, engine, frontend));
            Assert.Equal(GHKeyBindingTemplates.WasdActiveId,
                GHKeyBindingEditor.ResolveStoredActiveTemplateId(GHKeyBindingTemplates.WasdActiveId, true, null, null));

            Assert.Equal(GHKeyBindingTemplates.GnollHackDefaultActiveId,
                GHKeyBindingEditor.ResolveStoredActiveTemplateId(null, false, null, null));
            Assert.Equal(GHKeyBindingTemplates.ViKeysActiveId,
                GHKeyBindingEditor.ResolveStoredActiveTemplateId("", true, new GHEngineBindings(), new List<GHKeyMapEntry>()));

            Assert.Null(GHKeyBindingEditor.ResolveStoredActiveTemplateId(null, false, engine, null));
            Assert.Null(GHKeyBindingEditor.ResolveStoredActiveTemplateId(null, true, null, frontend));
            Assert.Null(GHKeyBindingEditor.ResolveStoredActiveTemplateId("", false, new GHEngineBindings(), frontend));
        }

        [Fact]
        public void ResolveStoredActiveTemplateId_DefaultAndViKeysFollowTheMovementKeys()
        {
            const string Default = GHKeyBindingTemplates.GnollHackDefaultActiveId;
            const string ViKeys = GHKeyBindingTemplates.ViKeysActiveId;
            Assert.Equal(ViKeys, GHKeyBindingEditor.ResolveStoredActiveTemplateId(Default, true, null, null));
            Assert.Equal(Default, GHKeyBindingEditor.ResolveStoredActiveTemplateId(ViKeys, false, null, null));

            GHOptionsFileBindings numberPad = GHKeyBindingFile.ParseOptionsFileBindings("OPTIONS=number_pad:2\n", Catalog);
            Assert.Equal(Default, GHKeyBindingEditor.ResolveStoredActiveTemplateId(Default, true, null, null, numberPad));

            GHEngineBindings engine = new GHEngineBindings();
            engine.SetCommand('K', "kick", false);
            Assert.Equal(Default, GHKeyBindingEditor.ResolveStoredActiveTemplateId(Default, true, engine, null));
        }

        [Fact]
        public void SnapshotFromBuiltIn_IsTheSameWhateverTheMovementKeys()
        {
            GHKeyBindingEditor np = NewEditor();
            GHKeyBindingEditor vi = NewEditor(viKeys: true);
            foreach (string id in SystemIds)
            {
                GHKeyBindingTemplate template;
                GHKeyBindingTemplateOptions options;
                Assert.True(GHKeyBindingTemplates.TryParseActiveId(id, out template, out options));
                List<string> npNotes = new List<string>();
                List<string> viNotes = new List<string>();
                GHKeyBindingSnapshot a = np.SnapshotFromBuiltIn(template, options, GHKeyboardLayout.EnglishUs, npNotes);
                GHKeyBindingSnapshot b = vi.SnapshotFromBuiltIn(template, options, GHKeyboardLayout.EnglishUs, viNotes);
                Assert.Equal(template.Kind == GHKeyBindingTemplateKind.ViKeys, a.ViKeys);
                Assert.Equal(a.ViKeys, b.ViKeys);
                Assert.True(a.Engine.ContentEquals(b.Engine));
                Assert.Equal(GHKeyBindingFile.FormatKeymapText(a.Frontend, "\n"), GHKeyBindingFile.FormatKeymapText(b.Frontend, "\n"));
                Assert.Empty(npNotes);
                Assert.Empty(viNotes);
            }
            Assert.True(vi.DefaultViKeys);
            Assert.False(np.DefaultViKeys);
        }

        /* ---------- Special keys off the movement keys of either scheme ---------- */

        private static GHCatalogSpecialKey Special(string name)
        {
            return Catalog.GetSpecialKey(name);
        }

        private static bool HasFrontendEntry(GHKeyBindingEditor ed, int b, string name)
        {
            foreach (GHKeyMapEntry e in ed.FrontendEntries)
            {
                if (e.Key == Key(b) && e.Target == Name(name))
                    return true;
            }
            return false;
        }

        /* Every special key of the engine layer sits on a byte the engine may hold it on */
        private static void AssertEngineSpecialKeysSafe(GHKeyBindingEditor ed, string because)
        {
            foreach (KeyValuePair<string, int> kv in ed.EngineBindings.SpecialKeys)
                Assert.True(GHKeyBindingEditor.CanHoldSpecialKey(Special(kv.Key), kv.Value), because + ": " + kv.Key + " on " + kv.Value);
        }

        private static string RefusalOf(GHKeyBindingEditResult r)
        {
            Assert.False(r.Succeeded);
            return r.RefusalReason;
        }

        [Fact]
        public void CanHoldSpecialKey_AllowsEveryDefaultAndRefusesMovementKeysOfEitherScheme()
        {
            foreach (GHCatalogSpecialKey sp in Catalog.SpecialKeys)
            {
                if (sp.DefaultKey > 0)
                    Assert.True(GHKeyBindingEditor.CanHoldSpecialKey(sp, sp.DefaultKey), sp.Name + " on its default " + sp.DefaultKey);
            }
            Assert.False(GHKeyBindingEditor.CanHoldSpecialKey(Special("getdir.self"), 'h'));
            Assert.False(GHKeyBindingEditor.CanHoldSpecialKey(Special("getdir.self"), '4'));
            Assert.False(GHKeyBindingEditor.CanHoldSpecialKey(Special("getdir.self"), '<'));
            Assert.True(GHKeyBindingEditor.CanHoldSpecialKey(Special("getdir.self"), 'w'));
            Assert.False(GHKeyBindingEditor.CanHoldSpecialKey(Special("redraw"), '4'));
            Assert.False(GHKeyBindingEditor.CanHoldSpecialKey(Special("doinv"), 'h'));
        }

        [Fact]
        public void UnsafeSpecialKey_IsRefusedWhilePlayingAndChoosingADirection()
        {
            GHKeyBindingEditor np = NewEditor(viKeys: false);
            string text = RefusalOf(np.Assign(Key('h'), GHKeyContextKind.Direction, Name("getdir.self")));
            Assert.StartsWith("Vi-keys or Number pad uses h, so ", text);
            Assert.EndsWith(" can't go there.", text);

            Assert.True(np.Assign(Key('h'), GHKeyContextKind.Direction, GHKeyTarget.FromMove(GHMoveDir.W, GHMoveMode.Step)).Succeeded);
            RefusalOf(np.Assign(Key('h'), GHKeyContextKind.Direction, Name("getdir.self")));

            GHKeyBindingEditor swap = NewEditor(viKeys: false);
            RefusalOf(swap.Swap(Key('.'), Key('h'), GHKeyContextKind.Direction));

            RefusalOf(np.Assign(Key('K'), GHKeyContextKind.Play, Name("run")));
            RefusalOf(np.Assign(Key('<'), GHKeyContextKind.Play, Name("redraw.numpad")));

            foreach (bool viKeys in new bool[] { false, true })
            {
                GHKeyBindingEditor ed = NewEditor(viKeys: viKeys);
                RefusalOf(ed.Assign(Key('<'), GHKeyContextKind.Direction, Name("getdir.self")));
                Assert.True(ed.Assign(Key('w'), GHKeyContextKind.Direction, Name("getdir.self")).Succeeded);
                int b;
                Assert.True(ed.EngineBindings.TryGetSpecialKey("getdir.self", out b));
                Assert.Equal((int)'w', b);
            }
        }

        [Fact]
        public void Run_GoesBackToItsDefaultAfterBeingMoved()
        {
            GHKeyBindingEditor ed = NewEditor(viKeys: false);
            Assert.True(ed.Assign(Key('R'), GHKeyContextKind.Play, Name("run")).Succeeded);
            Assert.True(ed.Assign(Key('G'), GHKeyContextKind.Play, Name("run")).Succeeded);
            Assert.Equal(Name("run"), ed.Resolver.Resolve(Key('G'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void UnsafeSpecialKey_WhileChoosingALocation_BecomesAKeyMapEntry()
        {
            GHKeyBindingEditor ed = NewEditor(viKeys: true);
            GHEngineBindings before = ed.EngineBindings.Clone();
            int alt4 = KeyBindingTestData.M('4');
            Assert.True(ed.Assign(Key(alt4), GHKeyContextKind.Location, Name("getpos.pick")).Succeeded);
            Assert.True(ed.EngineBindings.ContentEquals(before));
            Assert.True(HasFrontendEntry(ed, alt4, "getpos.pick"));
        }

        [Fact]
        public void AssigningSpecialKeysOverDefaults_LeavesEverySpecialKeySafe()
        {
            foreach (bool viKeys in new bool[] { false, true })
            {
                foreach (GHCatalogSpecialKey sp in Catalog.SpecialKeys)
                {
                    if (!sp.IsNamed)
                        continue;
                    foreach (GHCatalogSpecialKey other in Catalog.SpecialKeys)
                    {
                        if (other == sp || other.Context != sp.Context || other.DefaultKey <= 0 || other.DefaultKey > 255
                            || other.DefaultKey == sp.DefaultKey)
                            continue;
                        GHKeyBindingEditor ed = NewEditor(viKeys: viKeys);
                        ed.Assign(Key(other.DefaultKey), sp.Context, Name(sp.Name));
                        AssertEngineSpecialKeysSafe(ed, (viKeys ? "Vi-keys: " : "Number pad: ") + sp.Name + " over " + other.Name);
                    }
                }
            }
        }

        [Fact]
        public void LoadSnapshot_DropsUnsafeSpecialKeysAndKeepsLocationEntries()
        {
            GHKeyBindingEditor ed = NewEditor(viKeys: false);
            GHEngineBindings engine = new GHEngineBindings();
            engine.SetSpecialKey("getdir.self", 'h');
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>
            {
                new GHKeyMapEntry(Key('j'), Name("getdir.help")),
                new GHKeyMapEntry(Key('h'), Name("getpos.self")),
            };
            GHKeyBindingEditResult r = ed.LoadSnapshot(new GHKeyBindingSnapshot(false, engine, frontend), null, null);
            Assert.True(r.Succeeded);
            int b;
            Assert.False(ed.EngineBindings.TryGetSpecialKey("getdir.self", out b));
            Assert.False(HasFrontendEntry(ed, 'j', "getdir.help"));
            Assert.True(HasFrontendEntry(ed, 'h', "getpos.self"));
            Assert.Contains(r.Notes, n => n.Contains("Vi-keys or Number pad uses those keys"));
        }

        [Fact]
        public void BuiltInTemplates_OnEveryLayout_HaveNoUnsafeSpecialKey()
        {
            foreach (GHKeyBindingTemplate t in GHKeyBindingTemplates.All)
            {
                foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
                {
                    GHKeyBindingEditor ed = NewEditor(viKeys: false);
                    GHKeyBindingSnapshot snapshot = ed.SnapshotFromBuiltIn(t, new GHKeyBindingTemplateOptions(), layout, new List<string>());
                    GHKeyBindingEditResult r = ed.LoadSnapshot(snapshot, null, null);
                    Assert.True(r.Succeeded, t + " on " + layout.Id);
                    Assert.DoesNotContain(r.Notes, n => n.Contains("Vi-keys or Number pad uses th"));
                    Assert.True(ed.Matches(snapshot), t + " on " + layout.Id);
                }
            }
        }

        [Fact]
        public void RewriteFlags_MarkOnlyTheirOwnLayerUntilSaved()
        {
            GHKeyBindingEditor engineOnly = new GHKeyBindingEditor(Catalog, null, null, null, false, false, false, null,
                engineFileNeedsRewrite: true);
            Assert.True(engineOnly.EngineLayerChanged);
            Assert.False(engineOnly.FrontendLayerChanged);
            engineOnly.MarkEngineSaved();
            Assert.False(engineOnly.EngineLayerChanged);

            GHKeyBindingEditor frontendOnly = new GHKeyBindingEditor(Catalog, null, null, null, false, false, false, null,
                frontendFileNeedsRewrite: true);
            Assert.False(frontendOnly.EngineLayerChanged);
            Assert.True(frontendOnly.FrontendLayerChanged);
            frontendOnly.MarkFrontendSaved();
            Assert.False(frontendOnly.FrontendLayerChanged);
        }

        /* ---------- Opening state ---------- */

        [Fact]
        public void ChangedSinceOpened_FollowsTheBindingsButNotTheActiveTemplate()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.False(ed.ChangedSinceOpened);

            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            Assert.True(ed.ChangedSinceOpened);
            Assert.True(ed.Undo());
            Assert.False(ed.ChangedSinceOpened);

            Assert.True(ed.SetScheme(true).Succeeded);
            Assert.True(ed.ChangedSinceOpened);
            Assert.True(ed.Undo());
            Assert.False(ed.ChangedSinceOpened);

            Assert.True(ed.LoadSnapshot(ed.CurrentSnapshot(), IdB, null).Changed);
            Assert.Equal(IdB, ed.ActiveTemplateId);
            Assert.False(ed.ChangedSinceOpened);
        }

        [Fact]
        public void RestoreOpened_PutsBackTheOpeningBindingsAndTemplate_AndClearsUndoAndRedo()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.True(ed.LoadSnapshot(OtherSnapshot(), IdB, null).Changed);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            Assert.True(ed.SetScheme(true).Succeeded);
            Assert.True(ed.Undo());
            Assert.True(ed.CanUndo);
            Assert.True(ed.CanRedo);
            Assert.True(ed.ChangedSinceOpened);
            Assert.True(ed.NeedsSave);

            ed.RestoreOpened();
            Assert.False(ed.ChangedSinceOpened);
            Assert.False(ed.CanUndo);
            Assert.False(ed.CanRedo);
            Assert.Equal(IdA, ed.ActiveTemplateId);
            Assert.False(ed.DefaultViKeys);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Empty(ed.FrontendEntries);
            Assert.NotEqual(Name("search"), ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).Action);
            Assert.False(ed.NeedsSave);
        }

        [Fact]
        public void RestoreOpened_AfterTheChangesWereSaved_NeedsSave()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("search")).Succeeded);
            ed.MarkSaved();
            Assert.False(ed.NeedsSave);

            ed.RestoreOpened();
            Assert.Empty(ed.FrontendEntries);
            Assert.True(ed.FrontendLayerChanged);
            Assert.True(ed.NeedsSave);
            ed.MarkSaved();
            Assert.False(ed.NeedsSave);
        }

        [Fact]
        public void RestoreOpened_AfterForgetTemplate_LeavesNoActiveTemplate()
        {
            GHKeyBindingEditor ed = NewEditor(activeTemplateId: IdA);
            Assert.True(ed.LoadSnapshot(OtherSnapshot(), IdB, null).Changed);
            ed.ForgetTemplate(IdA);

            ed.RestoreOpened();
            Assert.Null(ed.ActiveTemplateId);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Empty(ed.FrontendEntries);
        }

        /* ---------- Macros ---------- */

        private static GHMacroSet MacroSet(params GHMacro[] macros)
        {
            return new GHMacroSet(macros);
        }

        private static GHMacro ManyMacro(int n)
        {
            return MacroTestData.Make(n.ToString("x8"), "Macro " + n, MacroTestData.Do("kick"));
        }

        private static GHKeyTarget ActionOf(GHKeyBindingEditor ed, GHKeyIdentity id)
        {
            return ed.Resolver.Resolve(id, GHKeyContextKind.Play).Action;
        }

        [Fact]
        public void AssignMacro_OnAnExtendedKey()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.KickWest));
            GHKeyBindingEditResult r = ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Null(r.Toast);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.Equal(MacroTestData.KickWest.Target, ActionOf(ed, KeyBindingTestData.F(5)));
            Assert.Equal(KeyBindingTestData.F(5), Assert.Single(ed.Resolver.KeysFor(MacroTestData.KickWest.Target)));
            Assert.False(ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Location).HasAction);
            Assert.Contains("KEYMAP=<f5>:macro.3f2a9c01\n", ed.FormatKeymapText("\n"));
            Assert.False(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Changed);

            GHKeyBindingEditResult replaced = ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("macro.rest"));
            Assert.True(replaced.Succeeded, replaced.RefusalReason);
            Assert.Equal("F5 was Kick west.", replaced.Toast);
            Assert.True(ed.Clear(KeyBindingTestData.F(5), GHKeyContextKind.Play).Succeeded);
            Assert.Empty(ed.FrontendEntries);
        }

        [Fact]
        public void AssignMacro_IsRefusedInPromptsAndForAMissingMacro()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.Equal("Macros work only while playing.",
                ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Location, Name("macro.rest")).RefusalReason);
            Assert.Equal("Macros work only while playing.",
                ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Direction, Name("macro.rest")).RefusalReason);
            Assert.False(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Succeeded);
            Assert.False(ed.CanUndo);
        }

        [Fact]
        public void AssignMacro_OnAClassicKeyIsAFrontendEntry()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.KickWest));
            GHKeyBindingEditResult r = ed.Assign(Key('s'), GHKeyContextKind.Play, MacroTestData.KickWest.Target);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal("s was Search. Search now has no key.", r.Toast);
            Assert.True(ed.EngineBindings.IsEmpty); /* search keeps its byte in the engine */
            Assert.Equal(MacroTestData.KickWest.Target, Assert.Single(ed.FrontendEntries).Target);
            Assert.Equal(Name("search"), ed.Resolver.Resolve(Key('s'), GHKeyContextKind.Play).HiddenEngineAction);

            /* A command replaces the macro and goes to the engine layer */
            GHKeyBindingEditResult kick = ed.Assign(Key('s'), GHKeyContextKind.Play, Name("kick"));
            Assert.True(kick.Succeeded, kick.RefusalReason);
            Assert.Equal("s was Kick west.", kick.Toast);
            Assert.Empty(ed.FrontendEntries);
            Assert.Equal("kick", EngineCommand(ed, 's'));

            Assert.True(ed.Undo());
            Assert.True(ed.RestoreDefault(Key('s'), GHKeyContextKind.Play).Succeeded);
            Assert.Empty(ed.FrontendEntries);
            Assert.Equal(Name("search"), ActionOf(ed, Key('s')));

            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, Name("macro.rest")).Succeeded);
            Assert.True(ed.Clear(Key('s'), GHKeyContextKind.Play).Succeeded);
            Assert.Equal(Name("search"), ActionOf(ed, Key('s')));

            Assert.False(ed.Assign(Key('8'), GHKeyContextKind.Play, Name("macro.rest")).Succeeded);
        }

        [Fact]
        public void AssignMacro_RelocatesASpecialKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            GHKeyBindingEditResult r = ed.Assign(Key('F'), GHKeyContextKind.Play, Name("macro.rest"));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal(Name("fight"), Assert.Single(r.Relocations).Action);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.True(ed.Resolver.HasKeyboardKey(Name("fight"), GHKeyContextKind.Play));
            Assert.Equal(Name("macro.rest"), ActionOf(ed, Key('F')));
        }

        [Fact]
        public void Swap_AMacroWithACommand()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Name("macro.rest")).Succeeded);
            GHKeyBindingEditResult r = ed.Swap(KeyBindingTestData.F(5), Key('s'), GHKeyContextKind.Play);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal(Name("search"), ActionOf(ed, KeyBindingTestData.F(5)));
            Assert.Equal(Name("macro.rest"), ActionOf(ed, Key('s')));
            Assert.True(ed.Swap(KeyBindingTestData.F(5), Key('s'), GHKeyContextKind.Play).Succeeded);
            Assert.Equal(Name("macro.rest"), ActionOf(ed, KeyBindingTestData.F(5)));
            Assert.Equal(Name("search"), ActionOf(ed, Key('s')));
        }

        [Fact]
        public void SaveMacro_AddsAndChanges_WithUndoAndRedo()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.False(ed.MacrosChanged);
            GHKeyBindingEditResult r = ed.SaveMacro(MacroTestData.Make("3f2a9c01", " Kick west ", MacroTestData.Do("kick"),
                MacroTestData.Dir(GHMacroDirection.W)));
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(r.Changed);
            Assert.Equal("Kick west", ed.Macros.Find("3f2a9c01").Name);
            Assert.True(ed.MacrosChanged);
            Assert.True(ed.NeedsSave);
            Assert.True(ed.ChangedSinceOpened);
            Assert.False(ed.FrontendLayerChanged);
            Assert.False(ed.EngineLayerChanged);
            Assert.False(ed.SaveMacro(MacroTestData.KickWest).Changed);

            Assert.True(ed.SaveMacro(MacroTestData.Make("3f2a9c01", "Kick twice", MacroTestData.Do("kick", 2))).Changed);
            Assert.Equal("Kick twice", Assert.Single(ed.Macros.UserMacros).Name);
            Assert.True(ed.Undo());
            Assert.Equal("Kick west", ed.Macros.Find("3f2a9c01").Name);
            Assert.True(ed.Undo());
            Assert.Empty(ed.Macros.UserMacros);
            Assert.False(ed.MacrosChanged);
            Assert.False(ed.ChangedSinceOpened);
            Assert.True(ed.Redo());
            Assert.True(ed.Redo());
            Assert.Equal("Kick twice", ed.Macros.Find("3f2a9c01").Name);
        }

        [Fact]
        public void SaveMacro_Refusals()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.KickWest));
            Assert.False(ed.SaveMacro(null).Succeeded);
            Assert.False(ed.SaveMacro(MacroTestData.Make("rest", "Mine", MacroTestData.Do("kick"))).Succeeded);
            Assert.False(ed.SaveMacro(MacroTestData.Make("xyz", "Mine", MacroTestData.Do("kick"))).Succeeded);
            Assert.Equal("Add at least one command.", ed.SaveMacro(MacroTestData.Make("00000001", "Mine")).RefusalReason);
            Assert.Equal("A macro named \"Kick west\" already exists.",
                ed.SaveMacro(MacroTestData.Make("00000001", "kick WEST", MacroTestData.Do("kick"))).RefusalReason);
            Assert.Equal("A macro named \"Rest\" already exists.",
                ed.SaveMacro(MacroTestData.Make("00000001", "rest", MacroTestData.Do("kick"))).RefusalReason);
            Assert.True(ed.SaveMacro(MacroTestData.Make("3f2a9c01", "KICK west", MacroTestData.Do("kick"))).Succeeded);

            List<GHMacro> many = new List<GHMacro>();
            int i;
            for (i = 0; i < GHMacro.MaxUserMacros; i++)
                many.Add(ManyMacro(i));
            GHKeyBindingEditor full = NewEditor(macros: new GHMacroSet(many));
            Assert.Equal("You can have at most 50 macros of your own.", full.SaveMacro(MacroTestData.KickWest).RefusalReason);
            Assert.True(full.SaveMacro(MacroTestData.Make(ManyMacro(3).Id, "Changed", MacroTestData.Do("search"))).Succeeded);
        }

        [Fact]
        public void DeleteMacro_RemovesItsKeysInOneStep()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.KickWest));
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Succeeded);
            Assert.True(ed.Assign(Key('s'), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Succeeded);
            Assert.True(ed.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, Name("macro.rest")).Succeeded);

            GHKeyBindingEditResult r = ed.DeleteMacro("3f2a9c01");
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.StartsWith("Kick west was deleted. ", r.Toast);
            Assert.True(r.NeedsAttention);
            Assert.Null(ed.Macros.Find("3f2a9c01"));
            Assert.Equal(Name("macro.rest"), Assert.Single(ed.FrontendEntries).Target);
            Assert.Equal(Name("search"), ActionOf(ed, Key('s')));

            Assert.True(ed.Undo());
            Assert.NotNull(ed.Macros.Find("3f2a9c01"));
            Assert.Equal(3, ed.FrontendEntries.Count);
            Assert.True(ed.Redo());
            Assert.Empty(ed.Macros.UserMacros);
            Assert.Single(ed.FrontendEntries);

            Assert.False(ed.DeleteMacro("3f2a9c01").Succeeded);
            Assert.False(ed.DeleteMacro("rest").Succeeded);
        }

        [Fact]
        public void InternalKeys_ForTheCommandsOfAMacroWithAKey()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.SaveMacro(MacroTestData.ShowTerrain).Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.ShowTerrain.Target).Succeeded);
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("terrain"));
            Assert.Equal(0, ed.EngineBindings.InternalKeyOf("search"));

            Assert.True(ed.SaveMacro(MacroTestData.Make("0a0b0c0d", "Show terrain", MacroTestData.Do("search"))).Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);
            Assert.True(ed.Undo());
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("terrain"));
            Assert.True(ed.DeleteMacro("0a0b0c0d").Succeeded);
            Assert.True(ed.EngineBindings.IsEmpty);

            /* also when the loaded files need one */
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), MacroTestData.ShowTerrain.Target));
            GHKeyBindingEditor loaded = NewEditor(frontend: frontend, macros: MacroSet(MacroTestData.ShowTerrain));
            Assert.Equal(0x9F, loaded.EngineBindings.InternalKeyOf("terrain"));
            Assert.True(loaded.EngineLayerChanged);
        }

        [Fact]
        public void AMacroIsPendingWhileOneOfItsCommandsIs()
        {
            GHKeyBindingEditor ed = NewEditor(running: true, macros: MacroSet(MacroTestData.ShowTerrain, MacroTestData.KickWest));
            GHKeyBindingEditResult r = ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.ShowTerrain.Target);
            Assert.True(r.IsPending);
            Assert.True(ed.Resolver.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).IsPending);
            r = ed.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, MacroTestData.KickWest.Target);
            Assert.False(r.IsPending);
            Assert.False(ed.Resolver.Resolve(KeyBindingTestData.F(6), GHKeyContextKind.Play).IsPending);
        }

        [Fact]
        public void AnEntryOfAMissingMacroIsKept()
        {
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), MacroTestData.KickWest.Target));
            frontend.Add(new GHKeyMapEntry(Key('s'), MacroTestData.KickWest.Target));
            GHKeyBindingEditor ed = NewEditor(frontend: frontend);
            Assert.False(ed.NeedsSave);
            Assert.True(ed.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, Name("kick")).Succeeded);
            Assert.Equal(3, ed.FrontendEntries.Count);
            Assert.Equal(MacroTestData.KickWest.Target, ActionOf(ed, KeyBindingTestData.F(5)));
            GHKeyBindingEditResult r = ed.Clear(KeyBindingTestData.F(5), GHKeyContextKind.Play);
            Assert.True(r.Succeeded);
            Assert.StartsWith("F5 was Missing macro.", r.Toast);
        }

        [Fact]
        public void ResetAllAndPresets_KeepTheMacros()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.KickWest));
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Succeeded);
            Assert.True(ed.ResetAll().Succeeded);
            Assert.Empty(ed.FrontendEntries);
            Assert.NotNull(ed.Macros.Find("3f2a9c01"));
            Assert.True(ed.LoadSnapshot(OtherSnapshot(), IdA, null).Changed);
            Assert.NotNull(ed.Macros.Find("3f2a9c01"));
        }

        [Fact]
        public void LoadSnapshot_AddsMissingMacrosAndKeepsTheEditorsOwn()
        {
            GHKeyBindingEditor source = NewEditor(macros: MacroSet(MacroTestData.KickWest, MacroTestData.ShowTerrain));
            Assert.True(source.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, MacroTestData.KickWest.Target).Succeeded);
            Assert.True(source.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, MacroTestData.ShowTerrain.Target).Succeeded);
            GHKeyBindingSnapshot snapshot = source.CurrentSnapshot();
            Assert.Equal(2, snapshot.Macros.Count);

            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.Make("3f2a9c01", "My kick", MacroTestData.Do("kick", 3))));
            GHKeyBindingEditResult r = ed.LoadSnapshot(snapshot, IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Empty(r.Notes);
            Assert.Equal("My kick", ed.Macros.Find("3f2a9c01").Name);
            Assert.Equal("Show terrain", ed.Macros.Find("0a0b0c0d").Name);
            Assert.Equal(MacroTestData.KickWest.Target, ActionOf(ed, KeyBindingTestData.F(5)));
            Assert.Equal(0x9F, ed.EngineBindings.InternalKeyOf("terrain"));
            /* The macro that stayed has other steps */
            Assert.False(ed.Matches(snapshot));
            Assert.True(ed.Undo());
            Assert.Null(ed.Macros.Find("0a0b0c0d"));
        }

        private const string SleepId = "8b1f02de";
        private const string OtherId = "11112222";

        private static GHMacro Waits(string id, string name, int count)
        {
            return MacroTestData.Make(id, name, MacroTestData.Do("wait", count));
        }

        /* A preset whose F5, F6... run the macros in their order */
        private static GHKeyBindingSnapshot PresetOf(params GHMacro[] macros)
        {
            GHKeyBindingEditor source = NewEditor(macros: MacroSet(macros));
            int i;
            for (i = 0; i < macros.Length; i++)
                Assert.True(source.Assign(KeyBindingTestData.F(5 + i), GHKeyContextKind.Play, macros[i].Target).Succeeded);
            return source.CurrentSnapshot();
        }

        /* Loads the preset, checks whether it matches afterwards, and that Undo and Redo take the macros along */
        private static GHKeyBindingEditResult LoadAndCheck(GHKeyBindingEditor ed, GHKeyBindingSnapshot preset, bool replace, bool matches)
        {
            GHMacroSet before = ed.Macros;
            string keymapBefore = ed.FormatKeymapText("\n");
            GHKeyBindingEditResult r = ed.LoadSnapshot(preset, IdA, null, replace);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal(matches, ed.Matches(preset));
            GHMacroSet after = ed.Macros;
            string keymapAfter = ed.FormatKeymapText("\n");
            Assert.True(ed.Undo());
            Assert.True(ed.Macros.ContentEquals(before));
            Assert.Equal(keymapBefore, ed.FormatKeymapText("\n"));
            Assert.True(ed.Redo());
            Assert.True(ed.Macros.ContentEquals(after));
            Assert.Equal(keymapAfter, ed.FormatKeymapText("\n"));
            return r;
        }

        [Theory]
        [InlineData("Sleep")]
        [InlineData("sleep")]
        [InlineData("Nap")]
        public void LoadSnapshot_SameIdAndSteps_KeepsThePlayersName(string presetName)
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 200)));
            GHKeyBindingSnapshot preset = PresetOf(Waits(SleepId, presetName, 200));
            Assert.Empty(ed.DifferingMacros(preset));
            Assert.Empty(LoadAndCheck(ed, preset, false, true).Notes);
            Assert.Equal("Sleep", Assert.Single(ed.Macros.UserMacros).Name);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LoadSnapshot_SameIdOtherSteps_ReplacesOrKeeps(bool replace)
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 200)));
            GHKeyBindingSnapshot preset = PresetOf(Waits(SleepId, "Long sleep", 500));
            Assert.Equal("Long sleep", Assert.Single(ed.DifferingMacros(preset)).Name);
            LoadAndCheck(ed, preset, replace, replace);
            GHMacro macro = Assert.Single(ed.Macros.UserMacros);
            Assert.Equal(replace ? "Long sleep" : "Sleep", macro.Name);
            Assert.Equal(replace ? 500 : 200, macro.Steps[0].Count);
            Assert.Equal(!replace, ed.DifferingMacros(preset).Count == 1);
            Assert.Equal(macro.Target, ActionOf(ed, KeyBindingTestData.F(5)));
        }

        [Theory]
        [InlineData("Sleep")]
        [InlineData("SLEEP")]
        [InlineData("Nap")]
        public void LoadSnapshot_OtherIdSameSteps_UsesThePlayersMacro(string presetName)
        {
            GHMacro mine = Waits(SleepId, "Sleep", 200);
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(mine));
            GHMacro theirs = Waits(OtherId, presetName, 200);
            GHKeyBindingEditor source = NewEditor(macros: MacroSet(theirs));
            Assert.True(source.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, theirs.Target).Succeeded);
            Assert.True(source.Assign(KeyBindingTestData.F(6), GHKeyContextKind.Play, theirs.Target).Succeeded);
            GHKeyBindingSnapshot preset = source.CurrentSnapshot();
            Assert.Empty(ed.DifferingMacros(preset));
            Assert.Empty(LoadAndCheck(ed, preset, false, true).Notes);
            Assert.Equal(SleepId, Assert.Single(ed.Macros.UserMacros).Id);
            Assert.Equal(mine.Target, ActionOf(ed, KeyBindingTestData.F(5)));
            Assert.Equal(mine.Target, ActionOf(ed, KeyBindingTestData.F(6)));

            Assert.True(ed.SaveMacro(Waits(SleepId, "Sleep", 201)).Changed);
            Assert.False(ed.Matches(preset));
        }

        [Fact]
        public void LoadSnapshot_OtherIdSameSteps_PrefersTheNameAndThenTheMacroInUse()
        {
            GHKeyBindingSnapshot preset = PresetOf(Waits(OtherId, "Sleep", 200));
            GHMacro doze = Waits("aaaa0001", "Doze", 200);
            GHMacro sleep = Waits("aaaa0002", "sleep", 200);
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(doze, sleep));
            LoadAndCheck(ed, preset, false, true);
            Assert.Equal(sleep.Target, ActionOf(ed, KeyBindingTestData.F(5)));

            /* A later macro with the preset's name does not make the preset modified */
            GHKeyBindingEditor later = NewEditor(macros: MacroSet(doze));
            LoadAndCheck(later, preset, false, true);
            Assert.True(later.SaveMacro(sleep).Changed);
            Assert.True(later.Matches(preset));
            Assert.Equal(doze.Target, ActionOf(later, KeyBindingTestData.F(5)));
        }

        [Fact]
        public void LoadSnapshot_DoesNotUseAMacroThatThePresetHasToo()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 200)));
            GHKeyBindingSnapshot preset = PresetOf(Waits(OtherId, "Nap", 200), Waits(SleepId, "Sleep", 500));
            LoadAndCheck(ed, preset, true, true);
            Assert.Equal(2, ed.Macros.UserMacros.Count);
            Assert.Equal(200, ed.Macros.Find(OtherId).Steps[0].Count);
            Assert.Equal(500, ed.Macros.Find(SleepId).Steps[0].Count);
        }

        [Theory]
        [InlineData("Sleep", "Sleep (2)")]
        [InlineData("sleep", "sleep (2)")]
        [InlineData("Rest", "Rest (2)")]
        [InlineData("rest", "rest (2)")]
        [InlineData("Nap", "Nap")]
        public void LoadSnapshot_OtherMacro_IsAddedWithAFreeName(string presetName, string added)
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 100)));
            GHKeyBindingEditResult r = LoadAndCheck(ed, PresetOf(Waits(OtherId, presetName, 200)), false, true);
            Assert.Equal(added, ed.Macros.Find(OtherId).Name);
            Assert.Equal("Sleep", ed.Macros.Find(SleepId).Name);
            if (added == presetName)
                Assert.Empty(r.Notes);
            else
                Assert.Equal("The macro " + presetName + " was added as " + added + ", because the name was taken.", Assert.Single(r.Notes));
            /* The name can be saved in the editor again */
            Assert.True(ed.SaveMacro(Waits(OtherId, added, 300)).Succeeded);
        }

        [Fact]
        public void LoadSnapshot_NumbersNamesPastTheTakenOnes()
        {
            string longName = new string('a', GHMacro.MaxNameLength);
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits("aaaa0001", "Sleep", 1), Waits("aaaa0002", "Sleep (2)", 2),
                Waits("aaaa0003", longName, 3)));
            LoadAndCheck(ed, PresetOf(Waits(OtherId, "Sleep", 200), Waits("33334444", longName, 300)), false, true);
            Assert.Equal("Sleep (3)", ed.Macros.Find(OtherId).Name);
            Assert.Equal(new string('a', GHMacro.MaxNameLength - 4) + " (2)", ed.Macros.Find("33334444").Name);
        }

        [Fact]
        public void LoadSnapshot_AReplacedMacroGetsAFreeName()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 200), Waits("aaaa0001", "Nap", 20)));
            LoadAndCheck(ed, PresetOf(Waits(SleepId, "Nap", 500)), true, true);
            Assert.Equal("Nap (2)", ed.Macros.Find(SleepId).Name);
            Assert.Equal("Nap", ed.Macros.Find("aaaa0001").Name);
        }

        [Fact]
        public void LoadSnapshot_AReplacedMacroCanNeedAnInternalKey()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits("0a0b0c0d", "Wait", 200)));
            LoadAndCheck(ed, PresetOf(MacroTestData.ShowTerrain), true, true);
            Assert.True(ed.EngineBindings.InternalKeyOf("terrain") > 0);
        }

        [Fact]
        public void LoadSnapshot_AtTheMacroLimit()
        {
            List<GHMacro> many = new List<GHMacro>();
            int i;
            for (i = 1; i <= GHMacro.MaxUserMacros; i++)
                many.Add(Waits(i.ToString("x8"), "Macro " + i, i));
            GHKeyBindingEditor ed = NewEditor(macros: new GHMacroSet(many));
            Assert.Empty(LoadAndCheck(ed, PresetOf(Waits("00000001", "Macro 1", 500), Waits(OtherId, "Mine", 7)), true, true).Notes);
            Assert.Equal(500, ed.Macros.Find("00000001").Steps[0].Count);
            Assert.Equal(GHKeyTarget.FromName("macro.00000007"), ActionOf(ed, KeyBindingTestData.F(6)));

            /* A macro that was left out does not make the preset modified */
            Assert.Single(LoadAndCheck(ed, PresetOf(Waits(OtherId, "New", 600)), true, true).Notes);
            Assert.Null(ed.Macros.Find(OtherId));
        }

        [Fact]
        public void Matches_ComparesTheStepsOfMacrosWithAKey()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(Waits(SleepId, "Sleep", 200), Waits(OtherId, "Unused", 5)));
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, Waits(SleepId, "", 1).Target).Succeeded);
            GHKeyBindingSnapshot preset = ed.CurrentSnapshot();
            Assert.False(ed.UpdateWouldChange(preset));

            Assert.True(ed.SaveMacro(Waits(OtherId, "Unused", 6)).Changed);
            Assert.True(ed.Matches(preset));
            Assert.False(ed.UpdateWouldChange(preset));

            Assert.True(ed.SaveMacro(Waits(SleepId, "Sleep", 300)).Changed);
            Assert.False(ed.Matches(preset));
            Assert.True(ed.UpdateWouldChange(preset));

            Assert.True(ed.SaveMacro(Waits(SleepId, "Nap", 200)).Changed);
            Assert.True(ed.Matches(preset));
            Assert.True(ed.UpdateWouldChange(preset));
        }

        [Fact]
        public void Matches_BuiltInPresetWithMacrosOfThePlayer()
        {
            GHKeyBindingEditor ed = NewEditor(macros: MacroSet(MacroTestData.ShowTerrain));
            Assert.True(ed.ActivateBuiltIn(GHKeyBindingTemplates.Wasd, null, GHKeyboardLayout.EnglishUs).Succeeded);
            Assert.True(ed.Matches(ed.SnapshotFromBuiltIn(GHKeyBindingTemplates.Wasd, null, GHKeyboardLayout.EnglishUs, null)));
        }

        [Fact]
        public void MacroVersionsText_ShowsOneMacroOrListsTheNames()
        {
            GHMacroSet own = MacroSet(Waits(SleepId, "Sleep", 200));
            Assert.Equal("The preset \"Anna's keys\" has another version of your macro \"Sleep\".\n\n"
                + "Yours: \"Sleep\" (Wait \u00D7 200)\nThe preset's: \"Long sleep\" (Wait \u00D7 500)",
                GHKeyBindingCommandText.MacroVersionsText("Anna's keys", new GHMacro[] { Waits(SleepId, "Long sleep", 500) }, own, false));

            List<GHMacro> mine = new List<GHMacro>();
            List<GHMacro> theirs = new List<GHMacro>();
            int i;
            for (i = 1; i <= 7; i++)
            {
                mine.Add(Waits(i.ToString("x8"), "Mine " + i, 1));
                theirs.Add(Waits(i.ToString("x8"), "Theirs " + i, 2));
            }
            const string Five = "The preset \"P\" has other versions of these macros of yours:\n\nMine 1\nMine 2\nMine 3\nMine 4\nMine 5";
            Assert.Equal(Five, GHKeyBindingCommandText.MacroVersionsText("P", theirs.GetRange(0, 5), new GHMacroSet(mine), false));
            Assert.Equal(Five + "\nand 2 more", GHKeyBindingCommandText.MacroVersionsText("P", theirs, new GHMacroSet(mine), false));
        }

        [Fact]
        public void LoadSnapshot_LeavesOutMacrosOverTheLimit()
        {
            List<GHMacro> many = new List<GHMacro>();
            int i;
            for (i = 0; i < GHMacro.MaxUserMacros - 1; i++)
                many.Add(ManyMacro(i));
            GHKeyBindingEditor ed = NewEditor(macros: new GHMacroSet(many));
            List<GHKeyMapEntry> frontend = new List<GHKeyMapEntry>();
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(5), MacroTestData.KickWest.Target));
            frontend.Add(new GHKeyMapEntry(KeyBindingTestData.F(6), MacroTestData.ShowTerrain.Target));
            GHKeyBindingEditResult r = ed.LoadSnapshot(new GHKeyBindingSnapshot(false, null, frontend,
                new GHMacro[] { MacroTestData.KickWest, MacroTestData.ShowTerrain }), IdA, null);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.Equal("The macro Show terrain was left out. You can have at most 50 macros of your own.", Assert.Single(r.Notes));
            Assert.True(r.NeedsAttention);
            Assert.Equal(GHMacro.MaxUserMacros, ed.Macros.UserMacros.Count);
            Assert.Equal(2, ed.FrontendEntries.Count);
        }

        [Fact]
        public void MacrosSaved_AndRestoreOpened()
        {
            GHKeyBindingEditor ed = NewEditor();
            Assert.True(ed.SaveMacro(MacroTestData.KickWest).Succeeded);
            ed.MarkMacrosSaved();
            Assert.False(ed.MacrosChanged);
            Assert.False(ed.NeedsSave);
            Assert.True(ed.ChangedSinceOpened);

            ed.RestoreOpened();
            Assert.Empty(ed.Macros.UserMacros);
            Assert.False(ed.ChangedSinceOpened);
            Assert.True(ed.MacrosChanged);
            Assert.True(ed.NeedsSave);
            ed.MarkSaved();
            Assert.False(ed.NeedsSave);

            GHKeyBindingEditor rewrite = new GHKeyBindingEditor(Catalog, null, null, null, false, false, false, null,
                macros: GHMacroSet.BuiltInOnly, macrosFileNeedsRewrite: true);
            Assert.True(rewrite.MacrosChanged);
            Assert.False(rewrite.EngineLayerChanged);
            Assert.False(rewrite.FrontendLayerChanged);
            Assert.False(rewrite.ChangedSinceOpened);
            rewrite.MarkMacrosSaved();
            Assert.False(rewrite.NeedsSave);
        }
    }
}
