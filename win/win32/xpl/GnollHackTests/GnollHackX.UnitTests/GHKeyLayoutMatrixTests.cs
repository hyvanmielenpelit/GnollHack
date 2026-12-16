using System;
using System.Collections.Generic;
using System.Text;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the key identity and the engine code of every key and level of every built-in keyboard layout, as the
       platforms pass them to GHKeyIdentity: printable text, AltGr, Ctrl and Alt with a letter, positional letters,
       text of several characters, Turkish, the default keys a layout cannot type, and the WASD template's keys */
    public class GHKeyLayoutMatrixTests
    {
        private static readonly GHKeyboardLevel[] Levels =
        {
            GHKeyboardLevel.Base, GHKeyboardLevel.Shift, GHKeyboardLevel.AltGr, GHKeyboardLevel.AltGrShift,
        };

        /* Byte 0 is in_parse(), so that the context is Play; the scheme is number_pad mode 1 */
        private static byte[] PlayState()
        {
            byte[] state = new byte[24];
            state[0] = 1;
            state[1] = 1 | 4;
            return state;
        }

        public static IEnumerable<object[]> LayoutIds()
        {
            foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
                yield return new object[] { layout.Id };
        }

        public static IEnumerable<object[]> LatinLayoutIds()
        {
            foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
            {
                if (layout.IsLatin)
                    yield return new object[] { layout.Id };
            }
        }

        public static IEnumerable<object[]> NonLatinLayoutIds()
        {
            foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
            {
                if (!layout.IsLatin)
                    yield return new object[] { layout.Id };
            }
        }

        private static GHKeyboardLayout Layout(string id)
        {
            GHKeyboardLayout layout = GHKeyboardLayout.GetBuiltIn(id);
            Assert.NotNull(layout);
            return layout;
        }

        private static bool IsShift(GHKeyboardLevel level)
        {
            return level == GHKeyboardLevel.Shift || level == GHKeyboardLevel.AltGrShift;
        }

        private static bool IsAltGr(GHKeyboardLevel level)
        {
            return level == GHKeyboardLevel.AltGr || level == GHKeyboardLevel.AltGrShift;
        }

        private static bool IsLetterKey(GHPhysicalKey key)
        {
            return key >= GHPhysicalKey.KeyA && key <= GHPhysicalKey.KeyZ;
        }

        private static int FirstCodePoint(string text)
        {
            return char.ConvertToUtf32(text, 0);
        }

        /* Printable text as the platforms pass it, with AltGr as Ctrl and Alt */
        private static GHKeyIdentity Typed(GHPhysicalKey key, string text, GHKeyboardLevel level)
        {
            return GHKeyIdentity.From(key, text, IsShift(level), IsAltGr(level), IsAltGr(level));
        }

        /* The one code a key sends with no key map and in no context; 0 when it sends none */
        private static int DefaultCode(GHKeyIdentity id)
        {
            int[] codes = new int[2];
            int count = GHKeyMapResolver.Empty.Resolve(id, GHKeyReadKind.GetChar, null, false, null, codes);
            return count == 1 ? codes[0] : 0;
        }

        private static string Describe(GHPhysicalKey key, GHKeyboardLevel level, string text)
        {
            return key + "/" + level + " \"" + text + "\"";
        }

        /* ---------- Printable text and AltGr ---------- */

        [Theory]
        [MemberData(nameof(LayoutIds))]
        public void PrintableText_IsItsFirstCodePoint(string layoutId)
        {
            GHKeyboardLayout layout = Layout(layoutId);
            List<string> wrong = new List<string>();
            foreach (GHPhysicalKey key in layout.Keys)
            {
                foreach (GHKeyboardLevel level in Levels)
                {
                    string text = layout.GetText(key, level);
                    if (text == null || layout.IsDeadKey(key, level))
                        continue;
                    GHKeyIdentity id = Typed(key, text, level);
                    if (id.IsEmpty || id.CodePoint != FirstCodePoint(text) || id.Modifiers != GHKeyModifiers.None || id.PhysicalKey != key)
                        wrong.Add(Describe(key, level, text) + " is " + id);
                }
            }
            Assert.Empty(wrong);
        }

        [Theory]
        [MemberData(nameof(LayoutIds))]
        public void AltGrText_LosesCtrlAndAlt(string layoutId)
        {
            GHKeyboardLayout layout = Layout(layoutId);
            List<string> wrong = new List<string>();
            foreach (GHPhysicalKey key in layout.Keys)
            {
                foreach (GHKeyboardLevel level in new GHKeyboardLevel[] { GHKeyboardLevel.AltGr, GHKeyboardLevel.AltGrShift })
                {
                    string text = layout.GetText(key, level);
                    if (text == null || layout.IsDeadKey(key, level))
                        continue;
                    GHKeyIdentity id = Typed(key, text, level);
                    int cp = FirstCodePoint(text);
                    int expectedByte = cp <= 0x7F ? cp : -1;
                    if (!GHKeyIdentity.IsAltGr(id, true, true) || id.ClassicByte != expectedByte)
                        wrong.Add(Describe(key, level, text) + " is " + id);
                }
            }
            Assert.Empty(wrong);
        }

        /* ---------- Ctrl and Alt with a letter ---------- */

        /* WinUI passes the control character ToUnicodeEx gives for the virtual key (MauiProgram.RouteKeyDown). Avalonia
           (GHAvaloniaKeyboard.LetterIdentity), Android (PlatformServiceAndroid.HandleOnKeyDown) and iOS
           (GHUIApplication.HandlePressBegan) pass the letter. The letter is the layout's, or the US letter of the key on
           a layout that types no Latin letter there. */
        [Theory]
        [InlineData(GHPhysicalKey.KeyA, 'a')]   /* us, fi, ru */
        [InlineData(GHPhysicalKey.KeyZ, 'y')]   /* de */
        [InlineData(GHPhysicalKey.KeyQ, 'a')]   /* fr */
        [InlineData(GHPhysicalKey.Semicolon, 's')] /* us-dvorak */
        public void CtrlWithALetter_IsTheSameKeyOnEveryPlatform(GHPhysicalKey key, char letter)
        {
            GHKeyIdentity windows = GHKeyIdentity.From(key, ((char)(letter & 0x1F)).ToString(), false, true, false);
            GHKeyIdentity other = GHKeyIdentity.FromCharacter(letter, true, false, false, key);
            Assert.Equal(windows, other);
            Assert.Equal(letter & 0x1F, DefaultCode(windows));
            Assert.Equal(letter & 0x1F, DefaultCode(other));

            windows = GHKeyIdentity.From(key, ((char)(letter & 0x1F)).ToString(), true, true, false);
            other = GHKeyIdentity.FromCharacter(char.ToUpperInvariant(letter), true, false, true, key);
            Assert.Equal(windows, other);
            Assert.Equal(GHKeyModifiers.Ctrl | GHKeyModifiers.Shift, windows.Modifiers);
            Assert.Equal(letter & 0x1F, DefaultCode(windows));
        }

        /* WinUI passes the text of the key under Shift alone (MauiProgram.RouteAltKeyDown), the other platforms the
           letter */
        [Theory]
        [InlineData("us", GHPhysicalKey.KeyA, 'a')]
        [InlineData("de", GHPhysicalKey.KeyZ, 'y')]
        [InlineData("fr", GHPhysicalKey.KeyQ, 'a')]
        [InlineData("ru", GHPhysicalKey.KeyA, 'a')]
        [InlineData("gr", GHPhysicalKey.KeyA, 'a')]
        [InlineData("il", GHPhysicalKey.KeyA, 'a')]
        public void AltWithALetter_SendsTheSameByteOnEveryPlatform(string layoutId, GHPhysicalKey key, char letter)
        {
            string text = Layout(layoutId).GetText(key, GHKeyboardLevel.Base);
            GHKeyIdentity windows = GHKeyIdentity.From(key, text, false, false, true);
            GHKeyIdentity other = GHKeyIdentity.FromCharacter(letter, false, true, false, key);
            Assert.Equal(0x80 | letter, DefaultCode(windows));
            Assert.Equal(0x80 | letter, DefaultCode(other));
        }

        /* ---------- Positional letters ---------- */

        [Theory]
        [MemberData(nameof(LayoutIds))]
        public void LetterKeys_SendTheUsLetterForNonAsciiText(string layoutId)
        {
            GHKeyboardLayout layout = Layout(layoutId);
            List<string> wrong = new List<string>();
            foreach (GHPhysicalKey key in layout.Keys)
            {
                if (!IsLetterKey(key))
                    continue;
                foreach (GHKeyboardLevel level in new GHKeyboardLevel[] { GHKeyboardLevel.Base, GHKeyboardLevel.Shift })
                {
                    string text = layout.GetText(key, level);
                    if (text == null || layout.IsDeadKey(key, level))
                        continue;
                    GHKeyIdentity id = Typed(key, text, level);
                    int cp = FirstCodePoint(text);
                    char us = GHPhysicalKeys.UsCharacter(key, IsShift(level));
                    int expectedCode = cp > 0x7F ? us : cp;
                    if (id.PositionalLetter != (cp > 0x7F ? us : 0) || DefaultCode(id) != expectedCode)
                        wrong.Add(Describe(key, level, text) + " sends " + DefaultCode(id));
                }
            }
            Assert.Empty(wrong);
        }

        /* Text of several characters is its first one, so these keys are one key for a binding, while the positional
           letter still follows the key */
        [Fact]
        public void ArabicLamAlefKeys_ShareTheIdentityOfLam()
        {
            GHKeyboardLayout ara = Layout("ara");
            GHKeyIdentity lam = Typed(GHPhysicalKey.KeyG, ara.GetText(GHPhysicalKey.KeyG, GHKeyboardLevel.Base), GHKeyboardLevel.Base);
            Assert.Equal(0x0644, lam.CodePoint);
            Assert.Equal('g', DefaultCode(lam));

            string text = ara.GetText(GHPhysicalKey.KeyB, GHKeyboardLevel.Base);
            Assert.Equal(2, text.Length);
            GHKeyIdentity lamAlef = Typed(GHPhysicalKey.KeyB, text, GHKeyboardLevel.Base);
            Assert.Equal(lam, lamAlef);
            Assert.Equal('b', DefaultCode(lamAlef));

            foreach (GHPhysicalKey key in new GHPhysicalKey[] { GHPhysicalKey.KeyB, GHPhysicalKey.KeyG, GHPhysicalKey.KeyT })
            {
                text = ara.GetText(key, GHKeyboardLevel.Shift);
                Assert.Equal(2, text.Length);
                GHKeyIdentity id = Typed(key, text, GHKeyboardLevel.Shift);
                Assert.Equal(lam, id);
                Assert.Equal(GHPhysicalKeys.UsCharacter(key, true), DefaultCode(id));
            }
        }

        [Fact]
        public void TurkishIKeys_SendTheLettersAPlayerExpects()
        {
            GHKeyboardLayout tr = Layout("tr");
            GHKeyIdentity dotless = Typed(GHPhysicalKey.KeyI, tr.GetText(GHPhysicalKey.KeyI, GHKeyboardLevel.Base), GHKeyboardLevel.Base);
            Assert.Equal(0x0131, dotless.CodePoint);
            Assert.Equal('i', DefaultCode(dotless));

            GHKeyIdentity capital = Typed(GHPhysicalKey.KeyI, tr.GetText(GHPhysicalKey.KeyI, GHKeyboardLevel.Shift), GHKeyboardLevel.Shift);
            Assert.Equal('I', capital.CodePoint);
            Assert.Equal('I', DefaultCode(capital));

            GHKeyIdentity dotted = Typed(GHPhysicalKey.Quote, tr.GetText(GHPhysicalKey.Quote, GHKeyboardLevel.Base), GHKeyboardLevel.Base);
            Assert.Equal('i', dotted.CodePoint);
            Assert.Equal('i', DefaultCode(dotted));

            /* Not a letter key, so it has no positional letter */
            GHKeyIdentity dottedCapital = Typed(GHPhysicalKey.Quote, tr.GetText(GHPhysicalKey.Quote, GHKeyboardLevel.Shift), GHKeyboardLevel.Shift);
            Assert.Equal(0x0130, dottedCapital.CodePoint);
            Assert.Equal(0, DefaultCode(dottedCapital));
        }

        /* ---------- The default keys a layout cannot type ---------- */

        /* The default key bytes that some key of the layout sends: text on every level that is not dead, Alt with the Base
           and Shift text, Ctrl with each letter, and the pass-through keys */
        private static HashSet<int> ReachableDefaults(GHKeyboardLayout layout)
        {
            HashSet<int> reachable = new HashSet<int>();
            foreach (GHPhysicalKey key in layout.Keys)
            {
                foreach (GHKeyboardLevel level in Levels)
                {
                    string text = layout.GetText(key, level);
                    if (text == null || layout.IsDeadKey(key, level))
                        continue;
                    reachable.Add(DefaultCode(Typed(key, text, level)));
                    if (!IsAltGr(level))
                        reachable.Add(DefaultCode(GHKeyIdentity.From(key, text, IsShift(level), false, true)));
                }
                char c = layout.GetCharacter(key, GHKeyboardLevel.Base);
                char letter = c >= 'a' && c <= 'z' ? c : !layout.IsLatin ? GHPhysicalKeys.UsLetter(key) : '\0';
                if (letter != '\0')
                    reachable.Add(DefaultCode(GHKeyIdentity.FromCharacter(letter, true, false, false, key)));
            }
            foreach (GHPhysicalKey key in new GHPhysicalKey[] { GHPhysicalKey.Escape, GHPhysicalKey.Tab, GHPhysicalKey.Space, GHPhysicalKey.Backspace })
                reachable.Add(DefaultCode(GHKeyIdentity.From(key, null, false, false, false)));
            reachable.IntersectWith(KeyBindingTestData.Catalog.AllDefaultKeyBytes());
            return reachable;
        }

        private static string KeyTexts(IEnumerable<int> bytes)
        {
            List<int> sorted = new List<int>(bytes);
            sorted.Sort();
            StringBuilder sb = new StringBuilder();
            foreach (int b in sorted)
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(GHKeyCode.ClassicToText(b));
            }
            return sb.ToString();
        }

        /* Meta with a control character, 0x80-0x9D: no keyboard key sends these on any layout */
        [Fact]
        public void EnglishUs_ReachesEveryDefaultExceptMetaControlBytes()
        {
            HashSet<int> missing = new HashSet<int>(KeyBindingTestData.Catalog.AllDefaultKeyBytes());
            missing.ExceptWith(ReachableDefaults(GHKeyboardLayout.EnglishUs));
            foreach (int b in missing)
                Assert.InRange(b, 0x80, 0x9F);
        }

        /* The default keys of the engine that the layout types only through a dead key or not at all. Alt with a character
           takes the Base and Shift text, so M- of an AltGr character is always here. */
        [Theory]
        [InlineData("us", "")]
        [InlineData("gb", "")]
        [InlineData("us-intl", "\" ' ^ ` M-' M-^ M-` M-~")]
        [InlineData("fi", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("no", "^ ` M-] M-^ M-` M-{ M-} M-~")]
        [InlineData("dk", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("de", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("ch", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("fr", "` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("be", "` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("nl", "^ ` M-\\ M-^ M-` M-{ M-} M-~")]
        [InlineData("es", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("it", "` M-] M-` M-{ M-} M-~")]
        [InlineData("pt", "^ ` M-] M-^ M-` M-{ M-} M-~")]
        [InlineData("br", "^ ` M-^ M-` M-~")]
        [InlineData("pl", "M-~")]
        [InlineData("cz", "^ ` M-* M-< M-] M-^ M-` M-{ M-} M-~")]
        [InlineData("tr", "^ ` M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("us-dvorak", "")]
        [InlineData("us-colemak", "")]
        [InlineData("jp", "")]
        [InlineData("kr", "")]
        [InlineData("ru", "# $ & ' < > @ [ ] ^ ` { } M-' M-< M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("ua", "# $ & < > @ [ ] ^ ` { } M-< M-] M-^ M-` M-{ M-| M-} M-~")]
        [InlineData("bg", "# & ' * < > @ [ \\ ] ^ _ ` q { } M-' M-* M-< M-\\ M-] M-^ M-` M-q M-{ M-| M-} M-~")]
        [InlineData("gr", "Q W q M-W M-q")]
        [InlineData("il", "` M-` M-q M-w")]
        [InlineData("ara", "' ; ? C D F L V Z ` M-' M-? M-C M-D M-F M-Z M-`")]
        [InlineData("th", "! # $ & ' * 0 5 058 ; < = > @ M W X Z [ \\ ] ^ ` { } M-' M-* M-1 M-2 M-3 M-4 M-< M-M M-W M-X M-Z M-\\ M-] M-^ M-` M-{ M-| M-} M-~")]
        public void DefaultKeysTheLayoutCannotType(string layoutId, string expected)
        {
            HashSet<int> missing = ReachableDefaults(GHKeyboardLayout.EnglishUs);
            missing.ExceptWith(ReachableDefaults(Layout(layoutId)));
            Assert.Equal(expected, KeyTexts(missing));
        }

        /* ---------- Bindings on the keys of a layout ---------- */

        /* What the key sends while playing under a key map, as the game thread resolves it */
        private static int[] PlayCodes(GHKeyMapResolver map, GHKeyIdentity id)
        {
            int[] codes = new int[2];
            int count = map.Resolve(id, GHKeyReadKind.PosKey, PlayState(), true, null, codes);
            int[] result = new int[count];
            Array.Copy(codes, result, count);
            return result;
        }

        /* The keys of the WASD template that do not move when they are pressed on the layout */
        private static List<string> WasdKeysThatDoNotMove(GHKeyboardLayout layout)
        {
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(GHKeyBindingTemplates.Wasd, new GHKeyBindingTemplateOptions(), layout,
                KeyBindingTestData.Resolver());
            GHKeyMapResolver map = GHKeyMapResolver.Create(plan.Entries);
            List<string> wrong = new List<string>();
            foreach (GHTemplateKeyEntry e in GHKeyBindingTemplates.Entries(GHKeyBindingTemplates.Wasd, new GHKeyBindingTemplateOptions()))
            {
                if (e.Target.Kind != GHKeyTargetKind.Move || e.Target.Mode != GHMoveMode.Step)
                    continue;
                string text = layout.GetText(e.Key, GHKeyboardLevel.Base);
                int[] codes = PlayCodes(map, Typed(e.Key, text, GHKeyboardLevel.Base));
                if (codes.Length != 1 || codes[0] != GHMovementScheme.StepCode(e.Target.Dir))
                    wrong.Add(Describe(e.Key, GHKeyboardLevel.Base, text) + " sends " + string.Join(",", codes));
            }
            return wrong;
        }

        [Theory]
        [MemberData(nameof(LatinLayoutIds))]
        public void WasdTemplate_MovesOnLatinLayouts(string layoutId)
        {
            Assert.Empty(WasdKeysThatDoNotMove(Layout(layoutId)));
        }

        [Theory]
        [MemberData(nameof(NonLatinLayoutIds))]
        public void WasdTemplate_MovesOnNonLatinLayouts(string layoutId)
        {
            Assert.Empty(WasdKeysThatDoNotMove(Layout(layoutId)));
        }

        /* The Key Bindings screen shows on a non-Latin letter what the key map gives its US letter */
        [Fact]
        public void PositionalLetter_DoesWhatTheScreenShows()
        {
            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>();
            entries.Add(new GHKeyMapEntry(KeyBindingTestData.Key('w'), GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step)));
            GHKeyIdentity pressed = Typed(GHPhysicalKey.KeyW, Layout("ru").GetText(GHPhysicalKey.KeyW, GHKeyboardLevel.Base), GHKeyboardLevel.Base);

            GHKeyBindingDisplay shown = KeyBindingTestData.Resolver(frontend: entries).Resolve(pressed, GHKeyContextKind.Play);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.N, GHMoveMode.Step), shown.Action);
            Assert.Equal(new int[] { GHMovementScheme.StepCode(GHMoveDir.N) }, PlayCodes(GHKeyMapResolver.Create(entries), pressed));
        }

        /* ---------- The keys the Key Bindings screen assigns ---------- */

        /* The letter keys on which the screen's identity of a layer is not the one a key press has. The press is the
           layout's Latin letter, or the US letter of the key, under Ctrl on every platform, and under Alt on the
           platforms other than WinUI (see CtrlWithALetter_IsTheSameKeyOnEveryPlatform). */
        private static List<string> LettersTheScreenNamesDifferently(GHKeyboardLayout layout, GHKeyboardLayer layer)
        {
            bool ctrl = layer == GHKeyboardLayer.Ctrl || layer == GHKeyboardLayer.CtrlShift;
            bool shift = layer == GHKeyboardLayer.CtrlShift || layer == GHKeyboardLayer.AltShift;
            List<string> wrong = new List<string>();
            GHPhysicalKey key;
            for (key = GHPhysicalKey.KeyA; key <= GHPhysicalKey.KeyZ; key++)
            {
                char c = char.ToLowerInvariant(layout.GetCharacter(key, GHKeyboardLevel.Base));
                if (c != '\0' && c <= 0x7F && !(c >= 'a' && c <= 'z'))
                    continue; /* a symbol, which a press names by its virtual key or its text */
                char letter = c >= 'a' && c <= 'z' ? c : GHPhysicalKeys.UsLetter(key);
                GHKeyIdentity pressed = GHKeyIdentity.FromCharacter(shift ? char.ToUpperInvariant(letter) : letter, ctrl, !ctrl, shift, key);
                string corner;
                string reason;
                GHKeyIdentity shown = GHKeyboardViewStates.IdentityFor(key, layer, layout, false, out corner, out reason);
                if (shown != pressed)
                    wrong.Add(key + " is " + shown + ", a press is " + pressed);
            }
            return wrong;
        }

        [Theory]
        [InlineData("us")]
        [InlineData("gb")]
        [InlineData("fi")]
        [InlineData("no")]
        [InlineData("de")]
        [InlineData("fr")]
        [InlineData("es")]
        [InlineData("pl")]
        [InlineData("cz")]
        [InlineData("us-dvorak")]
        [InlineData("us-colemak")]
        [InlineData("jp")]
        public void ScreenIdentity_IsThePressedKeyOnLatinLayouts(string layoutId)
        {
            foreach (GHKeyboardLayer layer in new GHKeyboardLayer[] { GHKeyboardLayer.Ctrl, GHKeyboardLayer.CtrlShift, GHKeyboardLayer.Alt, GHKeyboardLayer.AltShift })
                Assert.Empty(LettersTheScreenNamesDifferently(Layout(layoutId), layer));
        }

        [Theory]
        [InlineData("tr")]
        [InlineData("ru")]
        [InlineData("ua")]
        [InlineData("bg")]
        [InlineData("gr")]
        [InlineData("il")]
        [InlineData("ara")]
        [InlineData("th")]
        public void ScreenIdentity_IsThePressedKeyWithCtrl(string layoutId)
        {
            Assert.Empty(LettersTheScreenNamesDifferently(Layout(layoutId), GHKeyboardLayer.Ctrl));
            Assert.Empty(LettersTheScreenNamesDifferently(Layout(layoutId), GHKeyboardLayer.CtrlShift));
        }

        [Theory]
        [InlineData("tr")]
        [InlineData("ru")]
        [InlineData("ua")]
        [InlineData("bg")]
        [InlineData("gr")]
        [InlineData("il")]
        [InlineData("ara")]
        [InlineData("th")]
        public void ScreenIdentity_IsThePressedKeyWithAlt(string layoutId)
        {
            Assert.Empty(LettersTheScreenNamesDifferently(Layout(layoutId), GHKeyboardLayer.Alt));
            Assert.Empty(LettersTheScreenNamesDifferently(Layout(layoutId), GHKeyboardLayer.AltShift));
        }

        /* ---------- Movement keys in a direction prompt ---------- */

        /* getdir() takes one key. A run entry sends the step there, and the default of Shift with an arrow sends the run
           prefix, which is no direction, and leaves the step queued as the next command. */
        [Fact]
        public void ShiftArrow_AimsInADirectionPromptAsARunEntryDoes()
        {
            byte[] state = PlayState();
            state[0] = 4; /* in_getdir */
            GHKeyIdentity key = GHKeyIdentity.FromNamed(GHNamedKey.Right, GHKeyModifiers.Shift, GHPhysicalKey.ArrowRight);
            int[] codes = new int[2];
            GHKeyMapResolver entry = GHKeyMapResolver.Create(new GHKeyMapEntry[] { new GHKeyMapEntry(key, GHKeyTarget.FromMove(GHMoveDir.E, GHMoveMode.Run)) });
            Assert.Equal(1, entry.Resolve(key, GHKeyReadKind.Direction, state, true, null, codes));
            Assert.Equal(GHMovementScheme.StepCode(GHMoveDir.E), codes[0]);

            Assert.Equal(1, GHKeyMapResolver.Empty.Resolve(key, GHKeyReadKind.Direction, state, true, null, codes));
            Assert.Equal(GHMovementScheme.StepCode(GHMoveDir.E), codes[0]);
        }

        /* AZERTY has its comma on the M position, so that Ctrl with it is not Ctrl+M; a Greek layout types ; on Q */
        [Theory]
        [InlineData("fr", GHPhysicalKey.KeyM, "C-U+002C")]
        [InlineData("fr", GHPhysicalKey.Semicolon, "C-m")]
        [InlineData("us-dvorak", GHPhysicalKey.KeyQ, "C-'")]
        [InlineData("gr", GHPhysicalKey.KeyQ, "C-q")]
        [InlineData("fi", GHPhysicalKey.Semicolon, "C-ö")]
        [InlineData("ru", GHPhysicalKey.KeyA, "C-a")]
        [InlineData("fi", GHPhysicalKey.Equal, "")]
        public void KeyUnderModifiers_NamesTheKeyOfTheLayout(string layoutId, GHPhysicalKey key, string expected)
        {
            Assert.Equal(expected, GHKeyCode.KeyToText(Layout(layoutId).KeyUnderModifiers(key, false, true, false)));
        }

        [Theory]
        [InlineData("fi", GHPhysicalKey.Semicolon, false, "C-M-ö")]
        [InlineData("ru", GHPhysicalKey.KeyA, true, "C-M-S-a")]
        [InlineData("de", GHPhysicalKey.KeyZ, false, "C-M-y")]
        public void KeyUnderModifiers_KeepsCtrlWithAlt(string layoutId, GHPhysicalKey key, bool shift, string expected)
        {
            Assert.Equal(expected, GHKeyCode.KeyToText(Layout(layoutId).KeyUnderModifiers(key, shift, true, true)));
        }

        /* AltGr+E types the euro sign on many layouts; it is not E */
        [Theory]
        [InlineData("€")]
        [InlineData("©")]
        [InlineData("«")]
        [InlineData("→")]
        [InlineData("¶")]
        [InlineData("“")]
        public void AltGrSymbols_HaveNoPositionalLetter(string text)
        {
            GHKeyIdentity id = GHKeyIdentity.From(GHPhysicalKey.KeyE, text, false, true, true);
            Assert.Equal(0, id.PositionalLetter);
            Assert.Equal(0, DefaultCode(id));
        }

        [Fact]
        public void CapsLock_GivesTheUpperCasePositionalLetter()
        {
            Assert.Equal('A', GHKeyIdentity.From(GHPhysicalKey.KeyA, "Ф", false, false, false).PositionalLetter);
            Assert.Equal('a', GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, false).PositionalLetter);
        }

        /* ---------- Layout detection ---------- */

        /* An invariant culture, as the Avalonia builds have, names no language */
        [Fact]
        public void ForLanguage_GivesEnglishUsForAnInvariantCulture()
        {
            Assert.Same(GHKeyboardLayout.EnglishUs, GHKeyboardLayout.ForLanguage(""));
            Assert.Same(GHKeyboardLayout.EnglishUs, GHKeyboardLayout.ForLanguage(System.Globalization.CultureInfo.InvariantCulture.Name));
        }
    }
}
