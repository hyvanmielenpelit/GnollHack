using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers template planning: WASD on five layouts with both values of Shift moves far, relocations, determinism */
    public class GHKeyBindingTemplatesTests
    {
        private static GHKeyIdentity Key(int b)
        {
            return KeyBindingTestData.Key(b);
        }

        private static GHKeyTarget Name(string name)
        {
            return GHKeyTarget.FromName(name);
        }

        public static IEnumerable<object[]> Layouts()
        {
            string[] ids = { "us", "fi", "de", "fr", "ru" };
            foreach (string id in ids)
            {
                yield return new object[] { id, true };
                yield return new object[] { id, false };
            }
        }

        private static GHTemplatePlan PlanWasd(string layoutId, bool shiftMovesFar, GHKeyBindingResolver resolver)
        {
            GHKeyboardLayout layout = GHKeyboardLayout.GetBuiltIn(layoutId);
            Assert.NotNull(layout);
            GHKeyBindingTemplateOptions options = new GHKeyBindingTemplateOptions();
            options.ShiftMovesFar = shiftMovesFar;
            return GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.Wasd, options, layout, resolver);
        }

        [Theory]
        [MemberData(nameof(Layouts))]
        public void Wasd_KeepsEveryDisplacedAction(string layoutId, bool shiftMovesFar)
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver();
            GHTemplatePlan plan = PlanWasd(layoutId, shiftMovesFar, resolver);
            GHKeyBindingResolver after = resolver.WithFrontendEntries(plan.Entries);

            Assert.NotEmpty(plan.Relocations);
            foreach (GHKeyBindingRelocation rel in plan.Relocations)
            {
                Assert.False(rel.To.IsEmpty, rel.Action.ToString());
                Assert.True(after.HasKeyboardKey(rel.Action, rel.Context), rel.Action.ToString());
            }

            /* every command that had a key while playing still has one */
            foreach (GHCatalogCommand c in KeyBindingTestData.Catalog.Commands)
            {
                if (resolver.HasKeyboardKey(Name(c.Name), GHKeyContextKind.Play))
                    Assert.True(after.HasKeyboardKey(Name(c.Name), GHKeyContextKind.Play), c.Name);
            }
            foreach (GHCatalogSpecialKey s in KeyBindingTestData.Catalog.SpecialKeys)
            {
                if (s.IsNamed && resolver.HasKeyboardKey(Name(s.Name), s.Context))
                    Assert.True(after.HasKeyboardKey(Name(s.Name), s.Context), s.Name);
            }
        }

        [Theory]
        [MemberData(nameof(Layouts))]
        public void Wasd_NoKeyHasTwoActionsInAContext(string layoutId, bool shiftMovesFar)
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver();
            GHTemplatePlan plan = PlanWasd(layoutId, shiftMovesFar, resolver);

            HashSet<string> slots = new HashSet<string>();
            HashSet<GHKeyIdentity> moveKeys = new HashSet<GHKeyIdentity>();
            foreach (GHKeyMapEntry e in plan.Entries)
            {
                string slot = GHKeyCode.KeyToText(e.Key) + "|" + GHKeyBindingFile.EntryContextOrder(e).ToString();
                Assert.True(slots.Add(slot), slot);
                if (e.Target.Kind == GHKeyTargetKind.Move)
                    moveKeys.Add(e.Key);
            }
            foreach (GHKeyMapEntry e in plan.Entries)
            {
                if (e.Target.Kind == GHKeyTargetKind.Name)
                    Assert.DoesNotContain(e.Key, moveKeys);
            }
        }

        [Theory]
        [MemberData(nameof(Layouts))]
        public void Wasd_NoRelocationOnASchemeKey(string layoutId, bool shiftMovesFar)
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver();
            GHTemplatePlan plan = PlanWasd(layoutId, shiftMovesFar, resolver);
            foreach (GHKeyBindingRelocation rel in plan.Relocations)
            {
                if (rel.To.IsClassic)
                {
                    GHKeyBindingFlags flag;
                    GHKeyTarget action;
                    Assert.False(GHKeyBindingResolver.IsSchemeLocked(rel.To.ClassicByte, rel.Context, resolver.Scheme, out flag, out action));
                    Assert.False(GHKeyBindingResolver.IsSchemeLocked(rel.To.ClassicByte, GHKeyContextKind.Play, resolver.Scheme, out flag, out action)
                        && rel.Context == GHKeyContextKind.Play);
                }
                if (rel.Context == GHKeyContextKind.Location && rel.To.NamedKey == GHNamedKey.None)
                    Assert.True("hjklyubnHJKLYUBN".IndexOf((char)rel.To.CodePoint) < 0);
            }
        }

        [Theory]
        [MemberData(nameof(Layouts))]
        public void Wasd_IsDeterministic_AndApplies(string layoutId, bool shiftMovesFar)
        {
            GHKeyBindingEditor ed = new GHKeyBindingEditor(KeyBindingTestData.Catalog, null, null, null, false, false, false, null);
            GHTemplatePlan a = PlanWasd(layoutId, shiftMovesFar, ed.Resolver);
            GHTemplatePlan b = PlanWasd(layoutId, shiftMovesFar, ed.Resolver);
            Assert.Equal(GHKeyBindingFile.FormatKeymapText(a.Entries, "\n"), GHKeyBindingFile.FormatKeymapText(b.Entries, "\n"));
            Assert.Equal(a.Rows.Count, b.Rows.Count);
            int i;
            for (i = 0; i < a.Rows.Count; i++)
            {
                Assert.Equal(a.Rows[i].Action, b.Rows[i].Action);
                Assert.Equal(a.Rows[i].Was, b.Rows[i].Was);
                Assert.Equal(a.Rows[i].WillBe, b.Rows[i].WillBe);
            }
            Assert.Contains(GHKeyBindingTemplates.OtherBindingsStayText, a.Notes);

            GHKeyBindingEditResult r = ed.ApplyTemplate(a);
            Assert.True(r.Succeeded, r.RefusalReason);
            Assert.True(ed.EngineBindings.IsEmpty);
            GHKeyIdentity north = GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn(layoutId), GHPhysicalKey.KeyW, false);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), ed.Resolver.Resolve(north, GHKeyContextKind.Play).Action);
            GHKeyIdentity x = GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn(layoutId), GHPhysicalKey.KeyX, false);
            Assert.Equal(Name("wait"), ed.Resolver.Resolve(x, GHKeyContextKind.Play).Action);
            Assert.Equal(Name("getdir.self"), ed.Resolver.Resolve(x, GHKeyContextKind.Direction).Action);
        }

        [Fact]
        public void Wasd_OnUs_RelocatesByTheRule()
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver();
            GHTemplatePlan plan = PlanWasd("us", true, resolver);
            GHKeyBindingResolver after = resolver.WithFrontendEntries(plan.Entries);

            Assert.Equal(Name("wield"), after.Resolve(KeyBindingTestData.CtrlShift('w'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("wear"), after.Resolve(KeyBindingTestData.F(2), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("skill"), after.Resolve(KeyBindingTestData.Alt('S'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("swap"), after.Resolve(KeyBindingTestData.CtrlShift('x'), GHKeyContextKind.Play).Action);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.W, GHMoveMode.Far), after.Resolve(Key('A'), GHKeyContextKind.Play).Action);

            Assert.Equal(Name("getpos.all.next"), after.Resolve(Key('i'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.all.prev"), after.Resolve(Key('I'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.door.next"), after.Resolve(Key('g'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.door.prev"), after.Resolve(Key('G'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.valid.next"), after.Resolve(Key('v'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.valid.prev"), after.Resolve(Key('V'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.unexplored.next"), after.Resolve(Key('x'), GHKeyContextKind.Location).Action);

            Assert.Equal(Name("getdir.self2"), after.Resolve(KeyBindingTestData.Alt('s'), GHKeyContextKind.Direction).Action);

            bool found = false;
            foreach (GHTemplatePreviewRow row in plan.Rows)
            {
                if (row.Action == "Wield weapon" && row.Was == "w" && row.WillBe == "Ctrl+Shift+W")
                    found = true;
            }
            Assert.True(found);
        }

        [Fact]
        public void Wasd_OnGerman_PutsSouthWestOnY()
        {
            GHKeyBindingEditor ed = new GHKeyBindingEditor(KeyBindingTestData.Catalog, null, null, null, false, false, false, null);
            GHTemplatePlan plan = PlanWasd("de", true, ed.Resolver);
            Assert.True(ed.ApplyTemplate(plan).Succeeded);
            GHKeyTarget sw = GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Step);
            Assert.Equal(sw, ed.Resolver.Resolve(Key('y'), GHKeyContextKind.Play).Action);
            Assert.Equal(sw, ed.Resolver.Resolve(Key('y'), GHKeyContextKind.Location).Action);
            Assert.Equal(sw, ed.Resolver.Resolve(Key('y'), GHKeyContextKind.Direction).Action);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Far), ed.Resolver.Resolve(Key('Y'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("lootout"), ed.Resolver.Resolve(KeyBindingTestData.CtrlShift('y'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void Wasd_WithoutShiftMovesFar_KeepsTheUpperCaseCommands()
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver();
            GHTemplatePlan plan = PlanWasd("us", false, resolver);
            GHKeyBindingResolver after = resolver.WithFrontendEntries(plan.Entries);
            Assert.Equal(Name("wear"), after.Resolve(Key('W'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("getpos.all.prev"), after.Resolve(Key('A'), GHKeyContextKind.Location).Action);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), after.Resolve(Key('w'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void Wasd_UsesThePositionsOfTheLayout()
        {
            Assert.Equal(Key('z'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("fr"), GHPhysicalKey.KeyW, false));
            Assert.Equal(Key('q'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("fr"), GHPhysicalKey.KeyA, false));
            Assert.Equal(Key('y'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("de"), GHPhysicalKey.KeyZ, false));
            Assert.Equal(Key('w'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("ru"), GHPhysicalKey.KeyW, false));
            Assert.Equal(Key('W'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("ru"), GHPhysicalKey.KeyW, true));
            Assert.Equal(Key('w'), GHKeyBindingTemplates.KeyFor(GHKeyboardLayout.GetBuiltIn("fi"), GHPhysicalKey.KeyW, false));
        }

        [Fact]
        public void RelocationCandidates_FollowTheRule()
        {
            List<GHKeyIdentity> lower = GHKeyBindingTemplates.RelocationCandidates(Key('w'));
            Assert.Equal(KeyBindingTestData.Alt('w'), lower[0]);
            Assert.Equal(KeyBindingTestData.CtrlShift('w'), lower[1]);
            Assert.Equal(KeyBindingTestData.F(2), lower[2]);
            Assert.Equal(KeyBindingTestData.F(12, GHKeyModifiers.Shift), lower[lower.Count - 1]);
            Assert.Equal(24, lower.Count);

            List<GHKeyIdentity> upper = GHKeyBindingTemplates.RelocationCandidates(Key('W'));
            Assert.Equal(KeyBindingTestData.Alt('W'), upper[0]);
            Assert.Equal(KeyBindingTestData.M('W'), upper[0].ClassicByte);
            Assert.Equal(KeyBindingTestData.CtrlShift('w'), upper[1]);
        }

        [Fact]
        public void Wasd_SkipsReservedKeys()
        {
            GHKeyBindingResolver resolver = KeyBindingTestData.Resolver(grip: true);
            GHTemplatePlan plan = PlanWasd("us", true, resolver);
            foreach (GHKeyBindingRelocation rel in plan.Relocations)
            {
                Assert.False(rel.To.NamedKey >= GHNamedKey.F2 && rel.To.NamedKey <= GHNamedKey.F5 && rel.To.Modifiers == GHKeyModifiers.None,
                    GHKeyCode.KeyToText(rel.To));
            }
        }
    }
}
