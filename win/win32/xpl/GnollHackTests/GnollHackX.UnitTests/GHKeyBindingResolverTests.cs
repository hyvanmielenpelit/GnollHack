using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the display resolver: sources, scheme locks, precedence of the frontend layer, reserved keys, positional
       letters, pending changes and the helpers for shortcut labels */
    public class GHKeyBindingResolverTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static int M(int c)
        {
            return KeyBindingTestData.M(c);
        }

        private static GHKeyIdentity Key(int b)
        {
            return KeyBindingTestData.Key(b);
        }

        private static GHKeyTarget Name(string name)
        {
            return GHKeyTarget.FromName(name);
        }

        private static GHKeyMapEntry Entry(GHKeyIdentity id, GHKeyTarget t)
        {
            return new GHKeyMapEntry(id, t);
        }

        [Fact]
        public void NumberPad_SchemeKeysAndDefaults()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver();
            Assert.True(r.Scheme.NumPad);

            GHKeyBindingDisplay alt1 = r.Resolve(KeyBindingTestData.Alt('1'), GHKeyContextKind.Play);
            Assert.True((alt1.Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Far), alt1.Action);

            GHKeyBindingDisplay altH = r.Resolve(KeyBindingTestData.Alt('h'), GHKeyContextKind.Play);
            Assert.Equal(Name("handedness"), altH.Action);
            Assert.Equal(GHKeyBindingSource.Default, altH.Source);
            Assert.Equal(GHKeyBindingLayer.Engine, altH.Layer);

            Assert.Equal(Name("rush"), r.Resolve(Key('5'), GHKeyContextKind.Play).Action);
            Assert.True((r.Resolve(Key('5'), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.True((r.Resolve(KeyBindingTestData.Alt('5'), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            GHKeyBindingDisplay alt0 = r.Resolve(KeyBindingTestData.Alt('0'), GHKeyContextKind.Play);
            Assert.False(alt0.IsLocked);  /* the interface default runs before the engine's pcHack M('0') */
            Assert.Equal(GHKeyTarget.FromGui(GHGuiAction.ZoomReset), alt0.Action);
            Assert.Equal(GHKeyBindingSource.DefaultBehavior, alt0.Source);
            GHKeyBindingDisplay ctrl0 = r.Resolve(KeyBindingTestData.Ctrl('0'), GHKeyContextKind.Play);
            Assert.Equal(GHKeyTarget.FromGui(GHGuiAction.ZoomReset), ctrl0.Action);
            Assert.Equal(GHKeyBindingSource.DefaultBehavior, ctrl0.Source);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), r.Resolve(Key('8'), GHKeyContextKind.Play).Action);

            Assert.Equal(Name("help"), r.Resolve(Key('h'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("kick"), r.Resolve(Key('k'), GHKeyContextKind.Play).Action);
            Assert.Equal(Name("run"), r.Resolve(Key('G'), GHKeyContextKind.Play).Action);
            Assert.False(r.Resolve(Key('h'), GHKeyContextKind.Play).IsLocked);

            Assert.True((r.Resolve(Key('n'), GHKeyContextKind.Location).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.True((r.Resolve(Key('N'), GHKeyContextKind.Location).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SE, GHMoveMode.Far), r.Resolve(Key('N'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getpos.door.next"), r.Resolve(Key('d'), GHKeyContextKind.Location).Action);
            Assert.Equal(Name("getdir.self2"), r.Resolve(Key('s'), GHKeyContextKind.Direction).Action);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.Up, GHMoveMode.Step), r.Resolve(Key('<'), GHKeyContextKind.Direction).Action);
            GHKeyBindingDisplay kLoc = r.Resolve(Key('k'), GHKeyContextKind.Location);
            Assert.True((kLoc.Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Far), kLoc.Action);
            Assert.False(r.Resolve(Key('w'), GHKeyContextKind.Location).HasAction);
        }

        [Fact]
        public void ViKeys_SchemeKeysAndCountDigits()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(viKeys: true);
            Assert.False(r.Scheme.NumPad);

            GHKeyBindingDisplay b = r.Resolve(Key('B'), GHKeyContextKind.Play);
            Assert.True((b.Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Far), b.Action);
            GHKeyBindingDisplay cb = r.Resolve(KeyBindingTestData.Ctrl('b'), GHKeyContextKind.Play);
            Assert.True((cb.Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Run), cb.Action);

            GHKeyBindingDisplay one = r.Resolve(Key('1'), GHKeyContextKind.Play);
            Assert.True((one.Flags & GHKeyBindingFlags.CountDigit) != 0);
            Assert.True(one.IsLocked);

            Assert.True((r.Resolve(Key('n'), GHKeyContextKind.Location).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.True((r.Resolve(Key('N'), GHKeyContextKind.Location).Flags & GHKeyBindingFlags.SchemeKey) != 0);
            Assert.False(r.Resolve(KeyBindingTestData.Alt('1'), GHKeyContextKind.Play).IsLocked);
            Assert.Equal(Name("handedness"), r.Resolve(KeyBindingTestData.Alt('1'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void DefaultBehavior_OfNamedKeys()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver();
            GHKeyBindingDisplay up = r.Resolve(GHKeyIdentity.FromNamed(GHNamedKey.Up, GHKeyModifiers.None, GHPhysicalKey.None), GHKeyContextKind.Play);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), up.Action);
            Assert.Equal(GHKeyBindingSource.DefaultBehavior, up.Source);
            GHKeyBindingDisplay f10 = r.Resolve(KeyBindingTestData.F(10), GHKeyContextKind.Location);
            Assert.Equal(GHKeyTarget.FromGui(GHGuiAction.GameMenu), f10.Action);
            Assert.False(r.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play).HasAction);
            Assert.True(r.HasKeyboardKey(GHKeyTarget.FromGui(GHGuiAction.GameMenu), GHKeyContextKind.Play));
        }

        [Fact]
        public void Sources_OptionsFileAndThisScreen()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings("OPTIONS=color\nBINDINGS=K:search\n", Catalog);
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(options: o);
            GHKeyBindingDisplay k = r.Resolve(Key('K'), GHKeyContextKind.Play);
            Assert.Equal(Name("search"), k.Action);
            Assert.Equal(GHKeyBindingSource.OptionsFile, k.Source);
            Assert.Equal(2, k.OptionsFileLine);
            Assert.True((k.Flags & GHKeyBindingFlags.ChangedFromDefault) != 0);
            Assert.False(k.DefaultAction.Kind != GHKeyTargetKind.None);

            GHEngineBindings e = new GHEngineBindings();
            e.SetCommand('K', "kick", false);
            r = KeyBindingTestData.Resolver(options: o, engine: e);
            k = r.Resolve(Key('K'), GHKeyContextKind.Play);
            Assert.Equal(Name("kick"), k.Action);
            Assert.Equal(GHKeyBindingSource.ThisScreen, k.Source);
        }

        [Fact]
        public void OptionsFileNumberPad_SetsTheScheme()
        {
            GHOptionsFileBindings o = GHKeyBindingFile.ParseOptionsFileBindings("OPTIONS=number_pad:0\n", Catalog);
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(viKeys: false, options: o);
            Assert.False(r.Scheme.NumPad);
            Assert.True((r.Resolve(Key('h'), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.SchemeKey) != 0);

            Assert.True(GHKeyBindingResolver.EffectiveScheme(GHMovementSchemes.NumberPad, o, true).NumPad);
            Assert.False(GHKeyBindingResolver.EffectiveScheme(null, o, false).NumPad);
            Assert.False(GHKeyBindingResolver.EffectiveScheme(null, null, true).NumPad);
            Assert.True(GHKeyBindingResolver.EffectiveScheme(null, null, false).NumPad);
        }

        [Fact]
        public void Frontend_HidesTheEngineBinding()
        {
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(Entry(KeyBindingTestData.F(5), Name("search")));
            fe.Add(Entry(Key('w'), GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)));
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(frontend: fe);

            GHKeyBindingDisplay f5 = r.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Play);
            Assert.Equal(Name("search"), f5.Action);
            Assert.Equal(GHKeyBindingLayer.Frontend, f5.Layer);
            Assert.Equal(GHKeyBindingSource.ThisScreen, f5.Source);
            Assert.False(r.Resolve(KeyBindingTestData.F(5), GHKeyContextKind.Location).HasAction);

            GHKeyBindingDisplay w = r.Resolve(Key('w'), GHKeyContextKind.Play);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), w.Action);
            Assert.True((w.Flags & GHKeyBindingFlags.HiddenByFrontendEntry) != 0);
            Assert.Equal(Name("wield"), w.HiddenEngineAction);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), r.Resolve(Key('w'), GHKeyContextKind.Direction).Action);

            Assert.False(r.HasKeyboardKey(Name("wield"), GHKeyContextKind.Play));
            Assert.Contains(KeyBindingTestData.F(5), r.KeysFor(Name("search"), GHKeyContextKind.Play));
            Assert.Contains(Key('s'), r.KeysFor(Name("search")));
        }

        [Fact]
        public void Frontend_EntryOnALocationSchemeKeyIsShown()
        {
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(Entry(Key('y'), GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Step)));
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(frontend: fe);
            GHKeyBindingDisplay loc = r.Resolve(Key('y'), GHKeyContextKind.Location);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Step), loc.Action);
            Assert.Equal(GHKeyBindingLayer.Frontend, loc.Layer);
            Assert.False(loc.IsLocked);
            Assert.True((loc.Flags & GHKeyBindingFlags.HiddenByFrontendEntry) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.NW, GHMoveMode.Far), loc.HiddenEngineAction);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.SW, GHMoveMode.Step), r.Resolve(Key('y'), GHKeyContextKind.Play).Action);
        }

        [Fact]
        public void CtrlShiftLetter_IsAnAliasDefault()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver();
            GHKeyBindingDisplay d = r.Resolve(KeyBindingTestData.CtrlShift('w'), GHKeyContextKind.Play);
            Assert.Equal(GHKeyBindingSource.DefaultBehavior, d.Source);
            Assert.True(GHKeyBindingResolver.IsAliasDefault(d));
            Assert.True(GHKeyBindingTemplates.IsFree(r, KeyBindingTestData.CtrlShift('w'), GHKeyContextKind.Play));
            Assert.False(GHKeyBindingResolver.IsAliasDefault(r.Resolve(KeyBindingTestData.F(10), GHKeyContextKind.Play)));
        }

        [Fact]
        public void Frontend_ContextEntryOverridesMovement()
        {
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(Entry(Key('w'), GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)));
            fe.Add(Entry(Key('w'), Name("kick")));
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(frontend: fe);
            GHKeyBindingDisplay play = r.Resolve(Key('w'), GHKeyContextKind.Play);
            Assert.Equal(Name("kick"), play.Action);
            Assert.True((play.Flags & GHKeyBindingFlags.OverriddenInContext) != 0);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), r.Resolve(Key('w'), GHKeyContextKind.Location).Action);
        }

        [Fact]
        public void KeysFor_ListsEveryKeyOfAnAction()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver();
            List<GHKeyIdentity> kick = r.KeysFor(Name("kick"), GHKeyContextKind.Play);
            Assert.Contains(Key('k'), kick);
            Assert.Contains(KeyBindingTestData.Ctrl('d'), kick);
            Assert.True(r.HasKeyboardKey(Name("nopickup"), GHKeyContextKind.Play));
            Assert.True(r.HasKeyboardKey(Name("reqmenu"), GHKeyContextKind.Play));
            Assert.Contains(Key('m'), r.KeysFor(Name("nopickup")));
            Assert.Empty(r.KeysFor(Name("terrain")));
            Assert.DoesNotContain(KeyBindingTestData.Alt('1'), r.KeysFor(Name("handedness")));
            Assert.Contains(KeyBindingTestData.Alt('h'), r.KeysFor(Name("handedness")));
        }

        [Fact]
        public void UsableBytes_SkipSchemeKeys()
        {
            GHKeyBindingResolver np = KeyBindingTestData.Resolver();
            Assert.Equal(M('h'), np.UsableByte("handedness"));
            GHKeyBindingResolver vi = KeyBindingTestData.Resolver(viKeys: true);
            Assert.Equal(M('A'), vi.UsableByte("annotate"));
            Assert.Equal(M('1'), vi.UsableByte("handedness"));
        }

        [Fact]
        public void ReservedAndUnavailableKeys()
        {
            string owner;
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(4, GHKeyModifiers.Alt), GHKeyBindingPlatform.Windows, false, false, out owner));
            Assert.False(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(4), GHKeyBindingPlatform.Windows, false, false, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(3), GHKeyBindingPlatform.Linux, true, false, out owner));
            Assert.False(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(3), GHKeyBindingPlatform.Linux, false, false, out owner));
            Assert.False(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(3, GHKeyModifiers.Shift), GHKeyBindingPlatform.Linux, true, false, out owner));
            Assert.False(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(6), GHKeyBindingPlatform.Linux, true, false, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(12), GHKeyBindingPlatform.Windows, false, true, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(12, GHKeyModifiers.Shift), GHKeyBindingPlatform.Windows, false, true, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(12, GHKeyModifiers.Ctrl), GHKeyBindingPlatform.Linux, false, true, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(12, GHKeyModifiers.Alt | GHKeyModifiers.Shift), GHKeyBindingPlatform.Windows, false, true, out owner));
            Assert.False(GHKeyBindingResolver.IsReserved(KeyBindingTestData.F(12, GHKeyModifiers.Shift), GHKeyBindingPlatform.Windows, false, false, out owner));

            GHKeyIdentity shiftTab = GHKeyIdentity.From(GHPhysicalKey.Tab, null, true, false, false);
            GHKeyIdentity ctrlTab = GHKeyIdentity.From(GHPhysicalKey.Tab, null, false, true, false);
            Assert.True(GHKeyBindingResolver.IsReserved(shiftTab, GHKeyBindingPlatform.Windows, false, true, out owner));
            Assert.Contains("Steam", owner);
            Assert.True(GHKeyBindingResolver.IsReserved(ctrlTab, GHKeyBindingPlatform.Linux, false, true, out owner));
            Assert.Contains("Steam", owner);
            Assert.True(GHKeyBindingResolver.IsReserved(shiftTab, GHKeyBindingPlatform.Windows, false, false, out owner));
            Assert.Equal("Tab moves between controls", owner);
            Assert.True(GHKeyBindingResolver.IsReserved(Key(27), GHKeyBindingPlatform.Windows, false, false, out owner));
            Assert.True(GHKeyBindingResolver.IsReserved(Key(' '), GHKeyBindingPlatform.Windows, false, false, out owner));

            GHKeyBindingResolver r = KeyBindingTestData.Resolver(grip: true);
            Assert.True((r.Resolve(KeyBindingTestData.F(2), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.Reserved) != 0);
            Assert.False(r.Resolve(KeyBindingTestData.F(2), GHKeyContextKind.Play).HasAction);

            string reason;
            GHKeyIdentity ctrlAltA = GHKeyIdentity.FromCharacter('a', true, true, false, GHPhysicalKey.None);
            Assert.True(GHKeyBindingResolver.IsUnavailable(ctrlAltA, GHKeyBindingPlatform.Windows, out reason));
            Assert.False(GHKeyBindingResolver.IsUnavailable(ctrlAltA, GHKeyBindingPlatform.Linux, out reason));
            Assert.True(GHKeyBindingResolver.IsUnavailable(ctrlAltA, GHKeyBindingPlatform.Android, out reason));
            Assert.False(GHKeyBindingResolver.IsUnavailable(KeyBindingTestData.F(5, GHKeyModifiers.Ctrl | GHKeyModifiers.Alt), GHKeyBindingPlatform.Android, out reason));
        }

        [Fact]
        public void RelocationSkipsSteamKeys()
        {
            GHKeyIdentity shiftF12 = KeyBindingTestData.F(12, GHKeyModifiers.Shift);
            Assert.Contains(shiftF12, GHKeyBindingTemplates.RelocationCandidates(Key('q')));
            Assert.True(GHKeyBindingTemplates.IsFree(KeyBindingTestData.Resolver(), shiftF12, GHKeyContextKind.Play));
            Assert.False(GHKeyBindingTemplates.IsFree(KeyBindingTestData.Resolver(steam: true), shiftF12, GHKeyContextKind.Play));
        }

        [Fact]
        public void Positional_NonLatinLetter()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver();
            GHKeyIdentity ef = GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, false);
            GHKeyBindingDisplay d = r.Resolve(ef, GHKeyContextKind.Play);
            Assert.Equal(Name("apply"), d.Action);
            Assert.Equal(GHKeyBindingSource.Positional, d.Source);
            Assert.Equal('a', d.PositionalLetter);
        }

        [Fact]
        public void Pending_InARunningGame()
        {
            GHEngineBindings e = new GHEngineBindings();
            e.SetCommand('K', "kick", false);
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(engine: e, running: GHMovementSchemes.NumberPad, runningEngine: new GHEngineBindings());
            GHKeyBindingDisplay k = r.Resolve(Key('K'), GHKeyContextKind.Play);
            Assert.Equal(Name("kick"), k.Action);
            Assert.True(k.IsPending);
            Assert.False(r.Resolve(Key('k'), GHKeyContextKind.Play).IsPending);

            GHEngineBindings internalKey = new GHEngineBindings();
            internalKey.SetCommand(0x9F, "terrain", true);
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(Entry(KeyBindingTestData.F(6), Name("terrain")));
            r = KeyBindingTestData.Resolver(engine: internalKey, frontend: fe, running: GHMovementSchemes.NumberPad, runningEngine: new GHEngineBindings());
            Assert.True(r.Resolve(KeyBindingTestData.F(6), GHKeyContextKind.Play).IsPending);
            Assert.True((r.Resolve(Key(0x9F), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.Internal) == 0); /* no key produces 0x9F */
        }

        [Fact]
        public void RunningScheme_IsFollowed()
        {
            GHKeyBindingResolver r = KeyBindingTestData.Resolver(viKeys: false, running: GHMovementSchemes.ViKeys);
            Assert.False(r.Scheme.NumPad);
            Assert.True((r.Resolve(Key('h'), GHKeyContextKind.Play).Flags & GHKeyBindingFlags.SchemeKey) != 0);
        }

        [Fact]
        public void LabelHelpers()
        {
            List<GHKeyMapEntry> fe = new List<GHKeyMapEntry>();
            fe.Add(Entry(Key('w'), GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)));
            fe.Add(Entry(KeyBindingTestData.CtrlShift('w'), Name("wield")));
            fe.Add(Entry(KeyBindingTestData.F(5), Name("wield")));
            fe.Add(Entry(Key('i'), Name("getpos.all.next")));
            GHKeyMapResolver map = GHKeyMapResolver.Create(fe);

            Assert.True(GHKeyBindingResolver.IsClassicByteHiddenInPlay(map, 'w'));
            Assert.False(GHKeyBindingResolver.IsClassicByteHiddenInPlay(map, 'e'));
            Assert.False(GHKeyBindingResolver.IsClassicByteHiddenInPlay(map, 'i'));
            Assert.False(GHKeyBindingResolver.IsClassicByteHiddenInPlay(map, 0x9F));

            Assert.Equal(KeyBindingTestData.F(5), GHKeyBindingResolver.FirstFrontendKeyForCommand(map, "wield"));
            Assert.True(GHKeyBindingResolver.FirstFrontendKeyForCommand(map, "kick").IsEmpty);
            Assert.True(GHKeyBindingResolver.FirstFrontendKeyForCommand(map, "getpos.all.next").IsEmpty);
        }
    }
}
