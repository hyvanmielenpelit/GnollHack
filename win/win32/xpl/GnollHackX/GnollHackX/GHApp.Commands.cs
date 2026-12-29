using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
#endif

namespace GnollHackX
{
    /* Commands and their input: the key-to-command map, the shortcut and command buttons, their descriptions and
       defaults, and the controller command pickers built from them; the key binding catalog, keymap.gnh, macros.gnh, and
       the running game's command table and key input state */
    public static partial class GHApp
    {
        private static KeyMap[] _tempKeyMapArray = new KeyMap[256];

        private static KeyMap[] _keyMapArray = new KeyMap[256];

        private static KeyMap[] KeyMapArray { get { return Interlocked.CompareExchange(ref _keyMapArray, null, null); } set { Interlocked.Exchange(ref _keyMapArray, value); } }

        /* True when the native library has the key binding exports */
        public static bool KeyBindingsEngineSupport
        {
            get
            {
                IGnollHackService gnollHackService = GnollHackService;
                return gnollHackService != null && gnollHackService.KeyBindingsEngineSupport;
            }
        }

        /* ---------- Key bindings: the catalog, keymap.gnh and the running game's tables ---------- */

        private static GHKeyBindingCatalog _keyBindingCatalog = null;
        private static int _keyBindingCatalogFailed = 0;

