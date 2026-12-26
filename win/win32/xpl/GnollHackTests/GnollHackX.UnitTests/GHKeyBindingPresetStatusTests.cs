using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the preset in use as the Settings page names it */
    public class GHKeyBindingPresetStatusTests
    {
        private const string Default = GHKeyBindingTemplates.GnollHackDefaultActiveId;
        private const string ViKeys = GHKeyBindingTemplates.ViKeysActiveId;
        private const string Wasd = GHKeyBindingTemplates.WasdActiveId;
        private const string WasdNear = GHKeyBindingTemplates.WasdNearActiveId;
        private const string PlayerPreset = "0f8fad5b-d9cb-469f-a165-70867728950e";

        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static GHKeyBindingEditor NewEditor(string optionsText)
        {
            return new GHKeyBindingEditor(Catalog, GHKeyBindingFile.ParseOptionsFileBindings(optionsText, Catalog), null, null, false,
                false, false, null, macros: GHMacroSet.BuiltInOnly);
        }

        /* An editor with a system preset active */
        private static GHKeyBindingEditor NewEditor(string presetId, GHKeyboardLayout layout, string optionsText = "")
        {
            GHKeyBindingEditor ed = NewEditor(optionsText);
            GHKeyBindingTemplate template;
            GHKeyBindingTemplateOptions options;
            Assert.True(GHKeyBindingTemplates.TryParseActiveId(presetId, out template, out options));
            Assert.True(ed.ActivateBuiltIn(template, options, layout).Succeeded);
            return ed;
        }

        /* What the Settings page would read after the editor's bindings were saved */
        private static GHKeyBindingPresetStatus Status(GHKeyBindingEditor ed, string storedId, GHKeyboardLayout layout = null,
            string optionsText = "")
        {
            GHKeyBindingFilesReadResult files = new GHKeyBindingFilesReadResult();
            files.OptionsFile = GHKeyBindingFile.ParseOptionsFileBindings(optionsText, Catalog);
            files.KeyBindings = GHKeyBindingFile.ParseKeyBindingsText(ed.FormatKeyBindingsText("\n"), Catalog);
            files.Keymap = GHKeyBindingFile.ParseKeymapText(ed.FormatKeymapText("\n"));
            files.Macros = GHKeyBindingFile.ParseMacrosText("");
            return GHKeyBindingPresetStatus.Create(files, Catalog, storedId, layout, GHKeyBindingPlatform.Windows, false, false);
        }

        private static void AssertTexts(string numberPad, string viKeys, GHKeyBindingPresetStatus status)
        {
            Assert.Equal(numberPad, status.Text(false));
            Assert.Equal(viKeys, status.Text(true));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(Default)]
        [InlineData(ViKeys)]
        public void NoBindings_FollowsTheViKeysSetting(string storedId)
        {
            AssertTexts("Default", "Vi-keys", Status(NewEditor(""), storedId));
        }

        [Theory]
        [InlineData(Wasd)]
        [InlineData(WasdNear)]
        public void Wasd_IsCustomWithViKeys(string id)
        {
            GHKeyBindingEditor ed = NewEditor(id, GHKeyboardLayout.EnglishUs);
            AssertTexts("WASD", "Custom", Status(ed, id, GHKeyboardLayout.EnglishUs));
        }

        [Fact]
        public void Wasd_ComparesWithTheKeyboardLayout()
        {
            GHKeyboardLayout french = GHKeyboardLayout.ForLanguage("fr-FR");
            GHKeyBindingEditor ed = NewEditor(Wasd, french);
            Assert.Equal("WASD", Status(ed, Wasd, french).Text(false));
            Assert.Equal("Custom", Status(ed, Wasd, GHKeyboardLayout.EnglishUs).Text(false));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(Default)]
        [InlineData(ViKeys)]
        [InlineData(Wasd)]
        public void ChangedKey_IsCustom(string storedId)
        {
            GHKeyBindingEditor ed = NewEditor(storedId ?? Default, GHKeyboardLayout.EnglishUs);
            Assert.True(ed.Assign(KeyBindingTestData.F(5), GHKeyContextKind.Play, GHKeyTarget.FromName("search")).Succeeded);
            AssertTexts("Custom", "Custom", Status(ed, storedId, GHKeyboardLayout.EnglishUs));
        }

        [Fact]
        public void PlayerPreset_IsCustomEvenWithTheDefaultBindings()
        {
            AssertTexts("Custom", "Custom", Status(NewEditor(""), PlayerPreset));
        }

        [Fact]
        public void OptionsFileBindings_DoNotCount()
        {
            const string Options = "BINDINGS=K:kick\n";
            Assert.NotEmpty(GHKeyBindingFile.ParseOptionsFileBindings(Options, Catalog).Items);
            AssertTexts("Default", "Vi-keys", Status(NewEditor(Options), null, null, Options));
            GHKeyBindingEditor ed = NewEditor(Wasd, GHKeyboardLayout.EnglishUs, Options);
            Assert.Equal("WASD", Status(ed, Wasd, GHKeyboardLayout.EnglishUs, Options).Text(false));
        }

        [Fact]
        public void OptionsFileNumberPad_KeepsTheStoredPreset()
        {
            const string Options = "OPTIONS=number_pad:2\n";
            AssertTexts("Default", "Default", Status(NewEditor(Options), Default, null, Options));
            GHKeyBindingEditor ed = NewEditor(Wasd, GHKeyboardLayout.EnglishUs, Options);
            AssertTexts("WASD", "WASD", Status(ed, Wasd, GHKeyboardLayout.EnglishUs, Options));
        }

        [Fact]
        public void UnreadableFilesOrNoCatalog_GiveNoStatus()
        {
            GHKeyBindingFilesReadResult files = new GHKeyBindingFilesReadResult();
            files.FailedFileName = GHKeyBindingFile.KeymapFileName;
            Assert.Null(GHKeyBindingPresetStatus.Create(files, Catalog, null, null, GHKeyBindingPlatform.Windows, false, false));
            Assert.Null(GHKeyBindingPresetStatus.Create(null, Catalog, null, null, GHKeyBindingPlatform.Windows, false, false));
        }
    }
}
