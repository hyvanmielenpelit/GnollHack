using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    public interface IGnollHackService
    {
        Task InitializeGnollHack();
        Task InitializeFilesInSettings(Secrets settings);
        Task ResetDefaultsFile();

        void LoadLibrary();
        void UnloadLibrary();
        string GetGnollHackPath();
        void InitializeTileData();
        void GetGlyphArrays(out IntPtr gl2ti, out int size1, out IntPtr gltifl, out int gltifl_size);
        void GetTileArrays(out IntPtr ti2an, out int size2, out IntPtr ti2en, out int size3, out IntPtr ti2ad, out int size4, out IntPtr anoff_ptr, out int anoff_size, out IntPtr enoff_ptr, out int enoff_size, out IntPtr reoff_ptr, out int reoff_size);
        int GetTotalTiles();
        void SetGlyphArrays(IntPtr ptr_gl2ti, int size_gl2ti, IntPtr ptr_gltifl, int size_gltifl);
        void SetTile2AnimationArray(IntPtr ptr_ti2an, int size_ti2an);
        int GetUnexploredGlyph();
        int GetNoGlyph();
        void GetOffs(out int a, out int e, out int r, out int gen_tile, out int hit_tile, out int ui_tile, out int spell_tile, out int skill_tile, out int command_tile, out int buff_tile, out int cursor_off);
        List<AnimationDefinition> GetAnimationArray();
        List<EnlargementDefinition> GetEnlargementArray();
        List<ReplacementDefinition> GetReplacementArray();
        List<AutoDrawDefinition> GetAutoDrawArray();
        int GetTileAnimationIndexFromGlyph(int glyph);
        bool GlyphIsExplosion(int glyph);
        bool GlyphIsZap(int glyph);
        bool GlyphIsAnyDying(int glyph);
        int GetAnimatedTile(int ntile, int tile_animation_idx, int play_type, long interval_counter,
            out int frame_idx_ptr, out int main_tile_idx_ptr, out sbyte mapAnimated, ref int autodraw_ptr);

        int ZapGlyphToCornerGlyph(int adjglyph, ulong adjflags, int source_dir);
        int Test();

        string GetVersionString();
        string GetVersionId();
        ulong GetVersionNumber();
        ulong GetVersionCompatibility();
        string GetPropertyName(int prop_index);
        List<string> GetExtendedCommands();
        string DumplogDateString(long startdate);
        void SetPetMID(uint m_id);
        int Chmod(string filename, uint mode);

        int StartGnollHack(GHGame ghGame);

        void SaveAndRestoreSavedGame(int save_style);
        void TallyRealTime();
        bool ValidateSaveFile(string filename, out string out_str);
        bool GetSaveFileInfo(string filename, out ulong version, out ulong compat, out uint saveFlags, out long timeStamp, out int glyph, out int guiGlyph, out long turnCount);
        bool GetSaveFileDescription(string filename, out string characterDesc, out string locationDesc, out string modeDesc);
        int CheckCurrentFileDescriptor();
        void ReportFileDescriptors();
        bool IncreaseFileDescriptorLimitToAtLeast(int min_cur);
        int GetFileDescriptorLimit(bool is_max_limit);
        string GenerateAiSnapshot();
        int GetMaxManuals();
        int GetFirstCatalogue();
        int GetNumCatalogues();
        int GetMaxMajorConsultations();

        bool IsDebug();

        bool GetCharacterClickAction();
        void SetCharacterClickAction(bool newValue);
        void SetMetricSystem(bool newValue);
        bool GetGetPositionArrows();
        void SetGetPositionArrows(bool newValue);
        bool GetGetPositionLookArrows();
        void SetGetPositionLookArrows(bool newValue);
        void SetDiceAsRanges(bool newValue);
        void SetDamageFormula(bool newValue);
        void SetWornShowsEquipment(bool newValue);
        void SetNoPetsPreference(bool newValue);
        void SetAutoDig(bool newValue);
        void SetIgnoreStopping(bool newValue);
        /* Spell hotbar, game thread only */
        void SetSpellHotbarAutoAdd(bool on);
        void SetSpellHotbarAutoAddInitial(bool on);
        int GetMouseCommand(bool isMiddle);
        void SetMouseCommand(int newValue, bool isMiddle);
        void SetEngraveQuickText(string newValue);
        void SetEngraveQuickStyle(int newValue);

        string GetEventPathForGHSound(int ghsound);
        float GetVolumeForGHSound(int ghsound);

        void SetExitHack(int newValue);
        void ExitGnhThread(exit_hack_types used_exit_hack_code);
        void TerminateGnollHack(exit_hack_types used_exit_hack_code);
        IntPtr GetCommandFunctionPointer(int cmd);
        void UpdateGameMusic();

        /* Key bindings; false when the native library lacks the key binding exports */
        bool KeyBindingsEngineSupport { get; }
        /* Any thread; null when unsupported */
        string GetKeyBindingCatalog();
        /* Game thread only; null for no command or when unsupported */
        string GetBoundCommandName(int key);
        /* Game thread only; true when buf, at least 24 bytes long, received the key input state */
        bool GetKeyInputState(byte[] buf);
    }
}