        /* The engine's key binding catalog, parsed on first use; any thread; null when the native library lacks the
           key binding exports or the catalog cannot be read */
        public static GHKeyBindingCatalog KeyBindingCatalog
        {
            get
            {
                GHKeyBindingCatalog catalog = Interlocked.CompareExchange(ref _keyBindingCatalog, null, null);
                if (catalog != null || Interlocked.CompareExchange(ref _keyBindingCatalogFailed, 0, 0) != 0)
                    return catalog;

                IGnollHackService gnollHackService = GnollHackService;
                if (gnollHackService == null || !gnollHackService.KeyBindingsEngineSupport)
                    return null;

                string error = null;
                try
                {
                    string text = gnollHackService.GetKeyBindingCatalog();
                    if (text != null && GHKeyBindingCatalog.TryParse(text, out catalog, out error))
                    {
                        Interlocked.CompareExchange(ref _keyBindingCatalog, catalog, null);
                        return Interlocked.CompareExchange(ref _keyBindingCatalog, null, null);
                    }
                    if (text == null)
                        error = "The native library returned no key binding catalog.";
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                Interlocked.Exchange(ref _keyBindingCatalogFailed, 1);
                MaybeWriteGHLog("KeyBindingCatalog: " + error);
                return null;
            }
        }

        /* The files of the key bindings in the GnollHack data directory */
        public static string OptionsFilePath
        {
            get { return Path.Combine(GHPath, GHKeyBindingFile.OptionsFileName); }
        }

        public static string KeyBindingsFilePath
        {
            get { return Path.Combine(GHPath, GHKeyBindingFile.KeyBindingsFileName); }
        }

        public static string KeymapFilePath
        {
            get { return Path.Combine(GHPath, GHKeyBindingFile.KeymapFileName); }
        }

        public static string MacrosFilePath
        {
            get { return Path.Combine(GHPath, GHKeyBindingFile.MacrosFileName); }
        }

        /* The folder of the custom key binding templates */
        public static string KeyBindingTemplatesDirectoryPath
        {
            get { return Path.Combine(GHPath, GHConstants.KeyBindingTemplatesDirectory); }
        }

        private static readonly object _keyMapLock = new object();
        private static bool _keyMapLoaded = false; /* under _keyMapLock */
        private static bool _macrosLoaded = false; /* under _keyMapLock */

        /* Raised on the main thread after ApplyKeyMap has put a new frontend key map in use, or ApplyMacros new macros */
        public static event Action KeyBindingsChanged;

        /* Loads keymap.gnh into GHKeyMapResolver.Current and macros.gnh into GHMacroSet.Current, each unless it is loaded
           already or ApplyKeyMap or ApplyMacros has set it; any thread */
        public static void EnsureKeyMapLoaded()
        {
            lock (_keyMapLock)
            {
                if (!_macrosLoaded)
                {
                    _macrosLoaded = true;
                    LoadMacros();
                }
                if (_keyMapLoaded)
                    return;
                _keyMapLoaded = true;
                try
                {
                    GHKeymapFileReadResult result = GHKeyBindingFile.ReadKeymapFile(KeymapFilePath);
                    if (result.Diagnostics != null)
                    {
                        foreach (string diagnostic in result.Diagnostics)
                            MaybeWriteGHLog(GHKeyBindingFile.KeymapFileName + ": " + diagnostic);
                    }
                    GHKeyMapResolver.Current = GHKeyMapResolver.Create(result.Entries);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("EnsureKeyMapLoaded: " + ex.Message);
                }
                Interlocked.Exchange(ref _gameMenuKeyDisplayText, null);
            }
        }

        /* Under _keyMapLock; a file that cannot be read leaves the built-in macros */
        private static void LoadMacros()
        {
            try
            {
                GHMacrosFileReadResult result = GHKeyBindingFile.ReadMacrosFile(MacrosFilePath);
                foreach (string diagnostic in result.Diagnostics)
                    MaybeWriteGHLog(GHKeyBindingFile.MacrosFileName + ": " + diagnostic);
                GHMacroSet.Current = result.Macros;
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadMacros: " + ex.Message);
            }
        }

        /* Puts a frontend key map in use, refreshes the game page's shortcut labels and raises KeyBindingsChanged, both
           on the main thread; any thread */
        public static void ApplyKeyMap(GHKeyMapResolver map)
        {
            lock (_keyMapLock)
            {
                _keyMapLoaded = true;
                GHKeyMapResolver.Current = map;
                Interlocked.Exchange(ref _gameMenuKeyDisplayText, null);
            }
            NotifyKeyBindingsChanged();
        }

        /* Puts macros in use, refreshes the game page's shortcut labels and raises KeyBindingsChanged, both on the main
           thread; any thread. A macro that runs keeps the steps it started with. */
        public static void ApplyMacros(GHMacroSet macros)
        {
            lock (_keyMapLock)
            {
                _macrosLoaded = true;
                GHMacroSet.Current = macros;
            }
            NotifyKeyBindingsChanged();
        }

        private static void NotifyKeyBindingsChanged()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    CurrentGamePage?.RefreshKeyBindingShortcutLabels();
                    Action handler = KeyBindingsChanged;
                    if (handler != null)
                        handler();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
            });
        }

        private static string _gameMenuKeyDisplayText = null;

        /* The key that opens the game menu, as the screen writes it ("F10"): the first keymap.gnh entry that does,
           else a built-in default that still does; "" when no key does */
        public static string GameMenuKeyDisplayText
        {
            get
            {
                string text = Interlocked.CompareExchange(ref _gameMenuKeyDisplayText, null, null);
                if (text == null)
                {
                    text = FindGameMenuKeyDisplayText();
                    Interlocked.Exchange(ref _gameMenuKeyDisplayText, text);
                }
                return text;
            }
        }

        private static string FindGameMenuKeyDisplayText()
        {
            GHKeyMapResolver map = GHKeyMapResolver.Current;
            bool engineSupport = KeyBindingsEngineSupport;
            if (engineSupport)
            {
                foreach (GHKeyMapEntry e in map.Entries)
                {
                    if (e.Target.Kind == GHKeyTargetKind.Gui && e.Target.Gui == GHGuiAction.GameMenu && OpensGameMenu(map, e.Key, true))
                        return GHKeyBindingCommandText.KeyDisplayText(e.Key, IsMacOS);
                }
            }

            GHKeyIdentity f10 = GHKeyIdentity.FromNamed(GHNamedKey.F10, GHKeyModifiers.None, GHPhysicalKey.None);
            if (OpensGameMenu(map, f10, engineSupport))
                return GHKeyBindingCommandText.KeyDisplayText(f10, IsMacOS);
            foreach (GHKeyIdentity id in GHKeyMapDefaults.GetDefaultKeys())
            {
                if (OpensGameMenu(map, id, engineSupport))
                    return GHKeyBindingCommandText.KeyDisplayText(id, IsMacOS);
            }
            return "";
        }

        private static bool OpensGameMenu(GHKeyMapResolver map, GHKeyIdentity id, bool engineSupport)
        {
            GHGuiAction action;
            bool drop;
            return map.IsHandledOnUiThread(id, engineSupport, out action, out drop) && !drop && action == GHGuiAction.GameMenu;
        }

        /* What the game thread knows of the running game's key bindings; replaced as a whole */
        private sealed class GHLiveKeyBindings
        {
            public readonly WeakReference<GHGame> Game;
            public readonly GHLiveCommandTable Table;
            public readonly GHKeyBindingsEngineState State;
            public readonly GHEngineBindings RunningEngineBindings;
            public readonly int[] SpecialKeys; /* the effective Cmd.spkeys[] the game started with, by NHKF; null without a catalog */

            public GHLiveKeyBindings(GHGame game, GHLiveCommandTable table, GHKeyBindingsEngineState state, GHEngineBindings runningEngineBindings, int[] specialKeys)
            {
                Game = new WeakReference<GHGame>(game);
                Table = table;
                State = state;
                RunningEngineBindings = runningEngineBindings;
                SpecialKeys = specialKeys;
            }

            public bool BelongsTo(GHGame game)
            {
                GHGame g;
                return game != null && Game.TryGetTarget(out g) && ReferenceEquals(g, game);
            }
        }

        private static GHLiveKeyBindings _liveKeyBindings = null;

        private static GHLiveKeyBindings LiveKeyBindings
        {
            get { return Interlocked.CompareExchange(ref _liveKeyBindings, null, null); }
            set { Interlocked.Exchange(ref _liveKeyBindings, value); }
        }

        /* The running game's, or null when no game is running */
        private static GHLiveKeyBindings CurrentLiveKeyBindings
        {
            get
            {
                GHLiveKeyBindings live = LiveKeyBindings;
                return live != null && live.BelongsTo(CurrentGHGame) ? live : null;
            }
        }

        /* The running game's command table; null when no game is running or the native library lacks the key
           binding exports */
        public static GHLiveCommandTable LiveCommandTable
        {
            get
            {
                GHLiveKeyBindings live = CurrentLiveKeyBindings;
                return live != null ? live.Table : null;
            }
        }

        /* The running game's movement scheme, raw key input state and Cmd.serialno, as the game thread last read them;
           null when no game is running or the native library lacks the key binding exports */
        public static GHKeyBindingsEngineState KeyBindingsEngineState
        {
            get
            {
                GHLiveKeyBindings live = CurrentLiveKeyBindings;
                return live != null ? live.State : null;
            }
        }

        /* A copy of keybindings.gnh as the running game loaded it; null when no game is running */
        public static GHEngineBindings RunningEngineBindings
        {
            get
            {
                GHLiveKeyBindings live = CurrentLiveKeyBindings;
                return live != null && live.RunningEngineBindings != null ? live.RunningEngineBindings.Clone() : null;
            }
        }

        /* The command the running game binds to a byte; null for none or when no game is running */
        public static string GetLiveCommandName(int b)
        {
            GHLiveCommandTable table = LiveCommandTable;
            return table != null ? table.GetCommandName(b) : null;
        }

        /* The byte a command runs from while playing in the running game (bytes the scheme owns, Vi-keys count digits
           and play special key bytes skipped; a printable one preferred); 0 when it has none or no game is running */
        public static int GetCommandByte(string commandName)
        {
            GHLiveCommandTable table = LiveCommandTable;
            return table != null ? table.GetUsableCommandByte(commandName) : 0;
        }

        /* Game thread, on GUI_CMD_REPORT_COMMANDS 0: a game is starting, and the previous game's tables no longer apply */
        public static void ResetLiveKeyBindings()
        {
            LiveKeyBindings = null;
            EnsureKeyMapLoaded();
        }

        /* Game thread, on GUI_CMD_REPORT_COMMANDS 1: reads the command table and the key input state, the options file
           and keybindings.gnh the game started with, and publishes them */
        public static void ReadLiveKeyBindings(GHGame game)
        {
            EnsureKeyMapLoaded();
            IGnollHackService gnollHackService = GnollHackService;
            if (game == null || gnollHackService == null || !gnollHackService.KeyBindingsEngineSupport)
            {
                LiveKeyBindings = null;
                return;
            }

            try
            {
                GHKeyBindingCatalog catalog = KeyBindingCatalog;
                byte[] state24 = new byte[GHKeyBindingsEngineState.StateLength];
                if (!gnollHackService.GetKeyInputState(state24))
                    state24 = null;
                string[] names = ReadBoundCommandNames(gnollHackService);
                GHMovementScheme scheme = GHMovementScheme.FromInputState(state24);

                GHOptionsFileBindings optionsFile = GHOptionsFileBindings.Empty;
                GHEngineBindings engine = new GHEngineBindings();
                try
                {
                    optionsFile = GHKeyBindingFile.ReadOptionsFileBindings(OptionsFilePath, catalog);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("ReadLiveKeyBindings: " + GHKeyBindingFile.OptionsFileName + ": " + ex.Message);
                }
                try
                {
                    engine = GHKeyBindingFile.ReadKeyBindingsFile(KeyBindingsFilePath, catalog).Bindings;
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("ReadLiveKeyBindings: " + GHKeyBindingFile.KeyBindingsFileName + ": " + ex.Message);
                }

                /* rest_on_space is an engine option the frontend does not read; the live table shows its effect */
                bool restOnSpace = string.Equals(names[' '], "wait", StringComparison.Ordinal);
                int[] specialKeys = null;
                if (catalog != null)
                {
                    GHEngineKeyTable predicted = GHKeyBindingResolver.BuildTable(catalog, GHKeyBindingResolver.GuiScheme(DefaultVIKeys),
                        optionsFile, restOnSpace, engine, scheme);
                    specialKeys = predicted.GetSpecialKeys();
                    CheckPredictedEngineTable(predicted, names, optionsFile, scheme);
                }

                GHKeyBindingsEngineState state = state24 != null ? new GHKeyBindingsEngineState(state24) : null;
                GHMovementScheme tableScheme = scheme ?? GHKeyBindingResolver.EffectiveScheme(null, optionsFile, DefaultVIKeys);
                GHLiveCommandTable table = new GHLiveCommandTable(names, catalog, tableScheme, specialKeys, state != null ? state.SerialNumber : 0);
                LiveKeyBindings = new GHLiveKeyBindings(game, table, state, engine, specialKeys);
            }
            catch (Exception ex)
            {
                LiveKeyBindings = null;
                MaybeWriteGHLog("ReadLiveKeyBindings: " + ex.Message);
            }
        }

        /* Game thread: notes a key input state just read for the game; when Cmd.serialno has changed (an O change of
           number_pad), re-reads the command table and publishes the new state. Does nothing for another game's or no
           tables. */
        public static void NoteKeyInputState(GHGame game, byte[] state24)
        {
            GHLiveKeyBindings live = LiveKeyBindings;
            if (live == null || !live.BelongsTo(game) || state24 == null || state24.Length < GHKeyBindingsEngineState.StateLength)
                return;
            int serial = GHKeyBindingsEngineState.SerialNumberOf(state24);
            if (live.State != null && live.State.SerialNumber == serial)
                return;

            IGnollHackService gnollHackService = GnollHackService;
            if (gnollHackService == null)
                return;
            try
            {
                GHKeyBindingsEngineState state = new GHKeyBindingsEngineState(state24);
                string[] names = ReadBoundCommandNames(gnollHackService);
                GHLiveCommandTable table = new GHLiveCommandTable(names, live.Table != null ? live.Table.Catalog : KeyBindingCatalog,
                    state.Scheme, live.SpecialKeys, serial);
                LiveKeyBindings = new GHLiveKeyBindings(game, table, state, live.RunningEngineBindings, live.SpecialKeys);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("NoteKeyInputState: " + ex.Message);
            }
        }

        /* Game thread: whether the game has published tables that a changed key input state would update */
        public static bool HasLiveKeyBindings(GHGame game)
        {
            GHLiveKeyBindings live = LiveKeyBindings;
            return live != null && live.BelongsTo(game);
        }

        /* The lookups the key map resolver uses for the game; null when the game has no tables */
        public static IGHKeyResolveLookups GetKeyResolveLookups(GHGame game)
        {
            GHLiveKeyBindings live = LiveKeyBindings;
            return live != null && live.BelongsTo(game) ? live.Table : null;
        }

        private static string[] ReadBoundCommandNames(IGnollHackService gnollHackService)
        {
            string[] names = new string[256];
            int key;
            for (key = 1; key < 256; key++)
                names[key] = gnollHackService.GetBoundCommandName(key);
            return names;
        }

        /* Game thread, once per game start: compares the engine table predicted from the catalog, the scheme, the
           options file and keybindings.gnh with the running game's, and the predicted scheme with the engine's. Debug
           output lists the mismatches; any mismatch also writes one log line and adds one Sentry breadcrumb. Never
           throws. */
        private static void CheckPredictedEngineTable(GHEngineKeyTable predicted, string[] names, GHOptionsFileBindings optionsFile, GHMovementScheme liveScheme)
        {
            try
            {
                string firstCommandMismatch = null;
                string schemeMismatch = null;
                int mismatches = 0;
                int b;
                for (b = 1; b < 256; b++)
                {
                    string expected = predicted.GetCommand(b);
                    if (!string.Equals(expected, names[b], StringComparison.Ordinal))
                    {
                        mismatches++;
                        string text = "byte " + b + ": predicted " + (expected ?? "(none)") + ", engine " + (names[b] ?? "(none)");
                        if (firstCommandMismatch == null)
                            firstCommandMismatch = text;
                        if (mismatches <= 20)
                            Debug.WriteLine("Key bindings self-check: " + text);
                    }
                }
                if (mismatches > 20)
                    Debug.WriteLine("Key bindings self-check: " + mismatches + " command mismatches in all");

                GHMovementScheme expectedScheme = GHKeyBindingResolver.EffectiveScheme(null, optionsFile, DefaultVIKeys);
                if (liveScheme == null)
                {
                    schemeMismatch = "no key input state from the engine";
                }
                else if (!GHKeyBindingResolver.SameScheme(expectedScheme, liveScheme))
                {
                    schemeMismatch = "predicted scheme num_pad " + expectedScheme.NumPad + " mode " + expectedScheme.NumPadMode
                        + ", engine num_pad " + liveScheme.NumPad + " mode " + liveScheme.NumPadMode;
                }
                else
                {
                    int i;
                    for (i = 0; i < 10 && schemeMismatch == null; i++)
                    {
                        if (expectedScheme.GetDirchar(i) != liveScheme.GetDirchar(i))
                            schemeMismatch = "dirchars[" + i + "] predicted " + expectedScheme.GetDirchar(i) + ", engine " + liveScheme.GetDirchar(i);
                    }
                    for (i = 0; i < 8 && schemeMismatch == null; i++)
                    {
                        if (expectedScheme.GetAlphadirchar(i) != liveScheme.GetAlphadirchar(i))
                            schemeMismatch = "alphadirchars[" + i + "] predicted " + expectedScheme.GetAlphadirchar(i) + ", engine " + liveScheme.GetAlphadirchar(i);
                    }
                }
                if (schemeMismatch != null)
                    Debug.WriteLine("Key bindings self-check: " + schemeMismatch);

                if (mismatches == 0 && schemeMismatch == null)
                    return;
                string summary = "Key bindings self-check: " + mismatches + " command mismatches"
                    + (firstCommandMismatch != null ? ", first " + firstCommandMismatch : "")
                    + (schemeMismatch != null ? "; " + schemeMismatch : "");
                MaybeWriteGHLog(summary, true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("Key bindings self-check: " + ex.Message);
            }
        }

        public static int MapCommand(int c)
        {
            if (c <= 0 || c >= 256)
                return c;

            GHLiveKeyBindings live = CurrentLiveKeyBindings;
            int specialKey = GHKeyBindingCatalog.ButtonSpecialKeyByte(c, live != null ? live.SpecialKeys : null);
            if (specialKey > 0)
                return specialKey;

            KeyMap[] arr = KeyMapArray;
            if (arr[c].MappedCommand == 0)
                return c;
            else
                return arr[c].MappedCommand;
        }

        public static void ReadCommands(int customKeyBindingsRead)
        {
            IGnollHackService gnollHackService = GnollHackService;
            if (gnollHackService != null)
            {
                if (customKeyBindingsRead == 0)
                {
                    /* Set function pointers, initialize mapped command */
                    for (int i = 1; i < 256; i++)
                    {
                        IntPtr ptr = gnollHackService.GetCommandFunctionPointer(i);
                        _tempKeyMapArray[i].FunctionPointer = ptr;
                        _tempKeyMapArray[i].MappedCommand = 0;
                    }
                }
                else
                {
                    for (int i = 1; i < 256; i++)
                    {
                        bool wasFound = false;
                        IntPtr origPtr = _tempKeyMapArray[i].FunctionPointer; /* We need to look for this original one */
                        if (origPtr != IntPtr.Zero)
                        {
                            /* Find the corresponding function pointer, and set mapped command to i */
                            for (int j = 1; j < 256; j++)
                            {
                                IntPtr curPtr = gnollHackService.GetCommandFunctionPointer(j);
                                if (curPtr != IntPtr.Zero && curPtr == origPtr
                                    && (_tempKeyMapArray[i].MappedCommand == 0
                                        || i == j
                                        || ((j >= 32 && j < 128) && !(_tempKeyMapArray[i].MappedCommand >= 32 && _tempKeyMapArray[i].MappedCommand < 128))
                                        ))
                                {
                                    _tempKeyMapArray[i].MappedCommand = j;
                                    wasFound = true;
                                    //break;
                                }
                            }
                        }
                        /* This is a new command not present earlier, so we map it to where it is, if that key is free */
                        /* Since these are not used by the GUI in buttons (GUI uses only the ones present in the original bindings so that the commands in fact work), this does not do much anything */
                        if (!wasFound && origPtr == IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    /* These are old commands that are not found in new bindings; we map them where they are if there is no other mapped command overriding them */
                    /* This obviously does not cause the old command to executed but at least does something when the key is pressed */
                    for (int i = 1; i < 256; i++)
                    {
                        if (_tempKeyMapArray[i].MappedCommand == 0 && _tempKeyMapArray[i].FunctionPointer != IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    _tempKeyMapArray = Interlocked.Exchange(ref _keyMapArray, _tempKeyMapArray);
                }
            }
        }

        public static List<SelectableShortcutButton> GetSimpleShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetSimpleBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetSimpleBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetFullBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static readonly List<SelectableShortcutButton> SelectableShortcutButtons = new List<SelectableShortcutButton>()
        {
            new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png"),
            new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png"),
            new SelectableShortcutButton("Cast Quick Spell", "Cast Quick", (char)26, false, true, 0, AppResourceName + ".Assets.UI.quickcast.png"),
            new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png"),
            new SelectableShortcutButton("Drink Potion", "Drink", 'q', false, false, 0, AppResourceName + ".Assets.UI.quaff.png"),
            new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png"),
            new SelectableShortcutButton("Drop Item Types", "Drop Types", 'D', false, false, 0, AppResourceName + ".Assets.UI.droptypes.png"),
            new SelectableShortcutButton("Eat", "Eat", 'e', false, false, 0, AppResourceName + ".Assets.UI.eat.png"),
            new SelectableShortcutButton("Engrave", "Engrave", 'E', false, false, 0, AppResourceName + ".Assets.UI.engrave.png"),
            new SelectableShortcutButton("Engrave Quick", "Engrave!", 'E', false, true, 0, AppResourceName + ".Assets.UI.engravequick.png"),
            new SelectableShortcutButton("Examine Item", "Examine", 'x', false, true, 0, AppResourceName + ".Assets.UI.examine.png"),
            new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png"),
            new SelectableShortcutButton("Force Fight", "Fight", 'F', false, false, 0, AppResourceName + ".Assets.UI.fight.png"),
            new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png"),
            new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png"),
            new SelectableShortcutButton("Look Far", "Look Far", '\'', false, false, 0, AppResourceName + ".Assets.UI.lookfar.png"),
            new SelectableShortcutButton("Loot", "Loot", 'l', false, true, 0, AppResourceName + ".Assets.UI.loot.png"),
            new SelectableShortcutButton("Monster Ability", "Monster", 'M', false, true, 0, AppResourceName + ".Assets.UI.monster.png"),
            new SelectableShortcutButton("Pick-axe", "Pick-axe", 'X', false, true, 0, AppResourceName + ".Assets.UI.pickaxe.png"),
            new SelectableShortcutButton("Polearm", "Polearm", 'P', false, true, 0, AppResourceName + ".Assets.UI.polearm.png"),
            new SelectableShortcutButton("Pray", "Pray", 'p', false, true, 0, AppResourceName + ".Assets.UI.pray.png"),
            new SelectableShortcutButton("Read", "Read", 'r', false, false, 0, AppResourceName + ".Assets.UI.read.png"),
            new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png"),
            new SelectableShortcutButton("Rest", "Rest", '\0', false, false, -103, AppResourceName + ".Assets.UI.rest.png"),
            new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png"),
            new SelectableShortcutButton("Search 20 Times", "Search 20", '\0', false, false, -102, AppResourceName + ".Assets.UI.search20.png"),
            new SelectableShortcutButton("Set Quick Spell", "Quick Spell", (char)4, false, true, 0, AppResourceName + ".Assets.UI.quickset.png"),
            new SelectableShortcutButton("Spell Effects", "Effects", 'Z', false, true, 0, AppResourceName + ".Assets.UI.effects.png"),
            new SelectableShortcutButton("Swap Handedness", "Handedness", 'h', false, true, 0, AppResourceName + ".Assets.UI.handedness.png"),
            new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png"),
            new SelectableShortcutButton("Teleport", "Teleport", 't', true, false, 0, AppResourceName + ".Assets.UI.teleport.png"),
            new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png"),
            new SelectableShortcutButton("Travel", "Travel", '_', false, false, 0, AppResourceName + ".Assets.UI.travel.png"),
            new SelectableShortcutButton("Two-Weapon Fighting", "2-Weapon", 'x', true, false, 0, AppResourceName + ".Assets.UI.twoweap.png"),
            new SelectableShortcutButton("Untrap", "Untrap", 'u', false, true, 0, AppResourceName + ".Assets.UI.untrap.png"),
            new SelectableShortcutButton("Unwield Weapon", "Unwield", '\0', false, false, GHUtils.Meta(5), AppResourceName + ".Assets.UI.unwield.png"),
            new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png"),
            new SelectableShortcutButton("Wield Weapon", "Wield", 'w', false, false, 0, AppResourceName + ".Assets.UI.wield.png"),
            new SelectableShortcutButton("Yell for Companions", "Yell", 'y', false, true, 0, AppResourceName + ".Assets.UI.yell.png"),
            new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png"),
            new SelectableShortcutButton("Zap Quick Wand", "Zap Quick", (char)27, false, true, 0, AppResourceName + ".Assets.UI.zapquick.png"),
        };

        /* What a command does, in a radial's hub: keyed by the unmapped GHCommand of the shortcut buttons and the More
           list; wizard-mode commands, Back to Game and Count have none */
        private static readonly Dictionary<int, string> _commandDescriptions = new Dictionary<int, string>()
        {
            { '#', "Type the name of any command" },
            { '%', "Choose several items and drop them" },
            { '.', "Wait for one turn, doing nothing" },
            { '<', "Climb up the stairs or ladder here" },
            { '>', "Go down the stairs or ladder here" },
            { '?', "Read help on the game and its commands" },
            { '@', "Turn automatic pickup on or off" },
            { '\'', "Point at a map symbol and see what it is" },
            { '/', "Point at something and see what it is" },
            { ':', "See what is on the floor here" },
            { '\\', "List the item types you have identified" },
            { '_', "Travel to a place you choose on the map" },
            { '}', "Describe your character" },
            { '+', "List your spells and their details" },
            { 'C', "Talk to or interact with someone nearby" },
            { 'D', "Drop all items of the types you choose" },
            { 'E', "Write in the dust or engrave on the floor" },
            { 'F', "Attack in a direction, even if nothing is seen" },
            { 'P', "Put on a ring, an amulet or another accessory" },
            { 'Q', "Choose the ammunition that Fire uses" },
            { 'R', "Remove a ring, an amulet or another accessory" },
            { 'S', "View your skills and advance them" },
            { 'T', "Take off one piece of armor" },
            { 'W', "Wear a piece of armor" },
            { 'X', "Prepare a spell from material components" },
            { 'Z', "Choose a spell from your spell list and cast it" },
            { 'a', "Use a tool or another item" },
            { 'c', "Close a door" },
            { 'e', "Eat something" },
            { 'f', "Shoot or throw what is in your quiver" },
            { 'i', "Show your inventory" },
            { 'o', "Open a door" },
            { 'p', "Pay your shopping bill" },
            { 'q', "Drink a potion or from a fountain" },
            { 'r', "Read a scroll or a spellbook" },
            { 's', "Search around you for traps and secret doors" },
            { 't', "Choose an item and throw it" },
            { 'w', "Wield a weapon or another item" },
            { 'x', "Swap your wielded and alternate weapons" },
            { 'z', "Choose a wand and zap it" },
            { -102, "Search around you 20 times" },
            { -103, "Rest until healed or something happens" },
            { GHUtils.Ctrl('a'), "Do your previous command again" },
            { GHUtils.Ctrl('d'), "Kick something in a direction" },
            { GHUtils.Ctrl('g'), "Dig down through the floor" },
            { GHUtils.Ctrl('o'), "Show a summary of the explored dungeon" },
            { GHUtils.Ctrl('s'), "Sit down" },
            { GHUtils.Ctrl('t'), "Teleport, if you can" },
            { GHUtils.Ctrl('x'), "Fight with a weapon in each hand, or stop" },
            { GHUtils.Meta(2), "Show your attributes" },
            { GHUtils.Meta(3), "List the challenges you have kept" },
            { GHUtils.Meta(4), "Choose the spell that Cast Quick casts" },
            { GHUtils.Meta(5), "Stop wielding your weapon" },
            { GHUtils.Meta(15), "Choose item types to stash automatically" },
            { GHUtils.Meta(27), "Zap your quick wand without choosing it" },
            { GHUtils.Meta('B'), "Break something" },
            { GHUtils.Meta('E'), "Engrave your preset text on the floor" },
            { GHUtils.Meta('I'), "Light or snuff out something" },
            { GHUtils.Meta('M'), "Use a monster ability of your current form" },
            { GHUtils.Meta('N'), "Name a monster or an item" },
            { GHUtils.Meta('P'), "Strike from a distance with a polearm or lance" },
            { GHUtils.Meta('R'), "Mount or dismount a saddled steed" },
            { GHUtils.Meta('T'), "Empty a container onto the floor" },
            { GHUtils.Meta('X'), "Dig with a pick-axe or another digging tool" },
            { GHUtils.Meta('Z'), "Pause, resume or end spell effects" },
            { GHUtils.Meta('c'), "List additional actions" },
            { GHUtils.Meta('d'), "Dip an item into something" },
            { GHUtils.Meta('e'), "Wipe off your face" },
            { GHUtils.Meta('f'), "Force open the lock of a box" },
            { GHUtils.Meta('g'), "List the monsters that are genocided" },
            { GHUtils.Meta('h'), "Swap which hand holds your weapon" },
            { GHUtils.Meta('i'), "Invoke an item's special powers" },
            { GHUtils.Meta('j'), "Jump to another place" },
            { GHUtils.Meta('k'), "List the monsters you have killed" },
            { GHUtils.Meta('l'), "Loot a box on the floor" },
            { GHUtils.Meta('o'), "Offer a sacrifice to the gods" },
            { GHUtils.Meta('p'), "Pray to the gods for help" },
            { GHUtils.Meta('r'), "Rub a lamp or a stone" },
            { GHUtils.Meta('t'), "Take off several pieces of armor" },
            { GHUtils.Meta('u'), "Disarm a trap or free something from one" },
            { GHUtils.Meta('w'), "Wear several pieces of armor" },
            { GHUtils.Meta('x'), "Examine an item closely" },
            { GHUtils.Meta('y'), "Call your companions to you" },
            { GHUtils.Meta('z'), "View your spells" },
        };

        /* A command's description, or null; Cast Quick names the game's quick spell */
        public static string GetCommandDescription(int ghCommand, GHGame game)
        {
            if (ghCommand == GHUtils.Meta(26))
            {
                string name = game?.QuickCastSpellName;
                return name != null ? "Cast your quick spell, " + name + ", without opening the spell list"
                    : "Cast your quick spell; set one with Quick Spell";
            }
            string description;
            return _commandDescriptions.TryGetValue(ghCommand, out description) ? description : null;
        }

        private static readonly SelectableShortcutButton _defInventory = new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png");
        private static readonly SelectableShortcutButton _defSearch = new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png");
        private static readonly SelectableShortcutButton _defSwap = new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png");
        private static readonly SelectableShortcutButton _defKick = new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png");
        private static readonly SelectableShortcutButton _defCast = new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png");
        private static readonly SelectableShortcutButton _defRepeat = new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png");

        private static readonly SelectableShortcutButton _defApply = new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png");
        private static readonly SelectableShortcutButton _defChat = new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png");
        private static readonly SelectableShortcutButton _defDrop = new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png");
        private static readonly SelectableShortcutButton _defFire = new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png");
        private static readonly SelectableShortcutButton _defThrow = new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png");
        private static readonly SelectableShortcutButton _defWait = new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png");
        private static readonly SelectableShortcutButton _defZap = new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png");

        public static SelectableShortcutButton DefaultShortcutButton(int row, int column, bool issimple)
        {
            if (issimple)
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defSwap;
                    case 3:
                        return _defKick;
                    case 4:
                        return _defCast;
                    case 5:
                        return _defRepeat;
                }
            }
            else
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defWait;
                    case 3:
                        return _defDrop;
                    case 4:
                        return _defChat;
                    case 5:
                        return _defKick;
                    case 6:
                        return _defRepeat;
                    case 7:
                        return _defSwap;
                    case 8:
                        return _defFire;
                    case 9:
                        return _defThrow;
                    case 10:
                        return _defCast;
                    case 11:
                        return _defZap;
                    case 12:
                        return _defApply;
                }
            }
        }

        public static int SelectableShortcutButtonIndexInList(int cmd, int defcmd)
        {
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == cmd)
                    return i;
            }
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == defcmd)
                    return i;
            }
            return -1;
        }

        /* The grip picker's items: None (GHCommand 0), then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadGripCommandItems = CreateGamepadGripCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadGripCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(SelectableShortcutButtons.Count + 1);
            items.Add(new SelectableShortcutButton("None", "None", '\0', false, false, 0, null));
            items.AddRange(SelectableShortcutButtons);
            return items;
        }

        /* The index of cmd in GamepadGripCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadGripCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }

        /* By Role in a trigger picker; ResolveGamepadCommand replaces it before anything runs */
        public const int GamepadByRoleCommand = -106;

        /* The trigger pickers' items: None, By Role, then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadTriggerCommandItems = CreateGamepadTriggerCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadTriggerCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(GamepadGripCommandItems);
            items.Insert(1, new SelectableShortcutButton("By Role", "By Role", '\0', false, false, GamepadByRoleCommand, AppResourceName + ".Assets.UI.you.png"));
            return items;
        }

        /* The index of cmd in GamepadTriggerCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadTriggerCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }
    }

    public struct KeyMap
    {
        public int MappedCommand;
        public IntPtr FunctionPointer;
    }

    /* The engine's key input state (LibGetKeyInputState): byte 0 the read flags, byte 1 the scheme flags, bytes 2-11
       Cmd.dirchars, 12-19 the first eight of Cmd.alphadirchars, 20-23 Cmd.serialno little-endian. Immutable. */
    public sealed class GHKeyBindingsEngineState
    {
        public const int StateLength = 24;

        private readonly byte[] _state;

        public GHMovementScheme Scheme { get; }
        public int SerialNumber { get; }

        public GHKeyBindingsEngineState(byte[] state24)
        {
            if (state24 == null || state24.Length < StateLength)
                throw new ArgumentException("The key input state must be " + StateLength + " bytes long.", nameof(state24));
            _state = new byte[StateLength];
            Array.Copy(state24, _state, StateLength);
            Scheme = GHMovementScheme.FromInputState(_state);
            SerialNumber = SerialNumberOf(_state);
        }

        /* A copy of the 24 bytes */
        public byte[] GetRawState()
        {
            return (byte[])_state.Clone();
        }

        /* Cmd.serialno of a key input state; 0 for a missing or short state */
        public static int SerialNumberOf(byte[] state24)
        {
            if (state24 == null || state24.Length < StateLength)
                return 0;
            return state24[20] | (state24[21] << 8) | (state24[22] << 16) | (state24[23] << 24);
        }
    }

    /* The running game's Cmd.commands[] by command name (LibGetBoundCommandName), with the scheme and the play special
       key bytes that decide which of a command's bytes it runs from while playing. Immutable. */
    public sealed class GHLiveCommandTable : IGHKeyResolveLookups
    {
        private readonly string[] _names;
        private readonly ICollection<int> _playSpecialKeyBytes;
        private readonly ICollection<int> _clickAndTravelBytes;

        public GHKeyBindingCatalog Catalog { get; }
        public GHMovementScheme Scheme { get; }
        public int SerialNumber { get; }

        /* names: 256 entries by byte, null for none; specialKeys: Cmd.spkeys[] by NHKF, or null when unknown */
        public GHLiveCommandTable(string[] names, GHKeyBindingCatalog catalog, GHMovementScheme scheme, int[] specialKeys, int serialNumber)
        {
            _names = new string[256];
            if (names != null)
                Array.Copy(names, _names, Math.Min(names.Length, 256));
            Catalog = catalog;
            Scheme = scheme;
            SerialNumber = serialNumber;
            _playSpecialKeyBytes = catalog != null && specialKeys != null ? catalog.PlaySpecialKeyBytes(specialKeys, scheme) : new HashSet<int>();
            _clickAndTravelBytes = catalog != null ? catalog.ClickAndTravelKeyBytes() : new HashSet<int>();
        }

        /* The command bound to a byte; null for none */
        public string GetCommandName(int b)
        {
            return b > 0 && b <= 255 ? _names[b] : null;
        }

        /* The bytes bound to a command, ascending */
        public List<int> BytesOf(string commandName)
        {
            List<int> result = new List<int>();
            if (string.IsNullOrEmpty(commandName))
                return result;
            int b;
            for (b = 1; b <= 255; b++)
            {
                if (string.Equals(_names[b], commandName, StringComparison.Ordinal))
                    result.Add(b);
            }
            return result;
        }

        /* Whether the byte is a play special key's byte in the scheme, which the engine takes before the command table */
        public bool IsPlaySpecialKeyByte(int b)
        {
            return _playSpecialKeyBytes.Contains(b);
        }

        public int GetUsableCommandByte(string commandName)
        {
            return GHMovementSchemes.ChooseUsableByte(BytesOf(commandName), Scheme, _playSpecialKeyBytes);
        }

        public int GetSpecialKeyNhkf(string specialKeyName)
        {
            return Catalog != null ? Catalog.GetSpecialKeyNhkf(specialKeyName) : -1;
        }

        public bool IsClickOrTravelByte(int b)
        {
            return _clickAndTravelBytes.Contains(b);
        }
    }
}
