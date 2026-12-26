using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* The preset in use as the Settings page names it, for both values of the Default Vi-Keys setting: a system preset
       when the Key Bindings screen would show its name without "(modified)", else Custom. Immutable. */
    public sealed class GHKeyBindingPresetStatus
    {
        public const string DefaultText = "Default";
        public const string WasdText = "WASD";
        public const string ViKeysText = "Vi-keys";
        public const string CustomText = "Custom";

        private readonly string _numberPadText;
        private readonly string _viKeysText;

        private GHKeyBindingPresetStatus(string numberPadText, string viKeysText)
        {
            _numberPadText = numberPadText;
            _viKeysText = viKeysText;
        }

        /* The label's text for a value of the Default Vi-Keys setting */
        public string Text(bool defaultViKeys)
        {
            return defaultViKeys ? _viKeysText : _numberPadText;
        }

        /* storedId is the stored active template id, null or empty for none; layout is the Key Bindings screen's keyboard
           layout, which only WASD needs. Null when the files were not read or the catalog is missing. */
        public static GHKeyBindingPresetStatus Create(GHKeyBindingFilesReadResult files, GHKeyBindingCatalog catalog, string storedId,
            GHKeyboardLayout layout, GHKeyBindingPlatform platform, bool gripBridgeActive, bool steam)
        {
            if (files == null || !files.Succeeded || files.KeyBindings == null || files.Keymap == null || catalog == null)
                return null;
            return new GHKeyBindingPresetStatus(
                FindText(files, catalog, storedId, layout, platform, gripBridgeActive, steam, false),
                FindText(files, catalog, storedId, layout, platform, gripBridgeActive, steam, true));
        }

        private static string FindText(GHKeyBindingFilesReadResult files, GHKeyBindingCatalog catalog, string storedId,
            GHKeyboardLayout layout, GHKeyBindingPlatform platform, bool gripBridgeActive, bool steam, bool viKeys)
        {
            GHEngineBindings engine = files.KeyBindings.Bindings;
            List<GHKeyMapEntry> entries = files.Keymap.Entries;
            string id = GHKeyBindingEditor.ResolveStoredActiveTemplateId(storedId, viKeys, engine, entries, files.OptionsFile);
            GHKeyBindingTemplate template;
            GHKeyBindingTemplateOptions options;
            if (!GHKeyBindingTemplates.TryParseActiveId(id, out template, out options))
                return CustomText;
            options.Mac = platform == GHKeyBindingPlatform.MacOS || platform == GHKeyBindingPlatform.iOS;

            GHKeyBindingEditor editor = new GHKeyBindingEditor(catalog, files.OptionsFile, engine, entries, viKeys, false, false, null,
                null, platform, gripBridgeActive, steam, id, macros: files.Macros != null ? files.Macros.Macros : null);
            GHKeyBindingSnapshot snapshot;
            try
            {
                snapshot = editor.SnapshotFromBuiltIn(template, options, layout, null);
            }
            catch (InvalidOperationException)
            {
                return CustomText;
            }
            return editor.Matches(snapshot) ? ShortName(template.Kind) : CustomText;
        }

        private static string ShortName(GHKeyBindingTemplateKind kind)
        {
            switch (kind)
            {
            case GHKeyBindingTemplateKind.Wasd:
                return WasdText;
            case GHKeyBindingTemplateKind.ViKeys:
                return ViKeysText;
            default:
                return DefaultText;
            }
        }
    }
}
