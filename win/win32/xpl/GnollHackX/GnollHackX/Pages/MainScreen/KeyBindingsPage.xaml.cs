using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using SkiaSharp;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using Microsoft.Maui.Layouts;
using Picker = Microsoft.Maui.Controls.Picker;
using Entry = Microsoft.Maui.Controls.Entry;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;
using SkiaSharp.Views.Forms;
using GnollHackX.Controls;
using GnollHackX.Pages.Game;
using Picker = Xamarin.Forms.Picker;
using Entry = Xamarin.Forms.Entry;

namespace GnollHackX.Pages.MainScreen
#endif
{
    /* The Key Bindings screen: a drawn keyboard of the selected layout with the action of every key on a modifier layer
       in a context, a searchable list of the actions with their keys, and the edits of GHKeyBindingEditor. Edits are
       saved when the screen is left and when the app goes to the background; nothing is written when nothing changed.
       Keys: Escape cancels a capture, then closes the popup, then the search dropdown, then saves and closes the
       screen; Ctrl+Z and Ctrl+Y undo and redo outside text boxes; the arrows move the focus on the drawn keyboard and
       Enter opens its action picker; in the action picker, Up and Down move the selection and Enter assigns it. With a
       controller, B closes the search dropdown, else saves and closes; rebinding itself needs a keyboard. */
    public partial class KeyBindingsPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage,
        IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IPhysicalKeyListeningPage, ISavesOnAppExit
    {
        public const string LayoutPreferenceKey = "KeyBindingsKeyboardLayout";
        public const string SizePreferenceKey = "KeyBindingsKeyboardSize";
        public const string LearnedLayoutPreferencePrefix = "KeyBindingsLearnedLayout_";
        /* The id of the custom template the bindings were last loaded from; empty for none */
        public const string ActiveTemplatePreferenceKey = "KeyBindingsActiveTemplate";
        public const string AutoLayoutId = "auto";
        private const int ToastMilliseconds = 8000;
        /* Between the actions panel's width and its rows' width: the 1 DIP outline on each side, the list body's 12 DIP
           padding on each side and a 12 DIP allowance for the scroll bar */
        private const double ActionListChrome = 2.0 + 24.0 + 12.0;
        /* The rows are told of a new row width this long after it is set, once for a series of changes */
        private const uint ContentFadeMilliseconds = 150;
        private const int ContentFadeFallbackMilliseconds = 600;
        private const int ContentFadeFrameDelayMilliseconds = 16;
        /* The page's content shows when the background has painted, or this long after the page appears */
        private const int MainGridFallbackMilliseconds = 600;
        /* A page smaller than this in either direction is minimized or in a transition, and is not laid out */
        private const double MinLayoutSide = 200.0;
        /* Built keyboard layouts kept for earlier sizes, layers and contexts */
        private const int MaxCachedLayouts = 8;
        /* The combo box's text padding, the slack after the text, and the smallest picker width */
        private const double PickerTextPadding = 12.0;
        private const double PickerTextSlack = 4.0;
        private const double PickerMinWidth = 150.0;
        private const double ContentMargin = 24.0;
        private const double CommandButtonHeight = 36.0;
        private const double FooterButtonHeight = 44.0;
        private const double DoneButtonMinWidth = 160.0;
        private const double FooterButtonFontSize = 15.0;      /* Reset's and Close's font in KeyBindingsPage.xaml, at 100% */
        private const double MinCanvasHeight = 120.0;
        /* Between the title and the pickers when they share a row, in addition to the command bar's column spacing */
        private const double TitleInRowGap = 8.0;
        /* Under the title when it has a row of its own */
        private const double TitleRowBottomMargin = 12.0;
        /* Above the command buttons when they have a row of their own */
        private const double CommandBarRowGap = 8.0;
        /* Width left free when deciding whether the title fits in the pickers' row */
        private const double TitleFitAllowance = 8.0;
        /* The inspector line's row when the buttons are under it */
        private const double InspectorLineHeight = 28.0;
        private const double InspectorPadding = 10.0;
        private const double InspectorTitleFontSize = 15.0;
        private const double InspectorFontSize = 14.0;
        private const double DisabledButtonOpacity = 0.5;
        private const double ToastMaxWidth = 720.0;
        private const double ToastMinWidth = 200.0;
        /* The popups' widths: the action picker, the Presets popup, the Save Preset and Duplicate Preset popups, the
           Unsaved Changes popup and the macro popups are wide, the others small; at least PopupMinWidth and at most the
           page's width less 20 DIP. Under PopupStackedFooterWidth the image buttons of the action picker, the Presets
           popup and the Save Preset and Duplicate Preset popups get a row of their own, and under PickerShortTitleWidth
           the action picker's title is shortened. */
        private const double PopupWideWidth = 640.0;
        private const double PopupSmallWidth = 480.0;
        private const double PopupMinWidth = 280.0;
        private const double PopupStackedFooterWidth = 500.0;
        private const double PickerShortTitleWidth = 420.0;
        /* Between the popup's width and the action picker's rows' width: the panel's 1 DIP outline on each side, the
           body's 14 DIP padding on each side, the list card's outline and a 12 DIP allowance for the scroll bar */
        private const double PickerListChrome = 2.0 + 28.0 + 2.0 + 12.0;
        /* The messages of the Presets popup and of the name popups while the name is valid */
        private const string TemplatesText = "Apply a preset to use its key bindings. Built-in presets cannot be "
            + "changed; save your changes as a preset of your own.";
        private const string PresetSaveText = "Save your current key bindings as a new preset.";
        private const string PresetDuplicateText = "Name the copy. It becomes your active preset.";
        /* Added to PresetDuplicateText while the bindings differ from the active preset */
        private const string PresetDuplicateReplacesText = " It replaces your unsaved changes; Undo brings them back.";
        private const string RenameTemplateText = "Type a new name for the preset.";
        /* Between the popup body's width and a preset card's content: the card's 1 DIP outline and 12 DIP padding on
           each side */
        private const double TemplateCardSideChrome = 2.0 + 24.0;
        /* A preset card of the player's own has five buttons: Apply, Duplicate, Rename, Share and Delete */
        private const int UserTemplateCardButtons = 5;
        /* GHSpecialKey names only A and Z of the letters */
        private const GHSpecialKey SpecialKeyY = GHSpecialKey.A + ('Y' - 'A');

        /* Two spaces, a bullet and two spaces, between the parts of the inspector line */
        private static readonly string InspectorSeparator = "  " + ((char)0x2022).ToString() + "  ";
        /* The inspector buttons' glyphs: a pencil, a plus, a cross and an anticlockwise arrow */
        private static readonly string ChangeGlyph = ((char)0x270E).ToString();
        private static readonly string AddGlyph = "+";
        private static readonly string ClearGlyph = ((char)0x2715).ToString();
        private static readonly string RestoreGlyph = ((char)0x21BA).ToString();
        /* A middle dot with a space on each side, between the parts of a popup's caption */
        private static readonly string CaptionSeparator = " " + ((char)0x00B7).ToString() + " ";

        /* The inner line of the frame's straight band lies FrameBandInnerEdge bitmap pixels from the window edge */
        private const double FrameBandInnerEdge = 31.0;

        /* The layer segments in order; AltGr is hidden when the layout has no AltGr characters */
        private static readonly GHKeyboardLayer[] LayerOrder =
        {
            GHKeyboardLayer.None, GHKeyboardLayer.Shift, GHKeyboardLayer.Ctrl, GHKeyboardLayer.CtrlShift, GHKeyboardLayer.Alt, GHKeyboardLayer.AltShift,
            GHKeyboardLayer.AltGr,
        };

        /* Collapsed categories of the action list, kept while the app runs */
        private static readonly HashSet<GHKeyBindingCategory> _collapsedCategories = new HashSet<GHKeyBindingCategory>();

        private enum ActionFilter
        {
            All = 0,
            Changed,
            NoKey,
        }

        private enum PopupMode
        {
            None = 0,
            ActionPicker,
            KeyCode,
            Capture,
            Templates,
            PresetSave,
            PresetDuplicate,
            TemplateRename,
            UnsavedChanges,
            Macros,
            MacroEdit,
            /* The action picker for a macro's step */
            MacroStep,
        }

        /* Where the Save Preset popup was opened from: the command row, the Presets popup or the Unsaved Changes
           popup */
        private enum PresetSaveOrigin
        {
            Page = 0,
            Presets,
            ClosePrompt,
        }

        private readonly GamePage _gamePage;
        private readonly GHKeyBindingCatalog _catalog;
        private GHKeyBindingEditor _editor;
        private readonly bool _isMac;
        /* Opened while a controller was in use: editing waits for the first key from a real keyboard */
        private bool _openedWithController;
        private GHKeyboardView _keyboardView = new GHKeyboardView();
        private readonly List<GHKeyboardLayout> _layoutChoices = new List<GHKeyboardLayout>();
        /* The actions list's collection; SyncActionList fills it from _shownItems */
        private readonly KeyBindingsItemCollection _items = new KeyBindingsItemCollection();
        /* The actions the current search, filter and collapsed categories show */
        private readonly List<KeyBindingsListItem> _shownItems = new List<KeyBindingsListItem>();
        /* The action that Show scrolls the list to once the list has a size; null when none */
        private KeyBindingsListItem _pendingScrollItem;
        private readonly List<KeyBindingsListItem> _allItems = new List<KeyBindingsListItem>();
        /* What the rows of the actions panel's list report to and take their width from */
        private readonly RowHost _listRowHost;
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private GHKeyboardLayout _detectedLayout;
        private GHKeyboardLayout _layout;
        private GHKeyboardLayoutOverrides _overrides;
        private string _layoutChoiceId = AutoLayoutId;
        private int _layoutChoiceIndex = 0;
        private GHKeyboardSize _size = GHKeyboardSize.Full;
        private GHKeyboardGeometry _geometry;
        private GHKeyboardViewLayout _viewLayout;
        /* Built layouts, the most recently used last */
        private readonly List<CachedViewLayout> _layoutCache = new List<CachedViewLayout>();
        /* Changes whenever the bindings or the keyboard layout the key texts come from change */
        private int _labelVersion = 0;
        private GHKeyBindingResolver _labelResolver;
        private GHKeyboardLayout _labelLayout;
        private Dictionary<GHPhysicalKey, GHKeyCapState> _states = new Dictionary<GHPhysicalKey, GHKeyCapState>();
        /* The layer and context _states were built for */
        private GHKeyboardLayer _statesLayer = GHKeyboardLayer.None;
        private GHKeyContextKind _statesContext = GHKeyContextKind.Play;
        /* Filled anew for every paint; painting is on the UI thread */
        private readonly HashSet<GHPhysicalKey> _highlightedKeys = new HashSet<GHPhysicalKey>();
        private readonly HashSet<GHPhysicalKey> _pressedModifierKeys = new HashSet<GHPhysicalKey>();
        private GHKeyBindingResolver _defaultResolver;
        private bool _defaultResolverViKeys;

        private GHKeyContextKind _context = GHKeyContextKind.Play;
        private GHKeyboardLayer _latchedLayer = GHKeyboardLayer.None;
        private GHKeyboardLayer _shownLayer = GHKeyboardLayer.None;
        private GHPhysicalKey _focusKey = GHPhysicalKey.None;
        private GHPhysicalKey _hoverKey = GHPhysicalKey.None;
        private GHPhysicalKey _selectedKey = GHPhysicalKey.None;
        private GHPhysicalKey _pressedKey = GHPhysicalKey.None;
        private long _pressedTouchId = -1;
        private KeyBindingsListItem _selectedItem;
        /* What the Modifier segments' marks were last computed for */
        private KeyBindingsListItem _marksItem;
        private GHKeyContextKind _marksContext = GHKeyContextKind.Play;
        private GHKeyBindingResolver _marksResolver;
        private GHKeyboardGeometry _marksGeometry;
        private GHKeyboardLayout _marksLayout;
        /* The text of the inspector's key cap */
        private Label _inspectorKeyLabel;
        private ActionFilter _filter = ActionFilter.All;
        private bool _titleInRow = false;
        /* Whether the active template's line under the title was shown when the command bar was last arranged */
        private bool _titleSubtitleShown = false;
        private bool _updatingPickers = false;
        private bool _closing = false;
        /* The app is exiting: the page saves once and closes without asking */
        private bool _closingForAppExit = false;
        private bool _popping = false;
        /* The footer buttons' widths where the page has room for both */
        private double _resetButtonWidth = 0;
        private double _doneButtonWidth = 0;
        private double _pageWidth = 0;
        private double _contentSide = 0;
        private Label _emptyLabel;
        private View _emptyView;
        private bool _loadApplied = false;
        private bool _columnSettled = false;
        private bool _contentShown = false;
        private double _pageHeight = 0;
        /* The load's result waits for the gate, which opens a frame after the page's content first shows */
        private LoadResult _loadResult;
        private bool _loadReady = false;
        private bool _loadGateOpen = false;
        private bool _mainShown = false;
        private bool _backgroundPainted = false;
        /* A layout pass has run for a page of at least MinLayoutSide in both directions */
        private bool _firstLayoutPassRun = false;
        /* One layout pass serves any number of size events and runs after the layout they come from; what it last laid
           out for */
        private bool _layoutPassQueued = false;
        private bool _columnLayoutDirty = false;
        private double _passContentWidth = -1;
        private double _passContentHeight = -1;
        /* While the window is inactive or the app suspended, modifier changes are ignored and the keyboard is not
           repainted; activation resyncs the layer and repaints once */
        private bool _windowActive = true;
        private bool _keyboardResyncPending = false;
        private bool _keyboardRepaintPending = false;
        private bool _modifiersRefreshQueued = false;
        private bool _keyboardPaintFailureReported = false;

        /* Entries the files' readers could not use: shown first among the notes, and the next write of each such file
           keeps the file as it was beside it */
        private string _droppedEntriesNote = null;
        private bool _keyBindingsNeedsBackup = false;
        private bool _keymapNeedsBackup = false;
        private bool _macrosNeedsBackup = false;

        private PopupMode _popupMode = PopupMode.None;
        private GHKeyIdentity _popupKey;
        private GHKeyContextKind _popupContext;
        /* The text of the popup header's key cap */
        private Label _popupKeyLabel;
        /* The action rows the action picker lists, in order */
        private List<KeyBindingsListItem> _pickerCandidates = new List<KeyBindingsListItem>();
        /* The action picker's rows: copies of the page's rows valid in the popup's context, under their headers, and
           the listed ones */
        private readonly List<KeyBindingsListItem> _pickerAllItems = new List<KeyBindingsListItem>();
        private readonly KeyBindingsItemCollection _pickerItems = new KeyBindingsItemCollection();
        private KeyBindingsListItem _pickerSelected;
        /* The popup key's binding when the picker opened */
        private GHKeyBindingDisplay _pickerDisplay;
        /* True from the moment an opening has filled the picker until the popup closes */
        private bool _pickerReady = false;
        /* The action picker's views, built when it first opens */
        private RowHost _pickerRowHost;
        private CollectionView _pickerView;
        private View _pickerCurrentBar;
        private Label _pickerCurrentName;
        /* The current card's second line: the description, cut at its end, and the default, never cut */
        private Grid _pickerCurrentDetail;
        private Label _pickerCurrentDescription;
        private Label _pickerCurrentDefault;
        private KeyBindingsListItem _captureItem;
        private GHKeyIdentity _capturedKey;
        private GHPhysicalKey _capturePhysicalKey = GHPhysicalKey.None;
        private bool _templateShiftMovesFar = true;
        /* The Apply button of the card with the Shift moves far option, whether that template is active, and the
           option it is active with */
        private GHFlatButton _optionApplyButton;
        private bool _optionApplyExact;
        private bool _optionActiveShiftMovesFar;
        /* The active system template's bindings as last built, and the active id, layout and options-file model they
           were built for */
        private GHKeyBindingSnapshot _systemSnapshot;
        private string _systemSnapshotId;
        private GHKeyboardLayout _systemSnapshotLayout;
        private GHOptionsFileBindings _systemSnapshotOptionsFile;
        /* The text the line under the title was last given */
        private string _templateSubtitleText;
        /* The custom templates' folder; null when its path is not known */
        private readonly GHKeyBindingUserTemplateStore _templateStore;
        /* The custom templates as last listed, and whether that listing failed */
        private List<GHKeyBindingUserTemplate> _userTemplates = new List<GHKeyBindingUserTemplate>();
        private bool _userTemplatesReadFailed = false;
        /* The active custom template as last read for the line under the title, and the id it was read for; null when
           none was found or read */
        private GHKeyBindingUserTemplate _activeTemplate;
        private string _activeTemplateReadId;
        /* The custom templates were listed successfully at least once */
        private bool _userTemplatesListed = false;
        /* The template the Rename Template popup renames */
        private string _renameTemplateId;
        /* A custom template is being shared or templates imported; another share or import does nothing meanwhile */
        private bool _templateFileOperationBusy = false;
        /* Where the Save Preset popup was opened from, which decides where Cancel and Back go and what Save does after
           it has written the preset */
        private PresetSaveOrigin _presetSaveOrigin = PresetSaveOrigin.Page;
        /* What the Duplicate Preset popup copies: a system template, with the Shift moves far choice its card had at the
           click, or a custom template; the other one is null */
        private GHKeyBindingTemplate _duplicateSystem;
        private GHKeyBindingUserTemplate _duplicateUser;
        private bool _duplicateShiftMovesFar = true;
        /* The preset, macro and step cards' buttons are under their text, for the popup's width they were built for */
        private bool _templateButtonsBelow = false;

        private int _toastSerial = 0;
        private GHKeyIdentity _toastSwapA;
        private GHKeyIdentity _toastSwapB;
        private GHKeyContextKind _toastSwapContext;

        /* openerWidth and openerHeight are the size of the page that opens this one, the best estimate of this page's
           size before its first layout; 0 when not known */
        public KeyBindingsPage(GamePage gamePage, double openerWidth, double openerHeight)
        {
            InitializeComponent();
#if WINDOWS
            /* A modal page with a background color keeps the page under it in the window, so a transparent page
               shows Settings, with the same background and frame, until its own background has painted */
            BackgroundColor = GHColors.Transparent;
#endif
            bkgView.FirstPaint += BkgView_FirstPaint;
            SKImage liftedParchment = GHApp.DarkMode ? null : KeyBindingsStyle.LiftedParchment;
            if (liftedParchment != null)
            {
                bkgView.CustomBackgroundBitmap = liftedParchment;
                bkgView.BackgroundBitmap = BackgroundBitmaps.Custom;
            }
            _gamePage = gamePage;
            _isMac = GHApp.IsMacOS || GHApp.IsiOS;
            _openedWithController = GHGamepadService.IsActive;
            _catalog = GHApp.KeyBindingCatalog;
            try
            {
                _templateStore = new GHKeyBindingUserTemplateStore(GHApp.KeyBindingTemplatesDirectoryPath, _catalog);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: the custom templates' folder: " + ex.Message);
            }

            BuildChrome();
            ApplyDarkMode();
            ContentGrid.Opacity = 0;
            KeyboardCanvas.MousePointer += KeyboardCanvas_MousePointer;
            _listRowHost = new RowHost(this, false, GHKeyBindingsPageLayout.SidePanelWidth - ActionListChrome);
            ActionsView.ItemTemplate = CreateListTemplate(_listRowHost);
            ActionsView.ItemsSource = _items;
            AttachActionsListRelayout();

            InitializeLayouts();
            InitializeSelectors();
            InitializeGamepadNavigation();
            ApplyInitialLayout(openerWidth, openerHeight);

            /* Editing waits for the files to be read; Close before that saves nothing, since there is no editor */
            SetEditingAvailable(false);
            StartLoading();
        }

        /* ---------- Loading ---------- */

        /* What the editor is built from: the app and engine state is read here, on the UI thread */
        private sealed class LoadInputs
        {
            public GHKeyBindingCatalog Catalog;
            public bool Mac;
            public string OptionsFilePath;
            public string KeyBindingsFilePath;
            public string KeymapFilePath;
            public string MacrosFilePath;
            public GHKeyBindingsEngineState EngineState;
            public bool RestOnSpace;
            public bool DefaultViKeys;
            /* Empty for none */
            public string ActiveTemplateId;
            /* Null when the custom templates' folder is not known */
            public GHKeyBindingUserTemplateStore TemplateStore;
            public GHEngineBindings RunningEngineBindings;
            public GHKeyBindingPlatform Platform;
            public bool GamepadBridgeActive;
            public bool Steam;
            /* What the keyboard's first states are built for */
            public GHKeyboardGeometry Geometry;
            public GHKeyboardLayer Layer;
            public GHKeyContextKind Context;
            public GHKeyboardLayout Layout;
        }

        /* Built on the worker and not changed after it is handed to the UI thread */
        private sealed class LoadResult
        {
            public GHKeyBindingEditor Editor;
            /* The active custom template as read; ActiveTemplateMissing when its folder has no such template */
            public GHKeyBindingUserTemplate ActiveTemplate;
            public bool ActiveTemplateMissing;
            public List<KeyBindingsListItem> Items;
            public GHKeyBindingResolver DefaultResolver;
            public bool DefaultViKeys;
            public Dictionary<GHPhysicalKey, GHKeyCapState> States;
            public GHKeyboardGeometry StatesGeometry;
            public GHKeyboardLayer StatesLayer;
            public GHKeyContextKind StatesContext;
            public GHKeyboardLayout StatesLayout;
            /* The file that could not be read, when the editor was not built for that reason */
            public string UnreadableFileName;
            /* The entries of each file the reader could not use; the next save leaves them out */
            public int KeyBindingsDropped;
            public int KeymapDropped;
            public int MacrosDropped;
        }

        /* Reads the binding files and builds the editor, the action rows with their keys and the keyboard's first states
           on a worker thread; the result is applied on the UI thread once the gate opens, unless the page is closing
           by then */
        private void StartLoading()
        {
            if (_catalog == null)
            {
                CompleteLoad(null);
                return;
            }
            LoadInputs inputs = GatherLoadInputs();
            Task.Run(() =>
            {
                LoadResult result = null;
                try
                {
                    result = Load(inputs);
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        CompleteLoad(result);
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            });
        }

        private void CompleteLoad(LoadResult result)
        {
            _loadResult = result;
            _loadReady = true;
            TryApplyLoad();
        }

        /* The load is applied once it is ready and the gate is open, never in the tick that first shows the page */
        private void TryApplyLoad()
        {
            if (!_loadReady || !_loadGateOpen || _loadApplied)
                return;
            LoadResult result = _loadResult;
            _loadResult = null;
            try
            {
                ApplyLoad(result);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                _loadApplied = true;
                ShowContent();
            }
        }

        private void BkgView_FirstPaint(object sender, EventArgs e)
        {
            _backgroundPainted = true;
            TryShowMainGrid();
        }

        private void TryShowMainGrid()
        {
            if (_backgroundPainted && _firstLayoutPassRun)
                ShowMainGrid();
        }

        /* The title, the frame's content and the footer show once the background has painted and the first layout
           pass has run, or at the fallback; the load's gate opens a frame later */
        private void ShowMainGrid()
        {
            if (_mainShown)
                return;
            _mainShown = true;
            MainGrid.Opacity = 1.0;
            OpenLoadGateLater();
        }

        private async void OpenLoadGateLater()
        {
            try
            {
                await Task.Delay(ContentFadeFrameDelayMilliseconds);
                _loadGateOpen = true;
                TryApplyLoad();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async void ShowMainGridLater()
        {
            try
            {
                await Task.Delay(MainGridFallbackMilliseconds);
                ShowMainGrid();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MainGrid.Opacity = 1.0;
            }
        }

        private LoadInputs GatherLoadInputs()
        {
            LoadInputs inputs = new LoadInputs();
            inputs.Catalog = _catalog;
            inputs.Mac = _isMac;
            inputs.OptionsFilePath = GHApp.OptionsFilePath;
            inputs.KeyBindingsFilePath = GHApp.KeyBindingsFilePath;
            inputs.KeymapFilePath = GHApp.KeymapFilePath;
            inputs.MacrosFilePath = GHApp.MacrosFilePath;
            inputs.EngineState = GHApp.KeyBindingsEngineState;
            bool isRunningGame = inputs.EngineState != null;
            if (!isRunningGame && _gamePage != null)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: opened from a game that has published no key input state");
            inputs.RestOnSpace = isRunningGame && string.Equals(GHApp.GetLiveCommandName(' '), "wait", StringComparison.Ordinal);
            inputs.DefaultViKeys = Preferences.Get("DefaultVIKeys", false);
            inputs.ActiveTemplateId = Preferences.Get(ActiveTemplatePreferenceKey, "");
            inputs.TemplateStore = _templateStore;
            inputs.RunningEngineBindings = isRunningGame ? GHApp.RunningEngineBindings : null;
            inputs.Platform = CurrentPlatform();
            inputs.GamepadBridgeActive = GHGamepadKeyMap.BridgeActive;
            inputs.Steam = GHApp.IsSteam;
            inputs.Geometry = _geometry;
            inputs.Layer = EffectiveLayer();
            inputs.Context = _context;
            inputs.Layout = _layout;
            return inputs;
        }

        /* Worker thread: touches no UI and no app state other than the inputs. Fills the resolvers' locked key caches
           for every context, so the UI thread finds them filled. */
        private static LoadResult Load(LoadInputs inputs)
        {
            LoadResult result = new LoadResult();
            result.Editor = CreateEditor(inputs, result);
            if (result.Editor == null)
                return result;
            ReadActiveTemplate(inputs, result);
            result.Items = CreateActionItems(inputs.Catalog, result.Editor.Macros, inputs.Mac);

            GHKeyBindingResolver resolver = result.Editor.Resolver;
            GHKeyBindingResolver defaults = CreateDefaultResolver(resolver);
            result.DefaultResolver = defaults;
            result.DefaultViKeys = result.Editor.DefaultViKeys;
            GHKeyContextKind c;
            for (c = GHKeyContextKind.Play; c <= GHKeyContextKind.Direction; c++)
            {
                resolver.HasKeyboardKey(default(GHKeyTarget), c);
                defaults.HasKeyboardKey(default(GHKeyTarget), c);
            }
            GHEngineBindings engine = result.Editor.EngineBindings;
            foreach (KeyBindingsListItem item in result.Items)
            {
                if (!item.IsHeader)
                    item.UpdateKeys(resolver, defaults, engine, inputs.Mac);
            }

            if (inputs.Geometry != null)
            {
                result.States = GHKeyboardViewStates.BuildAll(inputs.Geometry, inputs.Layer, inputs.Context, inputs.Layout, resolver, inputs.Mac);
                result.StatesGeometry = inputs.Geometry;
                result.StatesLayer = inputs.Layer;
                result.StatesContext = inputs.Context;
                result.StatesLayout = inputs.Layout;
            }
            return result;
        }

        /* Worker thread: reads the editor's active custom template; a failed read leaves the result without it and
           forgets nothing. A system template's id is not read; one this version does not know counts as missing. */
        private static void ReadActiveTemplate(LoadInputs inputs, LoadResult result)
        {
            string id = result.Editor.ActiveTemplateId;
            if (string.IsNullOrEmpty(id))
                return;
            if (GHKeyBindingTemplates.IsSystemActiveId(id))
            {
                result.ActiveTemplateMissing = !IsKnownSystemActiveId(id);
                return;
            }
            if (inputs.TemplateStore == null)
                return;
            List<string> diagnostics = new List<string>();
            try
            {
                result.ActiveTemplate = inputs.TemplateStore.Find(id, diagnostics);
                result.ActiveTemplateMissing = result.ActiveTemplate == null;
            }
            catch (Exception ex)
            {
                result.ActiveTemplate = null;
                result.ActiveTemplateMissing = false;
                GHApp.MaybeWriteGHLog("KeyBindingsPage: reading the active custom template: " + ex.Message);
            }
            foreach (string diagnostic in diagnostics)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + diagnostic);
        }

        /* Assigns the load's results and refreshes the page from them; the resolvers and the rows' keys were computed
           on the worker */
        private void ApplyLoad(LoadResult result)
        {
            if (_closing)
                return;
            _editor = result != null ? result.Editor : null;
            if (_editor == null)
            {
                SetEditingAvailable(false);
                if (result != null && result.UnreadableFileName != null)
                    ShowNote(result.UnreadableFileName + " could not be read, so key bindings cannot be shown or changed now. Close this screen and open it again.");
                else
                    ShowNote("Key bindings cannot be changed with this version of the game library.");
                _loadApplied = true;
                TryShowContent();
                return;
            }

            _droppedEntriesNote = DroppedEntriesNote(result);
            _keyBindingsNeedsBackup = result.KeyBindingsDropped > 0;
            _keymapNeedsBackup = result.KeymapDropped > 0;
            _macrosNeedsBackup = result.MacrosDropped > 0;

            /* The states below were built with the names of the macros in use */
            bool macroNamesMatch = _editor.Macros.ContentEquals(GHKeyBindingCommandText.Macros);
            GHKeyBindingCommandText.Macros = _editor.Macros;
            _macroRowsSet = _editor.Macros;
            _openedSnapshot = _editor.CurrentSnapshot();

            if (_openedWithController)
            {
                SetEditingAvailable(false);
                ShowNote("A keyboard is needed to change key bindings." + (_droppedEntriesNote != null ? " " + _droppedEntriesNote : ""));
            }
            else
            {
                SetEditingAvailable(true);
                ShowLayoutNote();
            }

            _activeTemplate = result.ActiveTemplate;
            _activeTemplateReadId = _editor.ActiveTemplateId;
            if (result.ActiveTemplateMissing && _editor.ActiveTemplateId != null)
                _editor.ForgetTemplate(_editor.ActiveTemplateId);
            RefreshTemplateSubtitle();

            PendingBar.IsVisible = _editor.IsRunningGame;
            _allItems.Clear();
            if (result.Items != null)
                _allItems.AddRange(result.Items);
            _defaultResolver = result.DefaultResolver;
            _defaultResolverViKeys = result.DefaultViKeys;
            ActionsView.EmptyView = _emptyView;
            BuildLegend();

            UndoButton.IsEnabled = _editor.CanUndo;
            RedoButton.IsEnabled = _editor.CanRedo;
            RefreshMovementSelector();
            RefreshContextButtons();
            RefreshLayerButtons();
            RefreshBanner();
            GHKeyboardLayer layer = EffectiveLayer();
            if (result.States != null && macroNamesMatch
                && ReferenceEquals(result.StatesGeometry, _geometry) && result.StatesLayer == layer
                && result.StatesContext == _context && ReferenceEquals(result.StatesLayout, _layout))
            {
                _shownLayer = layer;
                RefreshLayerButtons();
                SetStates(result.States, layer, _context);
            }
            else
            {
                RebuildStates();
            }
            RebuildShownItems();
            RefreshDetails();
            _loadApplied = true;
            TryShowContent();
        }

        /* The content area fades in once the load is applied and the keyboard column has its final height, a frame
           later; ContentFadeFallbackMilliseconds after the page appears it fades in regardless */
        private void TryShowContent()
        {
            if (_loadApplied && _columnSettled)
                ShowContent();
        }

        private async void ShowContent()
        {
            try
            {
                if (_contentShown)
                    return;
                _contentShown = true;
                await Task.Delay(ContentFadeFrameDelayMilliseconds);
#if GNH_MAUI
                await ContentGrid.FadeToAsync(1.0, ContentFadeMilliseconds);
#else
                await ContentGrid.FadeTo(1.0, ContentFadeMilliseconds);
#endif
                ContentGrid.Opacity = 1.0;
#if DEBUG && GNH_MAUI
                AssertNoWin2DViews();
#endif
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ContentGrid.Opacity = 1.0;
            }
        }

#if DEBUG && GNH_MAUI
        /* Debug builds: the page has no BoxView and no Shape view, since on Windows each is a Win2D control. A Border's
           stroke shape is its logical child but no view of its own. */
        private void AssertNoWin2DViews()
        {
            List<string> found = new List<string>();
            FindWin2DViews(this, null, found);
            if (found.Count > 0)
                System.Diagnostics.Debug.Fail("KeyBindingsPage has Win2D views: " + string.Join(", ", found.ToArray()));
        }

        private static void FindWin2DViews(Microsoft.Maui.IVisualTreeElement element, Microsoft.Maui.IVisualTreeElement parent, List<string> found)
        {
            if (element == null)
                return;
            if (element is BoxView)
            {
                found.Add(element.GetType().Name);
            }
            else if (element is Microsoft.Maui.Controls.Shapes.Shape)
            {
                Border border = parent as Border;
                if (border == null || !ReferenceEquals(border.StrokeShape, element))
                    found.Add(element.GetType().Name);
            }
            foreach (Microsoft.Maui.IVisualTreeElement child in element.GetVisualChildren())
                FindWin2DViews(child, element, found);
        }
#endif

        private async void ShowContentLater()
        {
            try
            {
                await Task.Delay(ContentFadeFallbackMilliseconds);
                ShowContent();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ContentGrid.Opacity = 1.0;
            }
        }

        /* ---------- Setup ---------- */

        /* Null when a file cannot be read, with result.UnreadableFileName set: editing a guessed state would write it over
           the file at the next save */
        private static GHKeyBindingEditor CreateEditor(LoadInputs inputs, LoadResult result)
        {
            GHKeyBindingCatalog catalog = inputs.Catalog;
            GHKeyBindingFilesReadResult read = GHKeyBindingFile.ReadAll(inputs.OptionsFilePath, inputs.KeyBindingsFilePath,
                inputs.KeymapFilePath, inputs.MacrosFilePath, catalog);
            if (!read.Succeeded)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + read.FailedFileName + ": " + read.FailureMessage);
                result.UnreadableFileName = read.FailedFileName;
                return null;
            }
            LogReadDiagnostics(GHKeyBindingFile.KeyBindingsFileName, read.KeyBindings.Diagnostics);
            LogReadDiagnostics(GHKeyBindingFile.KeymapFileName, read.Keymap.Diagnostics);
            LogReadDiagnostics(GHKeyBindingFile.MacrosFileName, read.Macros.Diagnostics);
            /* A moved internal key loses nothing, so it is not a dropped entry */
            int keyBindingsDiagnostics = read.KeyBindings.Diagnostics != null ? read.KeyBindings.Diagnostics.Count : 0;
            int movedInternal = read.KeyBindings.MovedInternalCommands != null ? read.KeyBindings.MovedInternalCommands.Count : 0;
            result.KeyBindingsDropped = Math.Max(0, keyBindingsDiagnostics - movedInternal);
            result.KeymapDropped = read.Keymap.Diagnostics != null ? read.Keymap.Diagnostics.Count : 0;
            result.MacrosDropped = read.Macros.Diagnostics != null ? read.Macros.Diagnostics.Count : 0;
            GHOptionsFileBindings optionsFile = read.OptionsFile;
            GHEngineBindings engine = read.KeyBindings.Bindings;
            List<GHKeyMapEntry> entries = read.Keymap.Entries;

            GHKeyBindingsEngineState state = inputs.EngineState;
            bool isRunningGame = state != null;
            try
            {
                return new GHKeyBindingEditor(catalog, optionsFile, engine, entries, inputs.DefaultViKeys, inputs.RestOnSpace, isRunningGame,
                    isRunningGame ? state.Scheme : null, inputs.RunningEngineBindings, inputs.Platform,
                    inputs.GamepadBridgeActive, inputs.Steam,
                    GHKeyBindingEditor.ResolveStoredActiveTemplateId(inputs.ActiveTemplateId, inputs.DefaultViKeys, engine,
                        entries, optionsFile), read.KeyBindings.NeedsRewrite, read.Keymap.NeedsRewrite, read.Macros.Macros,
                    read.Macros.NeedsRewrite);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                return null;
            }
        }

        /* One sentence per file with entries the reader could not use; null when none */
        private static string DroppedEntriesNote(LoadResult result)
        {
            List<string> sentences = new List<string>();
            AddDroppedEntriesSentence(sentences, result.KeyBindingsDropped, GHKeyBindingFile.KeyBindingsFileName);
            AddDroppedEntriesSentence(sentences, result.KeymapDropped, GHKeyBindingFile.KeymapFileName);
            AddDroppedEntriesSentence(sentences, result.MacrosDropped, GHKeyBindingFile.MacrosFileName);
            return sentences.Count > 0 ? string.Join(" ", sentences.ToArray()) : null;
        }

        private static void AddDroppedEntriesSentence(List<string> sentences, int count, string fileName)
        {
            if (count <= 0)
                return;
            string start = count == 1 ? "1 entry in " + fileName + " could not be used and is removed"
                : count.ToString(CultureInfo.InvariantCulture) + " entries in " + fileName + " could not be used and are removed";
            sentences.Add(start + " when this screen closes. The file as it was is kept as " + fileName + GHKeyBindingFile.BackupSuffix + ".");
        }

        private static void LogReadDiagnostics(string fileName, List<string> diagnostics)
        {
            if (diagnostics == null)
                return;
            foreach (string diagnostic in diagnostics)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + fileName + ": " + diagnostic);
        }

        internal static GHKeyBindingPlatform CurrentPlatform()
        {
            if (GHApp.IsMacOS)
                return GHKeyBindingPlatform.MacOS;
            if (GHApp.IsiOS)
                return GHKeyBindingPlatform.iOS;
            if (GHApp.IsAndroid)
                return GHKeyBindingPlatform.Android;
            if (GHApp.IsLinux)
                return GHKeyBindingPlatform.Linux;
            return GHKeyBindingPlatform.Windows;
        }

        /* Frames the pickers, information bars, inspector, actions panel, search box and the popups' panel, and sizes
           the image buttons to their texts */
        private void BuildChrome()
        {
            bool dark = GHApp.DarkMode;
            Color outline = GHSegmentedControl.OutlineColor(dark);

            WrapPicker(LayoutPickerBox, LayoutPicker, dark);
            WrapPicker(SizePickerBox, SizePicker, dark);
            WrapPicker(MovementPickerBox, MovementPicker, dark);

            NoteBarIcon.Content = KeyBindingsStyle.CreateInfoIcon(dark);
            PendingBarIcon.Content = KeyBindingsStyle.CreateInfoIcon(dark);
            LegacyBannerIcon.Content = KeyBindingsStyle.CreateInfoIcon(dark);
            foreach (ContentView bar in new ContentView[] { NoteBar, PendingBar, LegacyBannerBar })
            {
                View inner = bar.Content;
                bar.Content = null;
                bar.Content = KeyBindingsStyle.CreateBox(inner, KeyBindingsStyle.InfoBarStroke(dark), KeyBindingsStyle.InfoBarFill(dark), 6,
                    new Thickness(12, 8, 12, 8));
            }

            View inspector = InspectorCard.Content;
            InspectorCard.Content = null;
            InspectorCard.Content = KeyBindingsStyle.CreateBox(inspector, outline, KeyBindingsStyle.PageCardFill(dark), 8,
                new Thickness(16, InspectorPadding, 16, InspectorPadding));
            _inspectorKeyLabel = new Label();
            InspectorKeyHost.Content = KeyBindingsStyle.CreateKeyCap(_inspectorKeyLabel, dark);

            View header = ActionHeaderBar.Content;
            ActionHeaderBar.Content = null;
            ActionHeaderBar.Content = KeyBindingsStyle.CreateHeaderBox(header, KeyBindingsStyle.CardHeaderFill(dark), 7, new Thickness(12, 8, 12, 8));
            View panel = ActionPanel.Content;
            ActionPanel.Content = null;
            ActionPanel.Content = KeyBindingsStyle.CreateBox(panel, outline, KeyBindingsStyle.ListPanelFill(dark), 8, new Thickness(0));

            View search = SearchBox.Content;
            SearchBox.Content = null;
            SearchBox.Content = KeyBindingsStyle.CreateBox(search, outline, KeyBindingsStyle.SearchFill(dark), 6, new Thickness(8, 0, 4, 0));
            FitSearchEntry(SearchEntry);
            TrackEntryFocus(SearchEntry, SearchBox);
            Color iconColor = GHSegmentedControl.BodyTextColor(dark);
            SearchGlyphHost.Content = KeyBindingsStyle.CreateMagnifierIcon(iconColor);
            SearchClearButton.Content = KeyBindingsStyle.CreateCrossIcon(iconColor);
            SearchClearButton.WidthRequest = GHApp.IsDesktop ? 32 : 44;
            SearchDropButton.Content = KeyBindingsStyle.CreateChevronIcon(true, iconColor);
            SearchDropButton.WidthRequest = GHApp.IsDesktop ? 32 : 44;
            SetButtonDescription(SearchDropButton, "Show the actions");
            UIUtils.SetViewCursorOnHandler(SearchDropButton, GameCursorType.Info);
            if (!GHApp.IsDesktop)
            {
                SearchGrid.HeightRequest = 44;
                SearchEntry.HeightRequest = 44;
            }

            /* The popups' panel, header bar and entry box; the entry box's magnifier is set by EnsurePickerViews */
            View popupContent = PopupPanel.Content;
            PopupPanel.Content = null;
            PopupPanel.Content = KeyBindingsStyle.CreateBox(popupContent, outline, KeyBindingsStyle.PopupFill(dark), 10,
                new Thickness(0));
            View popupHeader = PopupHeaderBar.Content;
            PopupHeaderBar.Content = null;
            PopupHeaderBar.Content = KeyBindingsStyle.CreateHeaderBox(popupHeader,
                KeyBindingsStyle.CardHeaderFill(dark), 9, new Thickness(14, 10, 8, 10));
            View popupEntry = PopupEntryBox.Content;
            PopupEntryBox.Content = null;
            PopupEntryBox.Content = KeyBindingsStyle.CreateBox(popupEntry, outline, KeyBindingsStyle.SearchFill(dark),
                6, new Thickness(8, 0, 4, 0));
            FitSearchEntry(PopupEntry);
            TrackEntryFocus(PopupEntry, PopupEntryBox);
            PopupEntryClearButton.Content = KeyBindingsStyle.CreateCrossIcon(iconColor);
            PopupEntryClearButton.WidthRequest = GHApp.IsDesktop ? 32 : 44;
            if (!GHApp.IsDesktop)
            {
                PopupEntryGrid.HeightRequest = 44;
                PopupEntry.HeightRequest = 44;
            }
            PopupCloseButton.Content = KeyBindingsStyle.CreateCrossIcon(iconColor);
            if (!GHApp.IsDesktop)
            {
                PopupCloseButton.WidthRequest = 44;
                PopupCloseButton.HeightRequest = 44;
            }
            SetButtonDescription(PopupCloseButton, "Close");
            UIUtils.SetViewCursorOnHandler(PopupCloseButton, GameCursorType.Info);
            _popupKeyLabel = new Label();
            PopupKeyCapHost.Content = KeyBindingsStyle.CreateKeyCap(_popupKeyLabel, dark);
#if GNH_MAUI
            /* The popups' fixed-height texts keep their size whatever the system's font size */
            foreach (Label label in new Label[] { PopupTitleLabel, PopupCaptionLabel, _popupKeyLabel, PickerStatusLabel,
                PickerCountLabel })
                label.FontAutoScalingEnabled = false;
#endif
            PickerClearButton.Glyph = ClearGlyph;
            SetButtonDescription(PickerClearButton, "Clear the key");
            SetButtonDescription(PickerCodeButton, "Send a key code...");
            SetButtonDescription(PopupBackButton, "Back to the presets");
            TemplateNewButton.Icon = GHButtonIcon.Save;
            SetButtonDescription(TemplateNewButton, "Save your key bindings as a preset...");
            TemplateImportButton.Icon = GHButtonIcon.Import;
            SetButtonDescription(TemplateImportButton, "Import key binding presets...");
            MacroNewButton.Icon = GHButtonIcon.Add;
            SetButtonDescription(MacroNewButton, "Make a new macro...");

            BuildEmptyView(dark);
            SetSelectorCaptionWidths();

            StyleImageButton(ResetButton, FooterButtonHeight, DoneButtonMinWidth, ResetButton.TextColor);
            StyleImageButton(DoneButton, FooterButtonHeight, DoneButtonMinWidth, GHColors.White);
            _resetButtonWidth = ResetButton.WidthRequest;
            _doneButtonWidth = DoneButton.WidthRequest;
            ToastUndoButton.DarkMode = true;
            ToastSwapButton.DarkMode = true;
            /* The toast is always dark */
            ToastCloseButton.Content = KeyBindingsStyle.CreateCrossIcon(GHColors.White);
            ToastCloseButton.WidthRequest = GHApp.IsDesktop ? 32 : 44;
            SetButtonDescription(ToastCloseButton, "Close");
            UIUtils.SetViewCursorOnHandler(ToastCloseButton, GameCursorType.Info);
            SetButtonDescription(TemplatesButton, "Presets...");
            SetButtonDescription(MacrosButton, "Make and change macros...");
            SetButtonDescription(PresetSaveButton, "Save your key bindings as a preset...");
#if GNH_MAUI
            TemplateSubtitleLabel.FontAutoScalingEnabled = false;
#endif
            SetButtonDescription(TemplateSubtitleLabel, "Presets...");
            TapGestureRecognizer subtitleTap = new TapGestureRecognizer();
            subtitleTap.Tapped += (s, e) =>
            {
                try
                {
                    if (IsInPagePopupOpen || MessagePopup.IsPopupOpen)
                        return;
                    AppUtils.PlayButtonClickedSound();
                    OpenTemplates();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
            TemplateSubtitleLabel.GestureRecognizers.Add(subtitleTap);
            UIUtils.SetViewCursorOnHandler(TemplateSubtitleLabel, GameCursorType.Info);
            SetButtonDescription(ChangeButton, "Change the key's action...");
            SetButtonDescription(AddKeyButton, "Add a key to the action...");
            SetButtonDescription(ClearButton, "Clear the key");
            SetButtonDescription(RestoreButton, "Restore the key's default");
            SetButtonDescription(ShowInActionsButton, "Show the action in the list");
            SetButtonDescription(ResetButton, "Delete your key bindings and close...");
            SetButtonDescription(DoneButton, "Save and close");

            ContextSegments.Items = new List<string>(ContextFullTexts);
            List<string> layers = new List<string>();
            foreach (GHKeyboardLayer layer in LayerOrder)
                layers.Add(GHKeyboardViewStates.LayerDisplayName(layer, _isMac));
            LayerSegments.Items = layers;
            FilterSegments.Items = new List<string> { "All", "Changed", "No key" };
            FilterSegments.SelectedIndex = 0;
            LayerHintLabel.Text = "Hold Shift, Ctrl or " + (_isMac ? "Option" : "Alt") + " to preview a modifier";
            LayerHintLineLabel.Text = LayerHintLabel.Text;

            HeaderLabel.SizeChanged += (s, e) => QueueLayoutPass(false);
            TitleStack.SizeChanged += (s, e) => QueueLayoutPass(false);
            TemplateSubtitleLabel.SizeChanged += (s, e) => QueueLayoutPass(false);
            CommandButtonsLayout.SizeChanged += (s, e) => QueueLayoutPass(false);
            ContentGrid.SizeChanged += (s, e) => QueueLayoutPass(false);
        }

        /* The longer description of a button with a short label, for screen readers and as a desktop tooltip */
        private static void SetButtonDescription(View button, string description)
        {
#if GNH_MAUI
            SemanticProperties.SetDescription(button, description);
            if (GHApp.IsDesktop)
                ToolTipProperties.SetText(button, description);
#else
            AutomationProperties.SetName(button, description);
#endif
        }

        /* The padding inside a picker's box */
        private static readonly Thickness PickerBoxPadding = new Thickness(8, 0, 2, 0);

        /* The chevron's strip at the right of a picker's box on touch platforms, and the picker's right margin */
        private const double PickerChevronStripWidth = 24.0;

        /* A picker in a rounded box with a chevron glyph at its right. On WinUI and Avalonia the chevron lies over the
           combo box's own glyph area and lets clicks through, and the native glyph is hidden; elsewhere the chevron
           sits in a transparent strip beside the picker, and a tap on the strip opens the picker. The picker's width
           is fixed from its items by FitPickerWidth. */
        private void WrapPicker(ContentView host, Picker picker, bool dark)
        {
            host.Content = null;
            Grid grid = new Grid();
            grid.Children.Add(picker);
            View chevron = KeyBindingsStyle.CreateChevronIcon(true, GHSegmentedControl.BodyTextColor(dark));
            chevron.HorizontalOptions = LayoutOptions.End;
            chevron.VerticalOptions = LayoutOptions.Center;
            View chevronView = chevron;
            if (GHApp.IsDesktop)
            {
                chevron.Margin = new Thickness(0, 0, 10, 0);
                chevron.InputTransparent = true;
                HideNativeDropDownGlyph(picker);
            }
            else
            {
                picker.Margin = new Thickness(0, 0, PickerChevronStripWidth, 0);
                chevron.Margin = new Thickness(0, 0, 8, 0);
                /* The glyph lets touches through, so the strip around it takes the tap */
                ContentView chevronHost = new ContentView();
                chevronHost.BackgroundColor = GHColors.Transparent;
                chevronHost.WidthRequest = PickerChevronStripWidth;
                chevronHost.HorizontalOptions = LayoutOptions.End;
                chevronHost.VerticalOptions = LayoutOptions.Fill;
                chevronHost.Content = chevron;
                chevronView = chevronHost;
                TapGestureRecognizer tap = new TapGestureRecognizer();
                tap.Tapped += (s, e) =>
                {
                    try
                    {
                        if (picker.IsEnabled)
                            picker.Focus();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                };
                chevronHost.GestureRecognizers.Add(tap);
            }
            grid.Children.Add(chevronView);
            View box = KeyBindingsStyle.CreateBox(grid, GHSegmentedControl.OutlineColor(dark), KeyBindingsStyle.FieldFill(dark), 6,
                PickerBoxPadding);
            box.HeightRequest = CommandButtonHeight;
            box.HorizontalOptions = LayoutOptions.Start;
            host.Content = box;
            RemoveNativeBorder(picker);
        }

        /* A picker is as wide as its widest item, measured with Skia, with the combo box's padding and glyph column, and
           at least PickerMinWidth; its box is the picker with the picker's margin, the box's padding and the outline.
           An explicit width keeps the picker from growing when it opens and shows its placeholder. Called after each
           ItemsSource assignment. */
        private static void FitPickerWidth(Picker picker, ContentView host)
        {
            double widest = 0;
            System.Collections.IList items = picker.ItemsSource;
            if (items != null)
            {
                foreach (object item in items)
                    widest = Math.Max(widest, MeasureTextWidth(item != null ? item.ToString() : "", GHApp.LatoRegular, picker.FontSize));
            }
            double width = Math.Max(Math.Ceiling(widest) + PickerTextPadding + PickerGlyphWidth() + PickerTextSlack, PickerMinWidth);
            if (Math.Abs(picker.WidthRequest - width) >= 0.5)
                picker.WidthRequest = width;
            View box = host.Content;
            if (box == null)
                return;
            double boxWidth = width + picker.Margin.Left + picker.Margin.Right + PickerBoxPadding.Left + PickerBoxPadding.Right + 2;
            if (Math.Abs(box.WidthRequest - boxWidth) >= 0.5)
                box.WidthRequest = boxWidth;
            box.HorizontalOptions = LayoutOptions.Start;
        }

        /* The combo box's drop-down glyph column: WinUI's, and the touch platforms' pickers get the same room; Avalonia's
           Fluent column is narrower */
        private static double PickerGlyphWidth()
        {
#if GNH_AVALONIA
            return 32.0;
#else
            return 38.0;
#endif
        }

        private static double MeasureTextWidth(string text, SKTypeface typeface, double fontSize)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            try
            {
                using (GHSkiaFontPaint paint = new GHSkiaFontPaint())
                {
                    paint.Typeface = typeface ?? SKTypeface.Default;
                    paint.TextSize = (float)fontSize;
                    return paint.MeasureText(text);
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: measuring a text: " + ex.Message);
                return fontSize * 0.6 * text.Length;
            }
        }

        /* Hides the combo box's own drop-down glyph, a template part named DropDownGlyph in the WinUI and Avalonia
           Fluent templates; when it is not found the native glyph stays under the drawn one */
        private static void HideNativeDropDownGlyph(Picker picker)
        {
#if WINDOWS
            picker.HandlerChanged += (s, e) =>
            {
                Microsoft.UI.Xaml.Controls.Control control = picker.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Control;
                if (control == null)
                    return;
                control.Loaded += (cs, ce) =>
                {
                    Microsoft.UI.Xaml.UIElement glyph = FindNamedDescendant(control, "DropDownGlyph");
                    if (glyph != null)
                        glyph.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
                };
            };
#elif GNH_AVALONIA
            picker.HandlerChanged += (s, e) =>
            {
                Avalonia.Controls.Primitives.TemplatedControl control = picker.Handler?.PlatformView as Avalonia.Controls.Primitives.TemplatedControl;
                if (control == null)
                    return;
                control.TemplateApplied += (cs, ce) =>
                {
                    Avalonia.Controls.Control glyph = ce.NameScope != null ? ce.NameScope.Find("DropDownGlyph") as Avalonia.Controls.Control : null;
                    if (glyph != null)
                        glyph.IsVisible = false;
                };
            };
#endif
        }

#if WINDOWS
        private static Microsoft.UI.Xaml.UIElement FindNamedDescendant(Microsoft.UI.Xaml.DependencyObject parent, string name)
        {
            int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
            int i;
            for (i = 0; i < count; i++)
            {
                Microsoft.UI.Xaml.DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
                Microsoft.UI.Xaml.FrameworkElement element = child as Microsoft.UI.Xaml.FrameworkElement;
                if (element != null && element.Name == name)
                    return element;
                Microsoft.UI.Xaml.UIElement found = FindNamedDescendant(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }
#endif

        /* CONTEXT and MODIFIER get the width of the wider caption, so both segmented controls start at the same x on one
           line or two. Measured with Skia, since the labels have no handlers yet. */
        private void SetSelectorCaptionWidths()
        {
            double width = Math.Max(CaptionWidth(ContextLabel), CaptionWidth(LayerLabel));
            ContextLabel.WidthRequest = width;
            LayerLabel.WidthRequest = width;
        }

        private static double CaptionWidth(Label label)
        {
            string text = label.Text ?? "";
            float width = 0f;
            try
            {
                using (GHSkiaFontPaint paint = new GHSkiaFontPaint())
                {
                    paint.Typeface = GHApp.LatoBold ?? SKTypeface.Default;
                    paint.TextSize = (float)label.FontSize;
                    width = paint.MeasureText(text);
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: measuring a caption: " + ex.Message);
                width = (float)(label.FontSize * 0.75 * text.Length);
            }
            return Math.Ceiling(width + label.CharacterSpacing * text.Length + 4);
        }

        /* The list's empty view: what the search or filter matched nothing of, and a button that clears both */
        private void BuildEmptyView(bool dark)
        {
            StackLayout empty = new StackLayout();
            empty.Spacing = 12;
            empty.Padding = new Thickness(12, 24, 12, 24);
            empty.HorizontalOptions = LayoutOptions.Center;
            empty.VerticalOptions = LayoutOptions.Center;
            _emptyLabel = new Label();
            _emptyLabel.FontFamily = "LatoRegular";
            _emptyLabel.FontSize = 14;
            _emptyLabel.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            _emptyLabel.HorizontalTextAlignment = TextAlignment.Center;
            _emptyLabel.HorizontalOptions = LayoutOptions.Center;
            _emptyLabel.LineBreakMode = LineBreakMode.WordWrap;
            empty.Children.Add(_emptyLabel);
            GHFlatButton clear = new GHFlatButton();
            clear.Text = "Clear";
            clear.DarkMode = dark;
            clear.HorizontalOptions = LayoutOptions.Center;
            clear.Clicked += EmptyClear_Clicked;
            empty.Children.Add(clear);
            _emptyView = empty;
        }

        private void EmptyClear_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            _filter = ActionFilter.All;
            if (!string.IsNullOrEmpty(SearchEntry.Text))
                SearchEntry.Text = "";
            else if (_editor != null)
                RebuildShownItems();
        }

        /* The rounded box draws the outline, so the native control's own border is removed. On WinUI a combo box
           stretches over its whole width, so a click anywhere in the box opens it. On Android the underline background
           goes, and with it the vertical padding that would clip the text in the box. On iOS the text field's
           rounded-rectangle border goes. */
        private static void RemoveNativeBorder(View view)
        {
#if WINDOWS
            view.HandlerChanged += (s, e) =>
            {
                Microsoft.UI.Xaml.Controls.Control control = view.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Control;
                if (control == null)
                    return;
                control.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                if (control is Microsoft.UI.Xaml.Controls.ComboBox)
                    control.HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch;
            };
#elif GNH_AVALONIA
            view.HandlerChanged += (s, e) =>
            {
                Avalonia.Controls.Primitives.TemplatedControl control = view.Handler?.PlatformView as Avalonia.Controls.Primitives.TemplatedControl;
                if (control != null)
                    control.BorderThickness = new Avalonia.Thickness(0);
            };
#elif ANDROID
            view.HandlerChanged += (s, e) =>
            {
                Android.Widget.TextView textView = view.Handler?.PlatformView as Android.Widget.TextView;
                if (textView == null)
                    return;
                textView.Background = null;
                textView.SetPadding(textView.PaddingLeft, 0, textView.PaddingRight, 0);
            };
#elif GNH_MAUI && IOS
            view.HandlerChanged += (s, e) =>
            {
                UIKit.UITextField textField = view.Handler?.PlatformView as UIKit.UITextField;
                if (textField != null)
                    textField.BorderStyle = UIKit.UITextBorderStyle.None;
            };
#endif
        }

        /* The search box draws the outline and sets the height, so the native text box's border, also while it is
           focused, its minimum height and its vertical padding are removed and its text is centered. On Android the
           underline background and the vertical padding go, and the soft input follows ApplySoftInputPolicy. On iOS the
           text field's rounded-rectangle border goes. */
        private static void FitSearchEntry(Entry entry)
        {
#if WINDOWS
            entry.HandlerChanged += (s, e) =>
            {
                Microsoft.UI.Xaml.Controls.TextBox textBox = entry.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.TextBox;
                if (textBox == null)
                    return;
                textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                /* The focused state takes its border from this resource, not from BorderThickness */
                textBox.Resources["TextControlBorderThemeThicknessFocused"] = new Microsoft.UI.Xaml.Thickness(0);
                textBox.MinHeight = 0;
                textBox.Padding = new Microsoft.UI.Xaml.Thickness(4, 0, 4, 0);
                textBox.VerticalContentAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center;
            };
#elif GNH_AVALONIA
            entry.HandlerChanged += (s, e) =>
            {
                Avalonia.Controls.TextBox textBox = entry.Handler?.PlatformView as Avalonia.Controls.TextBox;
                if (textBox == null)
                    return;
                textBox.BorderThickness = new Avalonia.Thickness(0);
                textBox.MinHeight = 0;
                textBox.Padding = new Avalonia.Thickness(4, 0, 4, 0);
                textBox.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center;
                /* The entry's theme gives the template's border a thickness of 2 while the box is focused; a style of
                   the box's own outranks it. The class marks a box that has the style. */
                if (textBox.Classes.Contains(SearchEntryStyledClass))
                    return;
                textBox.Classes.Add(SearchEntryStyledClass);
                Avalonia.Styling.Selector selector = Avalonia.Styling.Selectors.Is(null, textBox.GetType());
                selector = Avalonia.Styling.Selectors.Class(selector, ":focus");
                selector = Avalonia.Styling.Selectors.Template(selector);
                selector = Avalonia.Styling.Selectors.OfType(selector, typeof(Avalonia.Controls.Border));
                selector = Avalonia.Styling.Selectors.Name(selector, "PART_BorderElement");
                Avalonia.Styling.Style focused = new Avalonia.Styling.Style();
                focused.Selector = selector;
                focused.Setters.Add(new Avalonia.Styling.Setter(Avalonia.Controls.Border.BorderThicknessProperty,
                    new Avalonia.Thickness(0)));
                textBox.Styles.Add(focused);
            };
#elif ANDROID
            entry.HandlerChanged += (s, e) =>
            {
                Android.Widget.EditText editText = entry.Handler?.PlatformView as Android.Widget.EditText;
                if (editText == null)
                    return;
                editText.Background = null;
                editText.SetPadding(editText.PaddingLeft, 0, editText.PaddingRight, 0);
                ApplySoftInputPolicy(entry);
            };
#elif GNH_MAUI && IOS
            entry.HandlerChanged += (s, e) =>
            {
                UIKit.UITextField textField = entry.Handler?.PlatformView as UIKit.UITextField;
                if (textField != null)
                    textField.BorderStyle = UIKit.UITextBorderStyle.None;
            };
#endif
        }

        /* A connected physical keyboard needs no on-screen keyboard, and asking for one makes some keyboards,
           such as Samsung's, float a language bubble over the page */
        private static void ApplySoftInputPolicy(Entry entry)
        {
#if ANDROID
            // WORKAROUND(WA-ANDROID-0003): Samsung Keyboard floats a language bubble over a focused field
            Android.Widget.EditText editText = entry.Handler?.PlatformView as Android.Widget.EditText;
            if (editText == null)
                return;
            bool showSoftInput = !GHApp.IsKeyboardConnected;
            if (editText.ShowSoftInputOnFocus == showSoftInput)
                return;
            editText.ShowSoftInputOnFocus = showSoftInput;
            if (showSoftInput && editText.IsFocused)
            {
                Android.Views.InputMethods.InputMethodManager imm = editText.Context?.GetSystemService(
                    Android.Content.Context.InputMethodService) as Android.Views.InputMethods.InputMethodManager;
                imm?.ShowSoftInput(editText, Android.Views.InputMethods.ShowFlags.Implicit);
            }
#endif
        }

#if GNH_AVALONIA
        private const string SearchEntryStyledClass = "gnhSearchEntryStyled";
#endif

        /* The box around a text box has the accent outline while the text box has the focus; the host's content is
           the box */
        private static void TrackEntryFocus(Entry entry, ContentView host)
        {
            entry.Focused += (s, e) =>
            {
                ApplySoftInputPolicy(entry);
                bool dark = GHApp.DarkMode;
                KeyBindingsStyle.SetBoxColors(host.Content, GHSegmentedControl.AccentColor(dark),
                    KeyBindingsStyle.SearchFill(dark));
            };
            entry.Unfocused += (s, e) =>
            {
                ApplySoftInputPolicy(entry);
                bool dark = GHApp.DarkMode;
                KeyBindingsStyle.SetBoxColors(host.Content, GHSegmentedControl.OutlineColor(dark),
                    KeyBindingsStyle.SearchFill(dark));
            };
        }

        /* Diablo at the button's font size, its width from the text: the text area is ButtonRelativeWidth of the button.
           A disabled button has gray text and lower opacity. */
        private static void StyleImageButton(CustomImageButton button, double height, double minWidth, Color textColor)
        {
            button.HeightRequest = height;
            button.WidthRequest = Math.Max(minWidth, ButtonWidthForText(button.Text, button.FontSize, button.ButtonRelativeWidth));
            button.NormalTextColor = textColor;
            button.SelectedTextColor = textColor;
            button.DisabledTextColor = GHColors.Gray;
            button.UseVaryingTextColors = true;
            button.Opacity = button.IsEnabled ? 1.0 : DisabledButtonOpacity;
            button.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == "IsEnabled")
                    button.Opacity = button.IsEnabled ? 1.0 : DisabledButtonOpacity;
            };
        }

        private static double ButtonWidthForText(string text, double fontSize, double relativeWidth)
        {
            float width = 0f;
            try
            {
                using (GHSkiaFontPaint paint = new GHSkiaFontPaint())
                {
                    paint.Typeface = GHApp.DiabloTypeface ?? GHApp.LatoBold ?? SKTypeface.Default;
                    paint.TextSize = (float)fontSize;
                    width = paint.MeasureText(text ?? "");
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: measuring a button text: " + ex.Message);
                width = (float)(fontSize * 0.7 * (text ?? "").Length);
            }
            double share = relativeWidth > 0.1 ? relativeWidth : 1.0;
            return Math.Ceiling((width + 24.0) / share);
        }

        private void ApplyDarkMode()
        {
            bool dark = GHApp.DarkMode;
            Color text = GHSegmentedControl.BodyTextColor(dark);
            Color secondary = KeyBindingsStyle.SecondaryTextColor(dark);
            Color pageSecondary = KeyBindingsStyle.PageSecondaryTextColor(dark);
            foreach (Label label in new Label[] { HeaderLabel, KeyboardNoteLabel, PendingLabel, LegacyBannerLabel, ContextLabel, LayerLabel,
                ActionsHeaderLabel, PopupTitleLabel, PopupMessageLabel })
                label.TextColor = text;
            foreach (Label label in new Label[] { LayoutLabel, SizeLabel, MovementLabel, MovementNoteLabel,
                LayerHintLabel, LayerHintLineLabel, TemplateSubtitleLabel })
                label.TextColor = pageSecondary;
            foreach (Label label in new Label[] { PopupCaptionLabel, PickerStatusLabel, PickerCountLabel })
                label.TextColor = secondary;
            foreach (GHFlatButton button in new GHFlatButton[] { TemplatesButton, PresetSaveButton, UndoButton, RedoButton,
                ChangeButton, AddKeyButton, ClearButton, RestoreButton, ShowInActionsButton, PickerClearButton, PickerCodeButton,
                PopupBackButton, TemplateNewButton, TemplateImportButton, MacrosButton, MacroNewButton })
                button.DarkMode = dark;
            foreach (Picker picker in new Picker[] { LayoutPicker, SizePicker, MovementPicker })
            {
                picker.TextColor = text;
                picker.TitleColor = text;
            }
            SearchEntry.TextColor = text;
            SearchEntry.PlaceholderColor = secondary;
            PopupEntry.TextColor = text;
            PopupEntry.PlaceholderColor = secondary;
            foreach (GHSegmentedControl segments in new GHSegmentedControl[] { ContextSegments, LayerSegments, FilterSegments })
                segments.DarkMode = dark;
        }

        /* The category names and swatch colors of the legend under the keyboard; ApplyLegend builds its views */
        private void BuildLegend()
        {
            _legendTexts.Clear();
            _legendColors.Clear();
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (!item.IsHeader)
                    continue;
                _legendTexts.Add(item.Title);
                _legendColors.Add(ToColor(GHKeyboardView.CategoryColor(item.Category)));
            }
            _legendDirty = true;
            RequestLeftColumnLayout();
        }

        private void InitializeLayouts()
        {
            _detectedLayout = DetectLayout();

            _layoutChoices.Clear();
            _layoutChoices.Add(_detectedLayout);
            List<string> names = new List<string>();
            names.Add(_detectedLayout.DisplayName + " (detected)");
            foreach (GHKeyboardLayout layout in GHKeyboardLayout.BuiltInLayouts)
            {
                _layoutChoices.Add(layout);
                names.Add(layout.DisplayName);
            }

            _layoutChoiceId = Preferences.Get(LayoutPreferenceKey, AutoLayoutId);
            int index = 0;
            if (!string.Equals(_layoutChoiceId, AutoLayoutId, StringComparison.OrdinalIgnoreCase))
            {
                int i;
                for (i = 1; i < _layoutChoices.Count; i++)
                {
                    if (string.Equals(_layoutChoices[i].Id, _layoutChoiceId, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
                if (index == 0)
                    _layoutChoiceId = AutoLayoutId;
            }

            int sizeIndex = Preferences.Get(SizePreferenceKey, 0);
            if (sizeIndex < 0 || sizeIndex > 2)
                sizeIndex = 0;
            _size = (GHKeyboardSize)sizeIndex;

            _updatingPickers = true;
            LayoutPicker.ItemsSource = names;
            FitPickerWidth(LayoutPicker, LayoutPickerBox);
            LayoutPicker.SelectedIndex = index;
            SizePicker.ItemsSource = new List<string> { "Full", "Tenkeyless", "Compact" };
            FitPickerWidth(SizePicker, SizePickerBox);
            SizePicker.SelectedIndex = sizeIndex;
            _updatingPickers = false;
            ApplyLayoutChoice(index);
        }

        private static bool UsesLearnedKeys { get { return !GHApp.IsLinux && !GHApp.IsMacOS; } }

        /* The characters learned for a layout; empty when there are none */
        private static GHKeyboardLayoutOverrides ReadLearnedKeys(string id)
        {
            GHKeyboardLayoutOverrides overrides = null;
            try
            {
                string json = UsesLearnedKeys ? Preferences.Get(LearnedLayoutPreferencePrefix + id, "") : "";
                if (!string.IsNullOrEmpty(json))
                    overrides = GHKeyboardLayoutOverrides.Deserialize(id, json);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: learned layout: " + ex.Message);
                overrides = null;
            }
            return overrides ?? new GHKeyboardLayoutOverrides(id);
        }

        private static GHKeyboardLayout DetectLayout()
        {
            try
            {
                return GHKeyboardLayout.DetectCurrent() ?? GHKeyboardLayout.EnglishUs;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: layout detection: " + ex.Message);
                return GHKeyboardLayout.EnglishUs;
            }
        }

        /* UI thread: the layout the screen would open with, with the characters learned for it */
        internal static GHKeyboardLayout ReadChosenLayout()
        {
            string choiceId = Preferences.Get(LayoutPreferenceKey, AutoLayoutId);
            GHKeyboardLayout layout = null;
            if (!string.Equals(choiceId, AutoLayoutId, StringComparison.OrdinalIgnoreCase))
            {
                foreach (GHKeyboardLayout builtIn in GHKeyboardLayout.BuiltInLayouts)
                {
                    if (string.Equals(builtIn.Id, choiceId, StringComparison.OrdinalIgnoreCase))
                    {
                        layout = builtIn;
                        break;
                    }
                }
            }
            if (layout == null)
                layout = DetectLayout();
            GHKeyboardLayoutOverrides overrides = ReadLearnedKeys(layout.Id ?? "");
            return overrides.Count > 0 ? layout.WithOverrides(overrides) : layout;
        }

        /* The chosen layout with the characters learned for it */
        private void ApplyLayoutChoice(int index)
        {
            _layoutChoiceIndex = index >= 0 && index < _layoutChoices.Count ? index : 0;
            GHKeyboardLayout baseLayout = index >= 0 && index < _layoutChoices.Count ? _layoutChoices[index] : _detectedLayout;
            _overrides = ReadLearnedKeys(baseLayout.Id ?? "");
            _layout = _overrides.Count > 0 ? baseLayout.WithOverrides(_overrides) : baseLayout;
            UpdateGeometry();
        }

        private void UpdateGeometry()
        {
            GHKeyboardSize size = _compactOnly ? GHKeyboardSize.Compact : _size;
            GHKeyboardFormFactor formFactor = _layout != null ? _layout.FormFactor : GHKeyboardFormFactor.Ansi;
            _geometry = GHKeyboardGeometry.Create(formFactor, size, _isMac);
            InvalidateLayout();
            RequestLeftColumnLayout();
        }

        private void InitializeSelectors()
        {
            _updatingPickers = true;
            MovementPicker.ItemsSource = new List<string> { "Number pad (default)", "Vi-keys" };
            FitPickerWidth(MovementPicker, MovementPickerBox);
            _updatingPickers = false;

            RefreshContextButtons();
            BuildLayerButtons();
        }

        /* None, Shift, Ctrl, Ctrl+Shift, Alt, Alt+Shift, and AltGr when the layout has AltGr characters */
        private void BuildLayerButtons()
        {
            bool altGr = !_isMac && _layout != null && _layout.HasAltGr;
            if (!altGr && _latchedLayer == GHKeyboardLayer.AltGr)
                _latchedLayer = GHKeyboardLayer.None;
            LayerSegments.SetSegmentVisible(Array.IndexOf(LayerOrder, GHKeyboardLayer.AltGr), altGr);
            RefreshLayerButtons();
            RequestLeftColumnLayout();
        }

        private void ContextSegments_SelectedIndexChanged(object sender, EventArgs e)
        {
            int index = ContextSegments.SelectedIndex;
            if (index < 0)
                return;
            AppUtils.PlayButtonClickedSound();
            SetContext(GHKeyContextKind.Play + index);
        }

        private void LayerSegments_SelectedIndexChanged(object sender, EventArgs e)
        {
            int index = LayerSegments.SelectedIndex;
            if (index < 0 || index >= LayerOrder.Length)
                return;
            AppUtils.PlayButtonClickedSound();
            SetLatchedLayer(LayerOrder[index]);
        }

        private void SetEditingAvailable(bool available)
        {
            TemplatesButton.IsEnabled = available;
            MacrosButton.IsEnabled = available;
            PresetSaveButton.IsEnabled = available;
            UndoButton.IsEnabled = available;
            RedoButton.IsEnabled = available;
            MovementPicker.IsEnabled = available;
            ResetButton.IsEnabled = available;
            ChangeButton.IsEnabled = available;
            AddKeyButton.IsEnabled = available;
            ClearButton.IsEnabled = available;
            RestoreButton.IsEnabled = available;
        }

        private void ShowNote(string text)
        {
            KeyboardNoteLabel.Text = text;
            NoteBar.IsVisible = !string.IsNullOrEmpty(text);
        }

        /* iOS reports no hardware layout; input methods of Japanese, Korean and Chinese keyboards turn keys into text */
        private void ShowLayoutNote()
        {
            List<string> notes = new List<string>();
            if (_droppedEntriesNote != null)
                notes.Add(_droppedEntriesNote);
            if (GHApp.IsiOS)
                notes.Add("iOS does not tell the game your keyboard layout; choose yours under Keyboard.");
            string id = _layout != null ? (_layout.Id ?? "") : "";
            string lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (id.StartsWith("ja", StringComparison.OrdinalIgnoreCase) || id.StartsWith("ko", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("zh", StringComparison.OrdinalIgnoreCase) || lang == "ja" || lang == "ko" || lang == "zh")
                notes.Add("Turn the input method off while playing, so that keys reach the game as keys.");
            ShowNote(string.Join(" ", notes.ToArray()));
        }

        /* ---------- Refresh ---------- */

        private void RefreshAll()
        {
            if (_editor == null)
                return;
            UndoButton.IsEnabled = _editor.CanUndo;
            RedoButton.IsEnabled = _editor.CanRedo;
            /* First, so that everything after it shows the macros' names as they are now */
            RefreshMacroRows();
            RefreshMovementSelector();
            RefreshContextButtons();
            RefreshLayerButtons();
            RefreshBanner();
            RebuildStates();
            RefreshItems();
            RefreshDetails();
            RefreshTemplateSubtitle();
        }

        /* The active template's name on a line under the title, with " (modified)" while the bindings differ from its
           own; hidden when none is active or it cannot be read */
        private void RefreshTemplateSubtitle()
        {
            string name;
            bool matches = ActivePresetMatches(out name);
            string text = name == null ? null : (matches ? name : ModifiedName(name));
            bool visible = text != null;
            if (TemplateSubtitleLabel.IsVisible == visible && (!visible || _templateSubtitleText == text))
                return;
            _templateSubtitleText = text;
            TemplateSubtitleLabel.Text = visible ? text : "";
            TemplateSubtitleLabel.IsVisible = visible;
            QueueLayoutPass(false);
        }

        /* "<name> (modified)": the name of a template whose bindings were changed */
        private static string ModifiedName(string name)
        {
            return name + " (modified)";
        }

        /* Whether the bindings are the active template's own, and its name: a system template's display name, or a
           readable custom template's name. False with a null name when no template is active or the active one cannot
           be read. */
        private bool ActivePresetMatches(out string name)
        {
            name = null;
            if (_editor == null)
                return false;
            GHKeyBindingTemplate system;
            GHKeyBindingTemplateOptions systemOptions;
            if (ActiveSystemTemplate(out system, out systemOptions))
            {
                name = system.DisplayName;
                return SystemTemplateMatches(system, systemOptions);
            }
            GHKeyBindingUserTemplate t = ActiveUserTemplate();
            if (t == null)
                return false;
            name = t.Name;
            return _editor.Matches(t.Snapshot);
        }

        /* The active custom template when it can be read, else null. It is looked up in the listed templates when they
           were listed, else read from its file, once for each active id. */
        private GHKeyBindingUserTemplate ActiveUserTemplate()
        {
            string id = _editor != null ? _editor.ActiveTemplateId : null;
            if (id == null || GHKeyBindingTemplates.IsSystemActiveId(id))
                return null;
            if (!string.Equals(_activeTemplateReadId, id, StringComparison.Ordinal))
            {
                _activeTemplate = null;
                _activeTemplateReadId = id;
                if (_userTemplatesListed)
                {
                    _activeTemplate = FindUserTemplate(id);
                }
                else if (_templateStore != null)
                {
                    List<string> diagnostics = new List<string>();
                    try
                    {
                        _activeTemplate = _templateStore.Find(id, diagnostics);
                    }
                    catch (Exception ex)
                    {
                        GHApp.MaybeWriteGHLog("KeyBindingsPage: reading the active custom template: " + ex.Message);
                    }
                    foreach (string diagnostic in diagnostics)
                        GHApp.MaybeWriteGHLog("KeyBindingsPage: " + diagnostic);
                }
            }
            return _activeTemplate != null && _activeTemplate.IsReadable ? _activeTemplate : null;
        }

        private void RefreshMovementSelector()
        {
            GHMovementScheme scheme = _editor.Scheme;
            _updatingPickers = true;
            MovementPicker.SelectedIndex = _editor.DefaultViKeys ? 1 : 0;
            _updatingPickers = false;
            if (_editor.SchemeSetByOptionsFile)
            {
                MovementPicker.IsEnabled = false;
                string text = _editor.SchemeSetByOptionsFileText;
                int numberPad = _editor.OptionsFile.NumberPad;
                if (numberPad != 0 && numberPad != 1)
                    text += "; the movement and digit keys follow number_pad";
                MovementNoteLabel.Text = text;
            }
            else
            {
                MovementPicker.IsEnabled = !_openedWithController;
                if (_editor.IsRunningGame && scheme != null && scheme.NumPad == _editor.DefaultViKeys)
                    MovementNoteLabel.Text = "This game uses " + (scheme.NumPad ? "Number pad" : "Vi-keys") + "; the setting applies at the next game start.";
                else
                    MovementNoteLabel.Text = "";
            }
            MovementNoteLabel.IsVisible = !string.IsNullOrEmpty(MovementNoteLabel.Text);
        }

        private void RefreshContextButtons()
        {
            int index = _context >= GHKeyContextKind.Play ? (int)(_context - GHKeyContextKind.Play) : 0;
            if (ContextSegments.SelectedIndex == index)
                return;
            ContextSegments.SelectedIndex = index;
        }

        /* The selected segment is the layer shown: the held modifiers' layer, else the latched one */
        private void RefreshLayerButtons()
        {
            int index = Array.IndexOf(LayerOrder, _shownLayer);
            if (LayerSegments.SelectedIndex == index)
                return;
            LayerSegments.SelectedIndex = index;
        }

        private void RefreshBanner()
        {
            GHOptionsFileBindings options = _editor.OptionsFile;
            int count = options.Items.Count;
            int kept = options.Kept.Count;
            if (count == 0 && kept == 0)
            {
                LegacyBannerBar.IsVisible = false;
                return;
            }
            StringBuilder sb = new StringBuilder();
            if (count > 0)
            {
                sb.Append(count == 1 ? "1 binding comes" : count.ToString(CultureInfo.InvariantCulture) + " bindings come");
                sb.Append(" from your options file (").Append(GHKeyBindingFile.OptionsFileName).Append(").");
                sb.Append(" A key you change here overrides its binding there; the file itself is edited with Options")
                    .Append(" on the main menu.");
            }
            if (kept > 0)
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(kept == 1 ? "1 binding there is" : kept.ToString(CultureInfo.InvariantCulture) + " bindings there are");
                sb.Append(" kept as they are (menu commands and CHOOSE sections).");
            }
            LegacyBannerLabel.Text = sb.ToString();
            LegacyBannerBar.IsVisible = true;
        }

        private void RebuildStates()
        {
            if (!IsKeyboardHeldByPopup || _shownLayer == GHKeyboardLayer.None)
                _shownLayer = EffectiveLayer();
            RefreshLayerButtons();
            SetStates(GHKeyboardViewStates.BuildAll(_geometry, _shownLayer, _context, _layout, _editor != null ? _editor.Resolver : null, _isMac),
                _shownLayer, _context);
        }

        /* The drawn layout fits the keys' texts, so the next paint takes it from the layout cache for these states */
        private void SetStates(Dictionary<GHPhysicalKey, GHKeyCapState> states, GHKeyboardLayer layer, GHKeyContextKind context)
        {
            _states = states;
            _statesLayer = layer;
            _statesContext = context;
            GHKeyBindingResolver resolver = _editor != null ? _editor.Resolver : null;
            if (!ReferenceEquals(resolver, _labelResolver) || !ReferenceEquals(_layout, _labelLayout))
            {
                _labelResolver = resolver;
                _labelLayout = _layout;
                _labelVersion++;
            }
            _viewLayout = null;
            InvalidateKeyboard();
        }

        private static bool SameCapTexts(Dictionary<GHPhysicalKey, GHKeyCapState> a, Dictionary<GHPhysicalKey, GHKeyCapState> b)
        {
            if (a == null || b == null || a.Count != b.Count)
                return false;
            foreach (KeyValuePair<GHPhysicalKey, GHKeyCapState> kv in a)
            {
                GHKeyCapState other;
                if (!b.TryGetValue(kv.Key, out other) || other == null || kv.Value == null)
                    return false;
                if (!string.Equals(kv.Value.Label, other.Label, StringComparison.Ordinal)
                    || !string.Equals(kv.Value.Corner, other.Corner, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private void InvalidateLayout()
        {
            _viewLayout = null;
            InvalidateKeyboard();
        }

        private bool IsKeyboardLive
        {
            get { return _windowActive && !GHApp.IsSuspended; }
        }

        /* Repaints the keyboard, or, while the window is inactive or the app suspended, once on activation */
        private void InvalidateKeyboard()
        {
            if (!IsKeyboardLive)
            {
                _keyboardRepaintPending = true;
                return;
            }
            _keyboardRepaintPending = false;
            KeyboardCanvas.InvalidateSurface();
        }

        /* The layer of the held modifiers, else the latched one */
        private GHKeyboardLayer EffectiveLayer()
        {
            GHKeyboardLayer held = GHKeyboardViewStates.LayerOf(GHApp.ShiftDown, GHApp.CtrlDown, GHApp.AltDown);
            if (held == GHKeyboardLayer.AltGr && (_isMac || _layout == null || !_layout.HasAltGr))
                held = GHKeyboardLayer.Alt;
            return held != GHKeyboardLayer.None ? held : _latchedLayer;
        }

        /* ---------- The drawn keyboard ---------- */

        private float CanvasScale(int canvasPixelWidth)
        {
            double width = KeyboardCanvas.ThreadSafeWidth;
            if (width > 0 && canvasPixelWidth > 0)
                return (float)(canvasPixelWidth / width);
            float density = GHApp.DisplayDensity;
            return density > 0 ? density : 1.0f;
        }

        /* A built layout and what it was built for: the geometry, the fitted unit in hundredths of a DIP, the layer, the
           context and the version of the key texts, and the states it took the texts from */
        private sealed class CachedViewLayout
        {
            public int GeometryKey;
            public int UnitKey;
            public GHKeyboardLayer Layer;
            public GHKeyContextKind Context;
            public int LabelVersion;
            public Dictionary<GHPhysicalKey, GHKeyCapState> States;
            public GHKeyboardViewLayout Layout;
        }

        /* The layout for the canvas size and the current states. A layout depends on the size only through the fitted
           unit, so a size with the same unit, an earlier size and an earlier layer or context reuse a cached layout;
           after the texts' version changes, a layout whose texts are the same is reused. */
        private GHKeyboardViewLayout EnsureViewLayout(float width, float height)
        {
            GHKeyboardGeometry geometry = _geometry;
            int geometryKey = GHKeyboardViewLayout.GeometryKey(geometry);
            int unitKey = (int)Math.Round(GHKeyboardViewLayout.FittedUnit(geometry, width, height) * 100f);
            Dictionary<GHPhysicalKey, GHKeyCapState> states = _states;
            CachedViewLayout found = null;
            CachedViewLayout sameTexts = null;
            foreach (CachedViewLayout c in _layoutCache)
            {
                if (c.GeometryKey != geometryKey || c.UnitKey != unitKey || c.Layer != _statesLayer || c.Context != _statesContext)
                    continue;
                if (c.LabelVersion == _labelVersion)
                {
                    found = c;
                    break;
                }
                if (sameTexts == null && SameCapTexts(c.States, states))
                    sameTexts = c;
            }
            if (found == null && sameTexts != null)
            {
                found = sameTexts;
                found.LabelVersion = _labelVersion;
                found.States = states;
            }
            if (found != null)
            {
                _layoutCache.Remove(found);
                _layoutCache.Add(found);
                _viewLayout = found.Layout;
                return _viewLayout;
            }

            GHKeyboardView view = _keyboardView;
            if (view == null)
                return null;
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, view.MeasureText,
                k =>
                {
                    GHKeyCapState s;
                    return states.TryGetValue(k, out s) ? s.Label : null;
                },
                k =>
                {
                    GHKeyCapState s;
                    return states.TryGetValue(k, out s) ? s.Corner : GHKeyboardViewLayout.DefaultCornerText(k, _isMac);
                },
                view.MeasureCornerText);
            CachedViewLayout entry = new CachedViewLayout();
            entry.GeometryKey = geometryKey;
            entry.UnitKey = unitKey;
            entry.Layer = _statesLayer;
            entry.Context = _statesContext;
            entry.LabelVersion = _labelVersion;
            entry.States = states;
            entry.Layout = layout;
            _layoutCache.Add(entry);
            while (_layoutCache.Count > MaxCachedLayouts)
            {
                CachedViewLayout oldest = _layoutCache[0];
                _layoutCache.RemoveAt(0);
                DisposeViewLayout(oldest.Layout);
            }
            _viewLayout = layout;
            return _viewLayout;
        }

        private void ClearLayoutCache()
        {
            foreach (CachedViewLayout c in _layoutCache)
            {
                if (!ReferenceEquals(c.Layout, _viewLayout))
                    DisposeViewLayout(c.Layout);
            }
            _layoutCache.Clear();
        }

        /* A layout that holds native resources is disposed when it leaves the cache */
        private static void DisposeViewLayout(GHKeyboardViewLayout layout)
        {
            IDisposable disposable = (object)layout as IDisposable;
            if (disposable != null)
                disposable.Dispose();
        }

        private void KeyboardCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            try
            {
                SKCanvas canvas = e.Surface.Canvas;
                if (_geometry == null || _keyboardView == null)
                {
                    canvas.Clear(SKColors.Transparent);
                    return;
                }
                float scale = CanvasScale(e.Info.Width);
                GHKeyboardViewLayout layout = EnsureViewLayout(e.Info.Width / scale, e.Info.Height / scale);
                if (layout == null)
                {
                    canvas.Clear(SKColors.Transparent);
                    return;
                }
                _keyboardView.Paint(canvas, scale, layout, _states, HighlightedKeys(), PressedModifierKeys(), _focusKey, _hoverKey, GHApp.DarkMode);
            }
            catch (Exception ex)
            {
                if (!_keyboardPaintFailureReported)
                {
                    _keyboardPaintFailureReported = true;
                    GHApp.ReportCaughtException(ex);
                }
            }
        }

        /* The keys of the selected action on the shown layer */
        private HashSet<GHPhysicalKey> HighlightedKeys()
        {
            HashSet<GHPhysicalKey> result = _highlightedKeys;
            result.Clear();
            KeyBindingsListItem item = _selectedItem;
            if (item == null || item.IsHeader)
                return result;
            foreach (KeyValuePair<GHPhysicalKey, GHKeyCapState> kv in _states)
            {
                GHKeyBindingDisplay d = kv.Value.Display;
                if (d != null && d.HasAction && item.Matches(d.Action))
                    result.Add(kv.Key);
            }
            return result;
        }

        private HashSet<GHPhysicalKey> PressedModifierKeys()
        {
            HashSet<GHPhysicalKey> result = _pressedModifierKeys;
            result.Clear();
            GHKeyModifiers mods = GHKeyboardViewStates.ModifiersOf(_shownLayer);
            if (_shownLayer == GHKeyboardLayer.AltGr)
            {
                result.Add(GHPhysicalKey.AltRight);
                return result;
            }
            if ((mods & GHKeyModifiers.Shift) != 0)
            {
                result.Add(GHPhysicalKey.ShiftLeft);
                result.Add(GHPhysicalKey.ShiftRight);
            }
            if ((mods & GHKeyModifiers.Ctrl) != 0)
            {
                result.Add(GHPhysicalKey.ControlLeft);
                result.Add(GHPhysicalKey.ControlRight);
            }
            if ((mods & GHKeyModifiers.Alt) != 0)
            {
                result.Add(GHPhysicalKey.AltLeft);
                if (_isMac || _layout == null || !_layout.HasAltGr)
                    result.Add(GHPhysicalKey.AltRight);
            }
            return result;
        }

        /* The layout of the current states at the canvas's size, from the cache when the canvas has not painted them yet */
        private GHKeyboardViewLayout CurrentViewLayout()
        {
            if (_viewLayout != null || _geometry == null || _keyboardView == null)
                return _viewLayout;
            SKSize size = KeyboardCanvas.CanvasSize;
            if (size.Width <= 0 || size.Height <= 0)
                return null;
            float scale = CanvasScale((int)size.Width);
            return EnsureViewLayout(size.Width / scale, size.Height / scale);
        }

        private GHPhysicalKey HitTest(SKPoint pixelLocation)
        {
            GHKeyboardViewLayout layout = CurrentViewLayout();
            if (layout == null)
                return GHPhysicalKey.None;
            float scale = CanvasScale((int)KeyboardCanvas.CanvasSize.Width);
            return layout.HitTest(pixelLocation.X / scale, pixelLocation.Y / scale);
        }

        /* A tap or left click on a key that is not selected selects it; on the selected key it opens the key's action
           picker, so a double click opens it too. On a modifier key a click latches that layer. A right click only
           selects. */
        private void KeyboardCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            try
            {
                if (e == null || e.ActionType == SKTouchAction.WheelChanged)
                    return;
                e.Handled = true;
                switch (e.ActionType)
                {
                case SKTouchAction.Pressed:
                    _pressedKey = HitTest(e.Location);
                    _pressedTouchId = e.Id;
                    break;
                case SKTouchAction.Released:
                    {
                        GHPhysicalKey key = HitTest(e.Location);
                        bool sameKey = e.Id == _pressedTouchId && key == _pressedKey && key != GHPhysicalKey.None;
                        _pressedKey = GHPhysicalKey.None;
                        _pressedTouchId = -1;
                        if (!sameKey)
                            break;
                        if (GHPhysicalKeys.IsModifier(key))
                        {
                            ToggleModifierLayer(key);
                            break;
                        }
                        if (key != _selectedKey)
                        {
                            SelectKey(key);
                            break;
                        }
                        if (e.MouseButton != SKMouseButton.Right)
                            OpenActionPickerForSelectedKey();
                        break;
                    }
                case SKTouchAction.Cancelled:
                    _pressedKey = GHPhysicalKey.None;
                    _pressedTouchId = -1;
                    break;
                case SKTouchAction.Moved:
                    if (!e.InContact)
                        SetHover(HitTest(e.Location));
                    break;
                case SKTouchAction.Exited:
                    SetHover(GHPhysicalKey.None);
                    break;
                default:
                    break;
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void KeyboardCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            if (e == null)
                return;
            if (e.ActionType == SKTouchAction.Exited || e.ActionType == SKTouchAction.Cancelled)
                SetHover(GHPhysicalKey.None);
            else
                SetHover(HitTest(e.Location));
        }

        private void SetHover(GHPhysicalKey key)
        {
            if (_hoverKey == key)
                return;
            _hoverKey = key;
            InvalidateKeyboard();
        }

        private void ToggleModifierLayer(GHPhysicalKey key)
        {
            GHKeyModifiers mods = GHKeyboardViewStates.ModifiersOf(_latchedLayer);
            if (_latchedLayer == GHKeyboardLayer.AltGr)
                mods = GHKeyModifiers.None;
            switch (key)
            {
            case GHPhysicalKey.ShiftLeft:
            case GHPhysicalKey.ShiftRight:
                mods ^= GHKeyModifiers.Shift;
                break;
            case GHPhysicalKey.ControlLeft:
            case GHPhysicalKey.ControlRight:
                mods ^= GHKeyModifiers.Ctrl;
                mods &= ~GHKeyModifiers.Alt;
                break;
            case GHPhysicalKey.AltRight:
                if (!_isMac && _layout != null && _layout.HasAltGr)
                {
                    SetLatchedLayer(_latchedLayer == GHKeyboardLayer.AltGr ? GHKeyboardLayer.None : GHKeyboardLayer.AltGr);
                    return;
                }
                mods ^= GHKeyModifiers.Alt;
                mods &= ~GHKeyModifiers.Ctrl;
                break;
            case GHPhysicalKey.AltLeft:
                mods ^= GHKeyModifiers.Alt;
                mods &= ~GHKeyModifiers.Ctrl;
                break;
            default:
                return;
            }
            SetLatchedLayer(GHKeyboardViewStates.LayerOf((mods & GHKeyModifiers.Shift) != 0, (mods & GHKeyModifiers.Ctrl) != 0,
                (mods & GHKeyModifiers.Alt) != 0));
        }

        private void SetLatchedLayer(GHKeyboardLayer layer)
        {
            _latchedLayer = layer;
            RefreshLayerButtons();
            RebuildStates();
            RefreshDetails();
        }

        private void SetContext(GHKeyContextKind context)
        {
            if (_context == context)
                return;
            _context = context;
            RefreshContextButtons();
            RebuildStates();
            RefreshDetails();
        }

        /* Raised inline from the Windows keyboard hook, so the refresh is posted, once per burst of changes */
        private void GHApp_ModifiersChanged()
        {
            if (_modifiersRefreshQueued)
                return;
            _modifiersRefreshQueued = true;
            try
            {
                PostToUiThread(RefreshForModifiers);
            }
            catch (Exception ex)
            {
                _modifiersRefreshQueued = false;
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Ignored while the window is inactive or the app suspended, such as for the Alt of Alt+Tab, and until the
           resync that follows activation */
        private void RefreshForModifiers()
        {
            _modifiersRefreshQueued = false;
            try
            {
                if (_editor == null || !IsKeyboardLive || _keyboardResyncPending)
                    return;
                if (_keyboardRepaintPending)
                    InvalidateKeyboard();
                SyncShownLayer();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Shows the layer of the held modifiers, else the latched one, when it is not shown and no popup holds the
           keyboard */
        private void SyncShownLayer()
        {
            if (_editor == null || IsKeyboardHeldByPopup)
                return;
            GHKeyboardLayer layer = EffectiveLayer();
            if (layer == _shownLayer)
                return;
            RebuildStates();
            RefreshLayerButtons();
            if (_popupMode == PopupMode.Capture)
                RefreshCapturePopup();
            else
                RefreshDetails();
        }

#if GNH_MAUI
        private void Window_Activated(object sender, EventArgs e)
        {
            try
            {
                _windowActive = true;
                if (_keyboardResyncPending)
                    return;
                _keyboardResyncPending = true;
                MainThread.BeginInvokeOnMainThread(ResyncKeyboardAfterActivation);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            _windowActive = false;
        }

        /* After activation and the app's resume, which clears the modifiers: the layer is resynced once and the
           keyboard repainted once */
        private void ResyncKeyboardAfterActivation()
        {
            try
            {
                _keyboardResyncPending = false;
                if (_closing)
                    return;
                SyncShownLayer();
                _keyboardRepaintPending = false;
                KeyboardCanvas.InvalidateSurface();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
#endif

        private void SelectKey(GHPhysicalKey key)
        {
            _selectedKey = key;
            _focusKey = key;
            SetSelectedItem(null);
            RefreshDetails();
            InvalidateKeyboard();
        }

        /* The arrows move the focus to the nearest key in their direction */
        private void MoveFocus(int dx, int dy)
        {
            GHKeyboardViewLayout layout = CurrentViewLayout();
            if (layout == null || layout.Caps.Count == 0)
                return;
            GHKeyCapLayout from;
            if (!layout.TryGetCap(_focusKey, out from))
            {
                SelectKeyForFocus(layout.Contains(GHPhysicalKey.KeyA) ? GHPhysicalKey.KeyA : layout.Caps[0].Key);
                return;
            }
            float fx = from.CenterX;
            float fy = (from.Top + from.UpperBottom) / 2f;
            GHKeyCapLayout best = null;
            float bestScore = float.MaxValue;
            foreach (GHKeyCapLayout cap in layout.Caps)
            {
                if (cap.Key == from.Key)
                    continue;
                float cx = cap.CenterX;
                float cy = (cap.Top + cap.UpperBottom) / 2f;
                float along = dx != 0 ? (cx - fx) * dx : (cy - fy) * dy;
                float across = dx != 0 ? Math.Abs(cy - fy) : Math.Abs(cx - fx);
                if (along <= 1f)
                    continue;
                float score = along + across * 3f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = cap;
                }
            }
            if (best != null)
                SelectKeyForFocus(best.Key);
        }

        private void SelectKeyForFocus(GHPhysicalKey key)
        {
            _focusKey = key;
            _selectedKey = key;
            SetSelectedItem(null);
            RefreshDetails();
            InvalidateKeyboard();
        }

        /* ---------- Inspector ---------- */

        /* The inspector card: a key cap and one line with the action, the context and the details, beside one row of
           buttons. The buttons keep their places; those that do not apply are disabled. */
        private void RefreshDetails()
        {
            RefreshLayerMarks();
            ShowInActionsButton.IsVisible = !_sidePanel;
            ShowInActionsButton.IsEnabled = false;
            if (_editor == null)
            {
                SetInspectorLine(null, null, false, new List<InspectorPart>());
                SetInspectorButtons(false, false, false, false);
                return;
            }
            bool editable = !_openedWithController;
            KeyBindingsListItem item = _selectedItem;
            if (item != null && !item.IsHeader)
            {
                string keys = item.KeysText.Length > 0 ? (item.Chips.Count == 1 ? "Key: " : "Keys: ") + item.KeysText : "No key";
                string def = item.DefaultKeysText.Length > 0 ? "Default: " + item.DefaultKeysText : "Default: none";
                List<InspectorPart> itemParts = new List<InspectorPart>();
                AddInspectorPart(itemParts, GHKeyBindingCommandText.CategoryDisplayName(item.Category), true);
                AddInspectorPart(itemParts, keys, false);
                AddInspectorPart(itemParts, item.Description, false);
                AddInspectorPart(itemParts, def, false);
                SetInspectorLine(null, item.Title, false, itemParts);
                SetInspectorButtons(false, editable, false, false);
                return;
            }

            GHKeyCapState state;
            if (_selectedKey == GHPhysicalKey.None || !_states.TryGetValue(_selectedKey, out state))
            {
                List<InspectorPart> hint = new List<InspectorPart>();
                AddInspectorPart(hint, "Select a key on the keyboard or an action in the list.", true);
                SetInspectorLine(null, null, false, hint);
                SetInspectorButtons(false, false, false, false);
                return;
            }

            string keyText = state.Identity.IsEmpty ? GHKeyboardViewLayout.DefaultCornerText(_selectedKey, _isMac)
                : GHKeyBindingCommandText.KeyDisplayText(state.Identity, _isMac);
            GHKeyBindingDisplay d = state.Display;
            ShowInActionsButton.IsEnabled = !_sidePanel && d != null && d.HasAction;

            if (state.Has(GHKeyCapFlags.Modifier))
            {
                List<InspectorPart> modifierParts = new List<InspectorPart>();
                AddInspectorPart(modifierParts, "Click it to toggle the modifier, or hold it.", false);
                SetInspectorLine(keyText, "Modifier key", false, modifierParts);
                SetInspectorButtons(false, false, false, false);
                return;
            }
            if (state.Has(GHKeyCapFlags.Reserved) || state.Has(GHKeyCapFlags.Unavailable))
            {
                /* A key with no identity shows only its base legend, so the modifier is named */
                List<InspectorPart> lockedParts = new List<InspectorPart>();
                if (state.Identity.IsEmpty && _shownLayer != GHKeyboardLayer.None)
                    AddInspectorPart(lockedParts, GHKeyboardViewStates.LayerDisplayName(_shownLayer, _isMac) + " modifier",
                        true);
                AddInspectorPart(lockedParts, ContextDisplayName(_context), true);
                AddInspectorPart(lockedParts, state.LockReason, false);
                string lockedTitle = state.Has(GHKeyCapFlags.Reserved) ? "Reserved" : "Not available";
                SetInspectorLine(keyText, lockedTitle, false, lockedParts);
                SetInspectorButtons(false, false, false, false);
                return;
            }

            bool hasAction = d != null && d.HasAction;
            /* The notes name a key without an action "(nothing)"; the title says "No action" */
            string action = hasAction ? GHKeyBindingCommandText.ActionDisplayName(d.Action, _isMac) : "(nothing)";
            string title = hasAction ? action : "No action";
            string description = d != null ? ActionDescription(d.Action) : null;

            List<InspectorPart> parts = new List<InspectorPart>();
            AddInspectorPart(parts, ContextDisplayName(_context), true);
            if (state.LockReason != null)
                AddInspectorPart(parts, state.LockReason + ".", false);
            AddInspectorPart(parts, description, false);
            if (d != null)
            {
                string def = d.DefaultAction.Kind != GHKeyTargetKind.None && d.DefaultAction.Kind != GHKeyTargetKind.Nothing
                    ? GHKeyBindingCommandText.ActionDisplayName(d.DefaultAction, _isMac) : "none";
                AddInspectorPart(parts, "Default: " + def, false);
                if (d.Source == GHKeyBindingSource.OptionsFile || d.Source == GHKeyBindingSource.ThisScreen
                    || (d.Source == GHKeyBindingSource.Positional && !state.Has(GHKeyCapFlags.Positional)))
                    AddInspectorPart(parts, "Source: " + SourceText(d), true);
                if (d.Source == GHKeyBindingSource.OptionsFile)
                    AddInspectorPart(parts, "A change here overrides that line, which is edited with Options"
                        + " on the main menu.", false);
            }
            if (state.Has(GHKeyCapFlags.DefaultBehavior))
                AddInspectorPart(parts, action + " is this key's default behavior.", false);
            if (state.Has(GHKeyCapFlags.Positional) && d != null)
                AddInspectorPart(parts, "Acts as the US letter " + char.ToUpperInvariant((char)d.PositionalLetter)
                    + " on this key.", false);
            if (d != null && (d.Flags & GHKeyBindingFlags.HiddenByFrontendEntry) != 0 && d.HiddenEngineAction.Kind != GHKeyTargetKind.None)
                AddInspectorPart(parts, keyText + ": " + action + " here; "
                    + GHKeyBindingCommandText.ActionDisplayName(d.HiddenEngineAction, _isMac)
                    + " in prompts and from its button.", false);
            if (state.Has(GHKeyCapFlags.Overridden))
                AddInspectorPart(parts, "This context's own binding overrides the key's movement.", false);
            if (state.Has(GHKeyCapFlags.Internal))
                AddInspectorPart(parts, "An internal key of the game.", false);
            if (state.Has(GHKeyCapFlags.Pending))
                AddInspectorPart(parts, "Takes effect when you next start or load a game.", false);
            SetInspectorLine(keyText, title, !hasAction, parts);

            bool locked = state.Has(GHKeyCapFlags.SchemeKey) || state.Has(GHKeyCapFlags.CountDigit);
            SetInspectorButtons(editable && !locked, false, editable && !locked && CanClearKey(d),
                editable && state.Has(GHKeyCapFlags.Changed));
        }

        /* A key can be cleared when it has an action that is not a special key of the engine layer */
        private bool CanClearKey(GHKeyBindingDisplay d)
        {
            if (d == null || !d.HasAction)
                return false;
            bool isSpecial = d.Action.Kind == GHKeyTargetKind.Name && _catalog != null
                && _catalog.IsSpecialKey(d.Action.Name) && d.Layer != GHKeyBindingLayer.Frontend;
            return !isSpecial;
        }

        /* A part of the inspector line after the title; a muted part is drawn in the caption color */
        private struct InspectorPart
        {
            public string Text;
            public bool Muted;
        }

        /* Adds a part unless its text is empty */
        private static void AddInspectorPart(List<InspectorPart> parts, string text, bool muted)
        {
            if (string.IsNullOrEmpty(text))
                return;
            InspectorPart part = new InspectorPart();
            part.Text = text;
            part.Muted = muted;
            parts.Add(part);
        }

        /* The key cap, when keyText is not empty, and one line: the title in bold and the parts between bullets, ending
           in an ellipsis when it does not fit. The full text is also given to screen readers and, on desktop, to the
           line's tooltip. */
        private void SetInspectorLine(string keyText, string title, bool titleMuted, List<InspectorPart> parts)
        {
            bool hasKey = !string.IsNullOrEmpty(keyText);
            _inspectorKeyLabel.Text = hasKey ? keyText : "";
            InspectorKeyHost.IsVisible = hasKey;

            bool dark = GHApp.DarkMode;
            Color body = GHSegmentedControl.BodyTextColor(dark);
            Color caption = KeyBindingsStyle.SecondaryTextColor(dark);
            FormattedString line = new FormattedString();
            List<string> plain = new List<string>();
            if (hasKey)
                plain.Add(keyText);
            if (!string.IsNullOrEmpty(title))
            {
                Span titleSpan = new Span();
                titleSpan.Text = title;
                titleSpan.FontFamily = "LatoBold";
                titleSpan.FontSize = InspectorTitleFontSize;
                titleSpan.TextColor = titleMuted ? caption : body;
                line.Spans.Add(titleSpan);
                plain.Add(title);
            }
            foreach (InspectorPart part in parts)
            {
                if (string.IsNullOrEmpty(part.Text))
                    continue;
                if (line.Spans.Count > 0)
                {
                    Span separator = new Span();
                    separator.Text = InspectorSeparator;
                    separator.FontFamily = "LatoRegular";
                    separator.FontSize = InspectorFontSize;
                    separator.TextColor = caption;
                    line.Spans.Add(separator);
                }
                Span partSpan = new Span();
                partSpan.Text = part.Text;
                partSpan.FontFamily = "LatoRegular";
                partSpan.FontSize = InspectorFontSize;
                partSpan.TextColor = part.Muted ? caption : body;
                line.Spans.Add(partSpan);
                plain.Add(part.Text);
            }
            InspectorLineLabel.FormattedText = line;

            string text = string.Join(", ", plain.ToArray());
#if GNH_MAUI
            SemanticProperties.SetDescription(InspectorLineLabel, text);
            if (GHApp.IsDesktop)
            {
#if GNH_AVALONIA
                // WORKAROUND(WA-AVALONIA-0032): ACM's label drops its formatted text when a property named Text changes
                ToolTipProperties.SetText(InspectorLineGrid, text.Length > 0 ? text : null);
#else
                ToolTipProperties.SetText(InspectorLineLabel, text.Length > 0 ? text : null);
#endif
            }
#else
            AutomationProperties.SetName(InspectorLineLabel, text);
#endif
        }

        private void SetInspectorButtons(bool change, bool addKey, bool clear, bool restore)
        {
            ChangeButton.IsEnabled = change;
            AddKeyButton.IsEnabled = addKey;
            ClearButton.IsEnabled = clear;
            RestoreButton.IsEnabled = restore;
        }

        private static double InspectorButtonHeight()
        {
            return GHApp.IsDesktop ? GHFlatButton.DesktopHeight : GHFlatButton.TouchHeight;
        }

        /* The line and the buttons share one row, as high as a button, when the card is wide enough; else the buttons
           go under the line, which gets a row of its own. The card's height follows only from those, whatever is
           selected. */
        private void ArrangeInspector(bool oneRow)
        {
            double buttonHeight = InspectorButtonHeight();
            double lineRowHeight = oneRow ? buttonHeight : InspectorLineHeight;
            if (Math.Abs(InspectorGrid.RowDefinitions[0].Height.Value - lineRowHeight) > 0.5)
                InspectorGrid.RowDefinitions[0].Height = new GridLength(lineRowHeight);
            if (oneRow)
            {
                if (Grid.GetRow(InspectorButtonsLayout) != 0 || Grid.GetColumn(InspectorButtonsLayout) != 1)
                {
                    Grid.SetRow(InspectorButtonsLayout, 0);
                    Grid.SetColumn(InspectorButtonsLayout, 1);
                    Grid.SetColumnSpan(InspectorButtonsLayout, 1);
                    Grid.SetColumnSpan(InspectorLineGrid, 1);
                    InspectorButtonsLayout.HorizontalOptions = LayoutOptions.End;
                    InspectorGrid.RowSpacing = 0;
                    InspectorGrid.RowDefinitions[1].Height = new GridLength(0);
                }
            }
            else
            {
                if (Grid.GetRow(InspectorButtonsLayout) != 1 || Grid.GetColumn(InspectorButtonsLayout) != 0)
                {
                    Grid.SetRow(InspectorButtonsLayout, 1);
                    Grid.SetColumn(InspectorButtonsLayout, 0);
                    Grid.SetColumnSpan(InspectorButtonsLayout, 2);
                    Grid.SetColumnSpan(InspectorLineGrid, 2);
                    InspectorButtonsLayout.HorizontalOptions = LayoutOptions.Start;
                    InspectorGrid.RowSpacing = 8;
                    InspectorGrid.RowDefinitions[1].Height = new GridLength(buttonHeight);
                }
            }
            double height = InspectorCardHeight(oneRow, buttonHeight);
            if (Math.Abs(InspectorCard.HeightRequest - height) > 0.5)
                InspectorCard.HeightRequest = height;
        }

        /* The button row with the line beside it, or the line's row, the gap and the button row under it; the padding
           and the 1 DIP outline */
        private static double InspectorCardHeight(bool oneRow, double buttonHeight)
        {
            return (oneRow ? buttonHeight : InspectorLineHeight + 8 + buttonHeight) + 2 * InspectorPadding + 2;
        }

        private static string SourceText(GHKeyBindingDisplay d)
        {
            switch (d.Source)
            {
            case GHKeyBindingSource.Default: return "default";
            case GHKeyBindingSource.DefaultBehavior: return "default behavior";
            case GHKeyBindingSource.Positional: return "US letter of the key";
            case GHKeyBindingSource.OptionsFile:
                return "options file, line " + d.OptionsFileLine.ToString(CultureInfo.InvariantCulture);
            case GHKeyBindingSource.ThisScreen: return "this screen";
            case GHKeyBindingSource.Pending: return "this screen, at the next game start";
            default: return "none";
            }
        }

        /* "#search: search for traps and secret doors" for a command, "Macro: Kick, West" for a macro; null otherwise */
        private string ActionDescription(GHKeyTarget action)
        {
            if (action.Kind != GHKeyTargetKind.Name || _catalog == null)
                return null;
            if (GHMacro.IsMacroName(action.Name))
            {
                GHMacro macro = _editor != null ? _editor.Macros.FindByTargetName(action.Name) : null;
                return macro != null ? "Macro: " + macro.StepsDisplayText(_isMac) : null;
            }
            GHCatalogCommand c = _catalog.GetCommand(action.Name);
            if (c == null || _catalog.IsSpecialKey(action.Name))
                return null;
            return string.IsNullOrEmpty(c.Description) ? "#" + c.Name : "#" + c.Name + ": " + c.Description;
        }

        /* ---------- The action list ---------- */

        /* The action list's and the picker's row template */
        private static DataTemplate CreateListTemplate(IKeyBindingsRowHost host)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0030): ACM's CollectionView cannot build rows from a DataTemplateSelector
            return new DataTemplate(() => new KeyBindingsListRowView(host));
#else
            return new KeyBindingsListTemplateSelector(host);
#endif
        }

        /* The zoom commands of the engine, shown with their interface actions */
        private static readonly KeyValuePair<string, GHGuiAction>[] ZoomPairs =
        {
            new KeyValuePair<string, GHGuiAction>("zoomin", GHGuiAction.ZoomIn),
            new KeyValuePair<string, GHGuiAction>("zoomout", GHGuiAction.ZoomOut),
            new KeyValuePair<string, GHGuiAction>("zoomnormal", GHGuiAction.ZoomReset),
            new KeyValuePair<string, GHGuiAction>("zoommini", GHGuiAction.Minimap),
        };

        /* The rows of the action list by category; touches no UI, so it runs on the loading thread */
        private static List<KeyBindingsListItem> CreateActionItems(GHKeyBindingCatalog catalog, GHMacroSet macros,
            bool mac)
        {
            List<KeyBindingsListItem> result = new List<KeyBindingsListItem>();
            List<KeyBindingsListItem> actions = new List<KeyBindingsListItem>();

            GHMoveDir[] dirs = { GHMoveDir.N, GHMoveDir.NE, GHMoveDir.E, GHMoveDir.SE, GHMoveDir.S, GHMoveDir.SW, GHMoveDir.W, GHMoveDir.NW };
            GHMoveMode[] modes = { GHMoveMode.Step, GHMoveMode.Far, GHMoveMode.Run };
            foreach (GHMoveMode mode in modes)
            {
                foreach (GHMoveDir dir in dirs)
                    actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(dir, mode), catalog, mac, null));
            }
            actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(GHMoveDir.Up, GHMoveMode.Step), catalog, mac, null));
            actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(GHMoveDir.Down, GHMoveMode.Step), catalog, mac, null));

            HashSet<string> zoomCommands = new HashSet<string>(StringComparer.Ordinal);
            foreach (GHGuiAction gui in GHGuiKeyBindings.AllActions)
            {
                List<GHKeyTarget> also = new List<GHKeyTarget>();
                foreach (KeyValuePair<string, GHGuiAction> z in ZoomPairs)
                {
                    if (z.Value == gui && catalog.IsCommand(z.Key))
                    {
                        also.Add(GHKeyTarget.FromName(z.Key));
                        zoomCommands.Add(z.Key);
                    }
                }
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromGui(gui), catalog, mac, also));
            }

            foreach (GHCatalogCommand c in catalog.Commands)
            {
                if (!GHKeyBindingCommandText.IsOffered(c) || zoomCommands.Contains(c.Name) || catalog.IsSpecialKey(c.Name))
                    continue;
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromName(c.Name), catalog, mac, null, c.Description));
            }
            foreach (GHCatalogSpecialKey s in catalog.SpecialKeys)
            {
                if (!s.IsNamed)
                    continue;
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromName(s.Name), catalog, mac, null));
            }
            actions.AddRange(CreateMacroItems(macros, mac));

            Array categories = Enum.GetValues(typeof(GHKeyBindingCategory));
            foreach (GHKeyBindingCategory category in categories)
            {
                List<KeyBindingsListItem> inCategory = actions.FindAll(a => a.Category == category);
                if (inCategory.Count == 0)
                    continue;
                if (category != GHKeyBindingCategory.Movement && category != GHKeyBindingCategory.Macros)
                    inCategory.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
                result.Add(KeyBindingsListItem.ForHeader(category));
                result.AddRange(inCategory);
            }
            return result;
        }

        private GHKeyBindingResolver DefaultResolver()
        {
            if (_defaultResolver != null && _defaultResolverViKeys == _editor.DefaultViKeys)
                return _defaultResolver;
            _defaultResolver = CreateDefaultResolver(_editor.Resolver);
            _defaultResolverViKeys = _editor.DefaultViKeys;
            return _defaultResolver;
        }

        /* The game's defaults for the resolver's scheme: no options file, no binding files and no running game; touches
           no UI, so it also runs on the loading thread */
        private static GHKeyBindingResolver CreateDefaultResolver(GHKeyBindingResolver resolver)
        {
            GHKeyBindingResolverInput input = resolver.Input;
            input.OptionsFile = GHOptionsFileBindings.Empty;
            input.EngineBindings = null;
            input.RunningEngineBindings = null;
            input.RunningScheme = null;
            input.FrontendEntries = new List<GHKeyMapEntry>();
            return new GHKeyBindingResolver(input);
        }

        /* Refreshes every row's keys and rebuilds the shown rows for the search and filter */
        private void RefreshItems()
        {
            if (_editor == null)
                return;
            GHKeyBindingResolver resolver = _editor.Resolver;
            GHKeyBindingResolver defaults = DefaultResolver();
            GHEngineBindings engine = _editor.EngineBindings;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (!item.IsHeader)
                    item.UpdateKeys(resolver, defaults, engine, _isMac);
            }
            RebuildShownItems();
        }

        /* A category header shows when any of its rows matches; a collapsed category shows only its header, except while
           searching, which shows every category expanded. Every other shown row of a category is banded, starting with
           its second. */
        private void RebuildShownItems()
        {
            string search = (SearchEntry.Text ?? "").Trim();
            bool searching = search.Length > 0;
            List<KeyBindingsListItem> shown = new List<KeyBindingsListItem>();
            KeyBindingsListItem header = null;
            int rowInCategory = 0;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (item.IsHeader)
                {
                    header = item;
                    rowInCategory = 0;
                    item.IsCollapsed = !searching && _collapsedCategories.Contains(item.Category);
                    continue;
                }
                if (searching && !item.MatchesSearch(search))
                    continue;
                if (_filter == ActionFilter.Changed && !item.IsChanged)
                    continue;
                if (_filter == ActionFilter.NoKey && item.KeysText.Length > 0)
                    continue;
                if (header != null)
                {
                    shown.Add(header);
                    header = null;
                }
                if (!searching && _collapsedCategories.Contains(item.Category))
                    continue;
                item.IsBanded = rowInCategory % 2 == 1;
                rowInCategory++;
                shown.Add(item);
            }

            FilterSegments.SelectedIndex = (int)_filter;
            if (_emptyLabel != null)
                _emptyLabel.Text = searching ? "No actions match \"" + search + "\"" : "No actions match this filter";

            _shownItems.Clear();
            _shownItems.AddRange(shown);
            SyncActionList();
        }

        private void SearchEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchClearButton.IsVisible = !string.IsNullOrEmpty(SearchEntry.Text);
            if (_editor != null)
                RebuildShownItems();
            if (!_sidePanel && !_dropdownOpen && !string.IsNullOrEmpty(SearchEntry.Text))
                OpenDropdown(false);
        }

        private void SearchClear_Tapped(object sender, EventArgs e)
        {
            try
            {
                SearchEntry.Text = "";
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void FilterSegments_SelectedIndexChanged(object sender, EventArgs e)
        {
            int index = FilterSegments.SelectedIndex;
            if (index < 0)
                return;
            AppUtils.PlayButtonClickedSound();
            _filter = (ActionFilter)index;
            if (_editor != null)
                RebuildShownItems();
        }

        /* A category header collapses or expands its rows; while searching every category is expanded */
        internal void OnHeaderTapped(KeyBindingsListItem header)
        {
            if (header == null || !header.IsHeader || _editor == null)
                return;
            if ((SearchEntry.Text ?? "").Trim().Length > 0)
                return;
            if (!_collapsedCategories.Remove(header.Category))
                _collapsedCategories.Add(header.Category);
            RebuildShownItems();
        }

        internal void OnItemTapped(KeyBindingsListItem item)
        {
            if (item == null || item.IsHeader)
                return;
            _selectedKey = GHPhysicalKey.None;
            _focusKey = GHPhysicalKey.None;
            SetSelectedItem(item);
            RefreshDetails();
            InvalidateKeyboard();
        }

        /* A tap on a key chip of an action row selects the action, and shows the context in which the key does it and
           the layer on which the drawn keyboard has the key, latched, so that the key is highlighted */
        internal void OnChipTapped(KeyBindingsListItem item, GHKeyIdentity key)
        {
            if (item == null || item.IsHeader)
                return;
            OnItemTapped(item);
            if (_editor == null || key.IsEmpty)
                return;
            GHKeyContextKind context = ContextOfChipKey(item, key);
            GHKeyboardLayer layer;
            bool changed = false;
            if (context != _context)
            {
                _context = context;
                RefreshContextButtons();
                changed = true;
            }
            if (TryFindLayerOf(key, out layer) && layer != _latchedLayer)
            {
                _latchedLayer = layer;
                changed = true;
            }
            if (!changed)
                return;
            AppUtils.PlayButtonClickedSound();
            RebuildStates();
            RefreshDetails();
        }

        /* The context in which the key does the row's action: the shown one when it does, else the action's own
           context, else the first that has it */
        private GHKeyContextKind ContextOfChipKey(KeyBindingsListItem item, GHKeyIdentity key)
        {
            if (_context >= GHKeyContextKind.Play && HasKeyInContext(item, key, _context))
                return _context;
            GHKeyContextKind own = ContextForAction(item.Target);
            if (own < GHKeyContextKind.Play)
                own = GHKeyContextKind.Play;
            if (HasKeyInContext(item, key, own))
                return own;
            for (GHKeyContextKind c = GHKeyContextKind.Play; c <= GHKeyContextKind.Direction; c++)
            {
                if (HasKeyInContext(item, key, c))
                    return c;
            }
            return _context >= GHKeyContextKind.Play ? _context : own;
        }

        private bool HasKeyInContext(KeyBindingsListItem item, GHKeyIdentity key, GHKeyContextKind context)
        {
            GHKeyBindingResolver resolver = _editor.Resolver;
            foreach (GHKeyTarget t in item.Targets)
            {
                if (resolver.KeysFor(t, context).Contains(key))
                    return true;
            }
            return false;
        }

        /* The layer on which a key of the drawn keyboard has the identity: the shown layer when it does, else the first
           in LayerOrder; AltGr only when the layout has it */
        private bool TryFindLayerOf(GHKeyIdentity key, out GHKeyboardLayer layer)
        {
            layer = GHKeyboardLayer.None;
            if (_geometry == null || key.IsEmpty)
                return false;
            if (LayerHasIdentity(_shownLayer, key))
            {
                layer = _shownLayer;
                return true;
            }
            foreach (GHKeyboardLayer candidate in LayerOrder)
            {
                if (candidate == _shownLayer || !IsLayerOffered(candidate))
                    continue;
                if (LayerHasIdentity(candidate, key))
                {
                    layer = candidate;
                    return true;
                }
            }
            return false;
        }

        private bool IsLayerOffered(GHKeyboardLayer layer)
        {
            return layer != GHKeyboardLayer.AltGr || (!_isMac && _layout != null && _layout.HasAltGr);
        }

        private bool LayerHasIdentity(GHKeyboardLayer layer, GHKeyIdentity key)
        {
            foreach (GHKeyboardKeyGeometry g in _geometry.Keys)
            {
                string corner;
                string reason;
                GHKeyIdentity id = GHKeyboardViewStates.IdentityFor(g.Key, layer, _layout, _isMac, out corner, out reason);
                if (!id.IsEmpty && id == key)
                    return true;
            }
            return false;
        }

        /* While an action is selected, a dot marks each Modifier segment on which a key of the drawn keyboard does the
           action in the shown context, as the keyboard's highlight would show it; recomputed only when the selection,
           the context, the bindings, the geometry or the layout changes */
        private void RefreshLayerMarks()
        {
            KeyBindingsListItem item = _selectedItem != null && !_selectedItem.IsHeader ? _selectedItem : null;
            GHKeyBindingResolver resolver = _editor != null ? _editor.Resolver : null;
            if (ReferenceEquals(item, _marksItem) && _context == _marksContext && ReferenceEquals(resolver, _marksResolver)
                && ReferenceEquals(_geometry, _marksGeometry) && ReferenceEquals(_layout, _marksLayout))
                return;
            _marksItem = item;
            _marksContext = _context;
            _marksResolver = resolver;
            _marksGeometry = _geometry;
            _marksLayout = _layout;

            bool any = false;
            if (item != null && resolver != null && _geometry != null)
            {
                foreach (GHKeyTarget t in item.Targets)
                {
                    if (resolver.HasKeyboardKey(t, _context))
                    {
                        any = true;
                        break;
                    }
                }
            }
            int i;
            for (i = 0; i < LayerOrder.Length; i++)
                LayerSegments.SetSegmentMarked(i, any && IsLayerOffered(LayerOrder[i]) && LayerHasAction(LayerOrder[i], item, resolver));
        }

        private bool LayerHasAction(GHKeyboardLayer layer, KeyBindingsListItem item, GHKeyBindingResolver resolver)
        {
            foreach (GHKeyboardKeyGeometry g in _geometry.Keys)
            {
                if (GHPhysicalKeys.IsModifier(g.Key) || GHPhysicalKeys.IsLock(g.Key))
                    continue;
                string corner;
                string reason;
                GHKeyIdentity id = GHKeyboardViewStates.IdentityFor(g.Key, layer, _layout, _isMac, out corner, out reason);
                if (id.IsEmpty)
                    continue;
                GHKeyBindingDisplay d = resolver.Resolve(id, _context);
                if (d != null && d.HasAction && item.Matches(d.Action))
                    return true;
            }
            return false;
        }

        private void SetSelectedItem(KeyBindingsListItem item)
        {
            if (ReferenceEquals(_selectedItem, item))
                return;
            if (_selectedItem != null)
                _selectedItem.IsSelected = false;
            _selectedItem = item;
            if (item != null)
                item.IsSelected = true;
        }

        private KeyBindingsListItem FindItem(GHKeyTarget action)
        {
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (!item.IsHeader && item.Matches(action))
                    return item;
            }
            return null;
        }

        /* ---------- Edits ---------- */

        /* True when the screen was refreshed: the edit succeeded and changed something */
        private bool ApplyResult(GHKeyBindingEditResult result, GHKeyIdentity swapB, bool allowSwap)
        {
            if (result == null)
                return false;
            if (!result.Succeeded)
            {
                ShowToast(result.RefusalReason, false, false);
                return false;
            }
            if (!result.Changed)
                return false;
            /* The toast is only for side effects that are easy to miss; the keyboard and the list show the rest */
            if (!result.NeedsAttention)
            {
                HideToast();
                RefreshAll();
                return true;
            }

            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(result.Toast))
                parts.Add(result.Toast);
            foreach (string note in result.Notes)
            {
                if (!parts.Contains(note))
                    parts.Add(note);
            }
            _toastSwapA = result.Key;
            _toastSwapB = swapB;
            _toastSwapContext = result.Context;
            bool canSwap = allowSwap && result.DisplacedAction.Kind != GHKeyTargetKind.None && !swapB.IsEmpty && !result.Key.IsEmpty;
            RefreshAll();
            ShowToast(string.Join(" ", parts.ToArray()), true, canSwap);
            return true;
        }

        private GHKeyContextKind ContextForAction(GHKeyTarget action)
        {
            if (action.Kind == GHKeyTargetKind.Name)
                return GHKeyCode.ContextOfName(action.Name);
            return _context == GHKeyContextKind.None ? GHKeyContextKind.Play : _context;
        }

        /* The first key the action has in the context before an edit, for the toast's Swap */
        private GHKeyIdentity FirstKeyOf(GHKeyTarget action, GHKeyContextKind context, GHKeyIdentity except)
        {
            foreach (GHKeyIdentity id in _editor.Resolver.KeysFor(action, context))
            {
                if (id != except)
                    return id;
            }
            return default(GHKeyIdentity);
        }

        private void AssignAction(GHKeyIdentity id, GHKeyContextKind context, GHKeyTarget action)
        {
            if (_editor == null || id.IsEmpty)
                return;
            GHKeyContextKind ctx = action.Kind == GHKeyTargetKind.Name ? GHKeyCode.ContextOfName(action.Name) : context;
            if (ctx == GHKeyContextKind.None)
                ctx = GHKeyContextKind.Play;
            GHKeyIdentity previous = FirstKeyOf(action, ctx, id);
            ApplyResult(_editor.Assign(id, ctx, action), previous, true);
        }

        private void UndoButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            DoUndo();
        }

        private void RedoButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            DoRedo();
        }

        private void DoUndo()
        {
            if (_editor != null && _editor.Undo())
            {
                HideToast();
                RefreshAll();
            }
        }

        private void DoRedo()
        {
            if (_editor != null && _editor.Redo())
            {
                HideToast();
                RefreshAll();
            }
        }

        private void MovementPicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingPickers || _editor == null || MovementPicker.SelectedIndex < 0)
                return;
            bool viKeys = MovementPicker.SelectedIndex == 1;
            if (viKeys == _editor.DefaultViKeys)
                return;
            /* A refused change refreshes nothing, and the picker shows the scheme again */
            if (!ApplyResult(_editor.SetScheme(viKeys), default(GHKeyIdentity), false))
                RefreshAll();
        }

        private void LayoutPicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingPickers || LayoutPicker.SelectedIndex < 0)
                return;
            int index = LayoutPicker.SelectedIndex;
            _layoutChoiceId = index == 0 ? AutoLayoutId : (_layoutChoices[index].Id ?? AutoLayoutId);
            Preferences.Set(LayoutPreferenceKey, _layoutChoiceId);
            ApplyLayoutChoice(index);
            BuildLayerButtons();
            if (!_openedWithController)
                ShowLayoutNote();
            RebuildStates();
            RefreshDetails();
        }

        private void SizePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingPickers || SizePicker.SelectedIndex < 0)
                return;
            _size = (GHKeyboardSize)SizePicker.SelectedIndex;
            Preferences.Set(SizePreferenceKey, SizePicker.SelectedIndex);
            UpdateGeometry();
            RebuildStates();
        }

        private void ChangeButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenActionPickerForSelectedKey();
        }

        private void ClearButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            GHKeyCapState state;
            if (_editor == null || !_states.TryGetValue(_selectedKey, out state) || state.Identity.IsEmpty)
                return;
            ApplyResult(_editor.Clear(state.Identity, _context), default(GHKeyIdentity), false);
        }

        private void RestoreButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            GHKeyCapState state;
            if (_editor == null || !_states.TryGetValue(_selectedKey, out state) || state.Identity.IsEmpty)
                return;
            ApplyResult(_editor.RestoreDefault(state.Identity, _context), default(GHKeyIdentity), false);
        }

        private void AddKeyButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            if (_selectedItem != null && !_selectedItem.IsHeader)
                OpenCapture(_selectedItem);
        }

        private void ShowInActionsButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            GHKeyCapState state;
            if (!_states.TryGetValue(_selectedKey, out state) || state.Display == null || !state.Display.HasAction)
                return;
            KeyBindingsListItem item = FindItem(state.Display.Action);
            if (item != null)
                ShowActionItem(item, true);
        }

        /* Selects an action's row and scrolls the list to it, without a search or filter; openDropdown opens the list of
           the one-column form */
        private void ShowActionItem(KeyBindingsListItem item, bool openDropdown)
        {
            SearchEntry.Text = "";
            _filter = ActionFilter.All;
            _collapsedCategories.Remove(item.Category);
            RebuildShownItems();
            if (openDropdown)
                OpenDropdown(false);
            OnItemTapped(item);
            /* A list shown for the first time has no size until its next native layout; then its SizeChanged scrolls */
            _pendingScrollItem = item;
            PostToUiThread(ScrollToPendingItem);
        }

        private async void ResetButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                AppUtils.PlayButtonClickedSound();
                await ConfirmResetAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Asks before deleting the key bindings; applying GnollHack default in Presets is the undoable reset */
        private async Task ConfirmResetAsync()
        {
            if (_editor == null)
                return;
            StringBuilder sb = new StringBuilder();
            sb.Append("Your key bindings are going to be reset to the game's defaults.\n\n")
                .Append("The key binding files (")
                .Append(GHKeyBindingFile.KeyBindingsFileName).Append(", ").Append(GHKeyBindingFile.KeymapFileName)
                .Append(") will be deleted. Your keyboard layout, keyboard size and learned key characters will be forgotten.");
            if (_editor.DefaultViKeys)
            {
                sb.Append(" Default Vi-Keys in Settings turns off");
                sb.Append(_editor.SchemeSetByOptionsFile ? "; your options file still decides the Movement keys." : ", and the Movement keys go back to the default.");
            }
            int optionCount = _editor.OptionsFile.Items.Count;
            if (optionCount > 0)
            {
                sb.Append(' ').Append(optionCount == 1 ? "The 1 binding" : "The " + optionCount.ToString(CultureInfo.InvariantCulture) + " bindings");
                sb.Append(" in your options file (").Append(GHKeyBindingFile.OptionsFileName).Append(") ");
                sb.Append(optionCount == 1 ? "is" : "are").Append(" not affected.");
            }
            if (_editor.IsRunningGame)
                sb.Append(" In the game you are playing, some keys change back only when you next start or load a game.");
            sb.Append(" Your presets and macros are kept.");
            sb.Append("\n\nTo revert to the defaults without deleting files, apply ")
                .Append(GHKeyBindingTemplates.GnollHackDefault.DisplayName).Append(" in Presets instead.");
            bool reset = await AppUtils.DisplayMessageBox(this, "Delete Key Bindings?", sb.ToString(), "Delete", "Cancel");
            if (reset && _editor != null && !_closing)
                await ResetEverythingAndCloseAsync();
        }

        /* Resets the bindings and saves them, then deletes what the screen stored and closes it. After a failed save
           nothing is deleted and the screen stays open with the reset, which can be undone. A file that cannot be
           deleted is named before the screen closes; its bindings are already reset. */
        private async Task ResetEverythingAndCloseAsync()
        {
            try
            {
                if (_closing || _editor == null)
                    return;
                _closing = true;
                DoneButton.IsEnabled = false;
                GHKeyBindingEditResult result = _editor.ResetAll();
                string error = result.Succeeded ? null : result.RefusalReason;
                if (!result.Succeeded || !TrySave(out error))
                {
                    _closing = false;
                    DoneButton.IsEnabled = true;
                    RefreshAll();
                    ShowToast("The key bindings could not be reset: " + error, false, false);
                    return;
                }
                string remaining = DeleteStoredData();
                if (remaining != null)
                {
                    await AppUtils.DisplayMessageBox(this, "Not Everything Was Deleted",
                        "Your key bindings are reset, but this could not be deleted: " + remaining + ".", "OK");
                    if (_closingForAppExit)
                        return;
                }
                await PopPageAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                if (!_closingForAppExit && !_popping)
                {
                    _closing = false;
                    DoneButton.IsEnabled = true;
                }
            }
        }

        /* Deletes the binding files and their backups and the screen's settings, but not the player's macros; called
           once the reset bindings are saved, so that no later save writes them again. Returns what could not be
           deleted, null when all was. */
        private string DeleteStoredData()
        {
            List<string> diagnostics = new List<string>();
            List<string> remaining = new List<string>();
            foreach (string path in GHKeyBindingFile.DeleteFiles(new string[]
                {
                    GHApp.KeyBindingsFilePath, GHApp.KeyBindingsFilePath + GHKeyBindingFile.BackupSuffix,
                    GHApp.KeymapFilePath, GHApp.KeymapFilePath + GHKeyBindingFile.BackupSuffix,
                }, diagnostics))
                remaining.Add(Path.GetFileName(path));
            foreach (string diagnostic in diagnostics)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: deleting: " + diagnostic);

            /* ResetAll keeps the Movement keys while the options file sets number_pad */
            GHApp.DefaultVIKeys = false;
            Preferences.Set("DefaultVIKeys", false);
            Preferences.Remove(ActiveTemplatePreferenceKey);
            Preferences.Remove(LayoutPreferenceKey);
            Preferences.Remove(SizePreferenceKey);
            foreach (GHKeyboardLayout layout in _layoutChoices)
                Preferences.Remove(LearnedLayoutPreferencePrefix + (layout.Id ?? ""));
            return remaining.Count > 0 ? string.Join(", ", remaining.ToArray()) : null;
        }

        /* ---------- Toast ---------- */

        private void ShowToast(string text, bool canUndo, bool canSwap)
        {
            if (string.IsNullOrEmpty(text))
            {
                HideToast();
                return;
            }
            int serial = ++_toastSerial;
            ToastLabel.Text = text;
            ToastUndoButton.IsVisible = canUndo;
            ToastSwapButton.IsVisible = canSwap;
            ToastGrid.IsVisible = true;
            HideToastLater(serial);
        }

        private async void HideToastLater(int serial)
        {
            try
            {
                await Task.Delay(ToastMilliseconds);
                if (serial == _toastSerial)
                    ToastGrid.IsVisible = false;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void HideToast()
        {
            _toastSerial++;
            ToastGrid.IsVisible = false;
        }

        private void ToastClose_Tapped(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            HideToast();
        }

        private void ToastUndoButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            HideToast();
            DoUndo();
        }

        /* Swap: the assigned key and the action's earlier key exchange actions instead */
        private void ToastSwapButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            HideToast();
            if (_editor == null || _toastSwapA.IsEmpty || _toastSwapB.IsEmpty || !_editor.Undo())
                return;
            /* A refused swap refreshes nothing, and the screen shows the undo */
            if (!ApplyResult(_editor.Swap(_toastSwapA, _toastSwapB, _toastSwapContext), default(GHKeyIdentity), false))
                RefreshAll();
        }

        /* ---------- Popups ---------- */

        private bool IsInPagePopupOpen
        {
            get { return _popupMode != PopupMode.None; }
        }

        /* An in-page popup other than key capture, or the message box, is open: the keyboard under it keeps its layer */
        private bool IsKeyboardHeldByPopup
        {
            get { return (IsInPagePopupOpen && _popupMode != PopupMode.Capture) || MessagePopup.IsPopupOpen; }
        }

        /* Shows the popup with what every popup has; the parts only some popups show are hidden, and the popup that
           opens shows them afterwards */
        private void ShowPopup(PopupMode mode, string title, string message, bool entry, string okText, string cancelText)
        {
            CloseDropdown();
            ClearPickerState();
            ReleaseMacroEditor();
            _popupMode = mode;
            PopupTitleLabel.Text = title;
            PopupKeyCapHost.IsVisible = false;
            PopupCaptionLabel.IsVisible = false;
            PopupMessageLabel.Text = message ?? "";
            PopupMessageLabel.IsVisible = !string.IsNullOrEmpty(message);
            PickerCurrentHost.IsVisible = false;
            PickerListHost.IsVisible = false;
            PickerStatusGrid.IsVisible = false;
            PickerClearButton.IsVisible = false;
            PickerCodeButton.IsVisible = false;
            PopupBackButton.IsVisible = false;
            TemplateNewButton.IsVisible = false;
            TemplateImportButton.IsVisible = false;
            MacroNewButton.IsVisible = false;
            /* The macro editor focuses its name only for a new macro */
            bool focusEntry = entry && mode != PopupMode.MacroEdit;
            if (!focusEntry && PopupEntry.IsFocused)
                PopupEntry.Unfocus();
            PopupEntryBox.IsVisible = entry;
            PopupEntryGlyphHost.IsVisible = IsPickerPopup;
            PopupEntry.MaxLength = int.MaxValue;
            PopupEntry.Text = "";
            PopupEntryClearButton.IsVisible = false;
            PopupListLayout.Children.Clear();
            PopupOkButton.Text = okText ?? "OK";
            PopupOkButton.IsVisible = okText != null;
            PopupOkButton.IsEnabled = true;
            PopupCancelButton.Text = cancelText ?? "Cancel";
            PopupScrollView.IsVisible = true;
            ApplyPopupSize();
            PopupGrid.IsVisible = true;
            if (focusEntry && !_openedWithController)
                PopupEntry.Focus();
        }

        /* The key cap when keyText is not empty and the caption under the title when caption is not empty */
        private void SetPopupHeader(string keyText, string caption)
        {
            bool hasKey = !string.IsNullOrEmpty(keyText);
            _popupKeyLabel.Text = hasKey ? keyText : "";
            PopupKeyCapHost.IsVisible = hasKey;
            bool hasCaption = !string.IsNullOrEmpty(caption);
            PopupCaptionLabel.Text = hasCaption ? caption : "";
            PopupCaptionLabel.IsVisible = hasCaption;
        }

        /* The popup's width for its kind and the page's width, the footer's arrangement for that width, the image
           buttons' width, the scrolled list's height limit, and, once this opening has filled the action picker, its
           title, which of its parts show, its list's height and its rows' width, from GHKeyBindingsPopupLayout. When
           the rows' width changes, the rows are told so and arrange themselves anew in place. */
        private void ApplyPopupSize()
        {
            bool wide = _popupMode == PopupMode.ActionPicker || _popupMode == PopupMode.Templates
                || _popupMode == PopupMode.PresetSave || _popupMode == PopupMode.PresetDuplicate
                || _popupMode == PopupMode.UnsavedChanges || IsMacroPopup;
            double maxWidth = wide ? PopupWideWidth : PopupSmallWidth;
            double width = _pageWidth > 0 ? Math.Min(maxWidth, Math.Max(PopupMinWidth, _pageWidth - 20)) : maxWidth;
            if (Math.Abs(PopupContainer.WidthRequest - width) >= 0.5)
                PopupContainer.WidthRequest = width;
            /* A filled Presets, Macros or macro editor list is built anew when its cards' buttons move under or beside
               their text; the list records the answer it was built for, so the refill does not repeat */
            if (PopupListLayout.Children.Count > 0
                && GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(width) != _templateButtonsBelow)
            {
                if (_popupMode == PopupMode.Templates)
                    FillTemplatesList();
                else if (_popupMode == PopupMode.Macros)
                    FillMacrosList();
                else if (_popupMode == PopupMode.MacroEdit)
                    FillMacroEditList();
            }

            bool picker = IsPickerPopup;
            bool nameEntry = _popupMode == PopupMode.PresetSave || _popupMode == PopupMode.PresetDuplicate
                || _popupMode == PopupMode.TemplateRename
                || (_popupMode == PopupMode.MacroEdit && !_macroChoosingDirection);
            bool sideButtons = _popupMode == PopupMode.ActionPicker || _popupMode == PopupMode.Templates
                || _popupMode == PopupMode.PresetSave || _popupMode == PopupMode.PresetDuplicate;
            bool stacked = sideButtons && width < PopupStackedFooterWidth;
            /* Without flat buttons beside them, the image buttons have the whole row, the column spacing included */
            bool wholeRow = stacked || _popupMode == PopupMode.MacroEdit || _popupMode == PopupMode.MacroStep;
            int row = stacked ? 1 : 0;
            int column = wholeRow ? 0 : 2;
            int span = wholeRow ? 3 : 1;
            if (Grid.GetRow(PopupMainButtons) != row || Grid.GetColumn(PopupMainButtons) != column
                || Grid.GetColumnSpan(PopupMainButtons) != span)
            {
                Grid.SetRow(PopupMainButtons, row);
                Grid.SetColumn(PopupMainButtons, column);
                Grid.SetColumnSpan(PopupMainButtons, span);
                PopupFooterGrid.RowSpacing = stacked ? 8 : 0;
            }

            GHKeyBindingsPopupLayoutInput input = new GHKeyBindingsPopupLayoutInput();
            input.PageHeight = _pageHeight;
            input.PopupWidth = width;
            input.Touch = !GHApp.IsDesktop;
            input.StackedFooter = stacked;
            input.Message = PopupMessageLabel.IsVisible ? PopupMessageLabel.Text : null;
            input.EntryHeight = nameEntry ? PopupEntryGrid.HeightRequest : 0;
            input.Measure = MeasureLayoutText;

            double scrollLimit = GHKeyBindingsPopupLayout.ScrollHeightLimit(input);
#if GNH_MAUI
            if (Math.Abs(PopupScrollView.MaximumHeightRequest - scrollLimit) >= 0.5)
                PopupScrollView.MaximumHeightRequest = scrollLimit;
#else
            if (Math.Abs(PopupScrollView.HeightRequest - scrollLimit) >= 0.5)
                PopupScrollView.HeightRequest = scrollLimit;
#endif
            double buttonWidth = GHKeyBindingsPopupLayout.ImageButtonWidth(width);
            if (Math.Abs(PopupOkButton.WidthRequest - buttonWidth) >= 0.5)
                PopupOkButton.WidthRequest = buttonWidth;
            if (Math.Abs(PopupCancelButton.WidthRequest - buttonWidth) >= 0.5)
                PopupCancelButton.WidthRequest = buttonWidth;

            if (!picker || _pickerView == null || !_pickerReady)
                return;
            bool macroStep = _popupMode == PopupMode.MacroStep;
            if (!macroStep)
                PopupTitleLabel.Text = width < PickerShortTitleWidth ? "Assign Action" : "Assign Action to Key";
            GHKeyBindingsPopupLayout fit = GHKeyBindingsPopupLayout.FitPicker(input);
            bool showCurrent = fit.ShowCurrent && !macroStep;
            double listHeight = fit.ListHeight;
            /* A macro's step has no current assignment, so the list takes the room FitPicker gave its card */
            if (macroStep && fit.ShowCurrent)
                listHeight = Math.Min(GHKeyBindingsPopupLayout.MaximumListHeight,
                    listHeight + GHKeyBindingsPopupLayout.BodyGap + (fit.ShowDetail
                        ? GHKeyBindingsPopupLayout.CurrentCardHeight : GHKeyBindingsPopupLayout.CurrentCardShortHeight));
            if (PickerCurrentHost.IsVisible != showCurrent)
                PickerCurrentHost.IsVisible = showCurrent;
            if (_pickerCurrentDetail.IsVisible != fit.ShowDetail)
                _pickerCurrentDetail.IsVisible = fit.ShowDetail;
            if (PickerStatusGrid.IsVisible != fit.ShowStatus)
                PickerStatusGrid.IsVisible = fit.ShowStatus;
            if (Math.Abs(PickerListHost.HeightRequest - listHeight) >= 0.5)
                PickerListHost.HeightRequest = listHeight;

            double rowWidth = width - PickerListChrome;
            if (rowWidth > 0 && Math.Abs(_pickerRowHost.RowWidth - rowWidth) >= 0.5)
            {
                _pickerRowHost.RowWidth = rowWidth;
                NotifyRowWidthChanged(_pickerAllItems);
            }
        }

        private void ClosePopup(bool playSound)
        {
            if (playSound)
                AppUtils.PlayButtonClickedSound();
            if (PopupEntry.IsFocused)
                PopupEntry.Unfocus();
            _popupMode = PopupMode.None;
            _captureItem = null;
            _capturedKey = default(GHKeyIdentity);
            _capturePhysicalKey = GHPhysicalKey.None;
            _renameTemplateId = null;
            _duplicateSystem = null;
            _duplicateUser = null;
            ClearMacroDraft();
            ClearPickerState();
            PopupListLayout.Children.Clear();
            PopupGrid.IsVisible = false;
            SyncShownLayer();
        }

        /* Cancel, Escape, the close cross, a tap on the backdrop and Android Back: the Rename and Duplicate Preset
           popups return to the Presets popup, and the Save Preset popup to where it was opened from (the command row
           closes it); a macro's step picker and the macro editor's directions return to the steps, and the macro editor
           to the Macros popup, without its changes; the Unsaved Changes popup closes, so the screen stays open; every
           other popup closes */
        private void CancelPopup(bool playSound)
        {
            switch (_popupMode)
            {
            case PopupMode.PresetSave:
                if (_presetSaveOrigin == PresetSaveOrigin.Page)
                {
                    ClosePopup(playSound);
                    return;
                }
                if (playSound)
                    AppUtils.PlayButtonClickedSound();
                if (_presetSaveOrigin == PresetSaveOrigin.ClosePrompt)
                    OpenUnsavedChanges();
                else
                    ReturnToTemplates();
                return;
            case PopupMode.PresetDuplicate:
            case PopupMode.TemplateRename:
                if (playSound)
                    AppUtils.PlayButtonClickedSound();
                ReturnToTemplates();
                return;
            case PopupMode.MacroStep:
            case PopupMode.MacroEdit:
                if (playSound)
                    AppUtils.PlayButtonClickedSound();
                CancelMacroPopup();
                return;
            default:
                ClosePopup(playSound);
                return;
            }
        }

        /* Opens the Presets popup again; when it cannot open, the popup closes */
        private void ReturnToTemplates()
        {
            OpenTemplates();
            if (_popupMode != PopupMode.Templates)
                ClosePopup(false);
        }

        /* The popup's message; the scrolled list's height limit follows the message's height */
        private void SetPopupMessage(string text)
        {
            string value = text ?? "";
            bool visible = value.Length > 0;
            if (PopupMessageLabel.Text == value && PopupMessageLabel.IsVisible == visible)
                return;
            PopupMessageLabel.Text = value;
            PopupMessageLabel.IsVisible = visible;
            ApplyPopupSize();
        }

        private void PopupClose_Tapped(object sender, EventArgs e)
        {
            try
            {
                CancelPopup(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void PopupEntryClear_Tapped(object sender, EventArgs e)
        {
            try
            {
                PopupEntry.Text = "";
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* An accidental tap must not end a capture or lose an edited macro */
        private void PopupBackdrop_Tapped(object sender, EventArgs e)
        {
            if (_popupMode != PopupMode.Capture && _popupMode != PopupMode.MacroEdit)
                CancelPopup(false);
        }

        private void PopupCancelButton_Clicked(object sender, EventArgs e)
        {
            CancelPopup(true);
        }

        private void PopupOkButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            switch (_popupMode)
            {
            case PopupMode.KeyCode:
                ApplyKeyCode();
                break;
            case PopupMode.Capture:
                AssignCaptured();
                break;
            case PopupMode.ActionPicker:
            case PopupMode.MacroStep:
                AssignPickerSelection(false);
                break;
            case PopupMode.MacroEdit:
                SaveMacroDraft(false);
                break;
            case PopupMode.PresetSave:
                SavePreset(false);
                break;
            case PopupMode.PresetDuplicate:
                RunTemplateConfirmation(() => DuplicatePresetAsync(false));
                break;
            case PopupMode.TemplateRename:
                RenameTemplate(false);
                break;
            case PopupMode.UnsavedChanges:
                ClosePopup(false);
                ContinueClose();
                break;
            default:
                ClosePopup(false);
                break;
            }
        }

        private void PopupEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            PopupEntryClearButton.IsVisible = !string.IsNullOrEmpty(PopupEntry.Text);
            if (IsPickerPopup)
                RebuildPickerItems(true);
            else if (_popupMode == PopupMode.KeyCode)
                RefreshKeyCodePopup();
            else if (_popupMode == PopupMode.PresetSave || _popupMode == PopupMode.PresetDuplicate
                || _popupMode == PopupMode.TemplateRename)
                RefreshNamePopup();
            else if (_popupMode == PopupMode.MacroEdit)
                OnMacroNameChanged();
        }

        private void PopupEntry_Completed(object sender, EventArgs e)
        {
            if (IsPickerPopup)
                AssignPickerSelection(true);
            else if (_popupMode == PopupMode.KeyCode)
                ApplyKeyCode();
            else if (_popupMode == PopupMode.PresetSave)
                SavePreset(true);
            else if (_popupMode == PopupMode.PresetDuplicate)
                RunTemplateConfirmation(() => DuplicatePresetAsync(true));
            else if (_popupMode == PopupMode.TemplateRename)
                RenameTemplate(true);
            else if (_popupMode == PopupMode.MacroEdit)
                OnMacroNameCompleted();
        }

        private static Color ToColor(SKColor c)
        {
            return Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, c.Alpha / 255.0);
        }

        /* The action picker of a key: the key's current action in a card, a search box, and every action valid in the
           context under its category's header in a list whose rows are the actions panel's own; a click selects a row,
           and Assign, Enter or a click on the selected row assigns its action to the key */
        private void OpenActionPickerForSelectedKey()
        {
            if (_editor == null || _openedWithController)
                return;
            GHKeyCapState state;
            if (!_states.TryGetValue(_selectedKey, out state) || state.Identity.IsEmpty)
                return;
            if (state.Has(GHKeyCapFlags.Reserved) || state.Has(GHKeyCapFlags.Unavailable) || state.Has(GHKeyCapFlags.SchemeKey)
                || state.Has(GHKeyCapFlags.CountDigit) || state.Has(GHKeyCapFlags.Modifier))
                return;
            OpenActionPicker(state.Identity, _context);
        }

        private void OpenActionPicker(GHKeyIdentity id, GHKeyContextKind context)
        {
            if (_editor == null)
                return;
            _popupKey = id;
            _popupContext = context;
            ShowPopup(PopupMode.ActionPicker, "Assign Action to Key", null, true, "Assign", "Cancel");
            SetPopupHeader(GHKeyBindingCommandText.KeyDisplayText(id, _isMac), ContextDisplayName(context));
            PopupEntry.Placeholder = "Search actions";
            PopupScrollView.IsVisible = false;
            EnsurePickerViews();
            PickerListHost.IsVisible = true;
            PickerClearButton.IsVisible = true;
            PickerCodeButton.IsVisible = true;
            FillPickerCurrent();
            FillPickerRows(item => IsValidInContext(item, context));
        }

        /* Fills an opened picker with copies of the page's action rows that accept allows, under their categories'
           headers */
        private void FillPickerRows(Func<KeyBindingsListItem, bool> accept)
        {
            _pickerAllItems.Clear();
            GHKeyBindingCategory? lastCategory = null;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (item.IsHeader || !accept(item))
                    continue;
                if (lastCategory == null || lastCategory.Value != item.Category)
                {
                    lastCategory = item.Category;
                    _pickerAllItems.Add(KeyBindingsListItem.ForHeader(item.Category));
                }
                _pickerAllItems.Add(item.CopyForPicker());
            }

            _pickerSelected = null;
            _pickerReady = true;
            /* The title, the parts shown, the list's height and the rows' width are set before the rows are bound */
            ApplyPopupSize();
            RebuildPickerItems(false);
        }

        private static string ContextDisplayName(GHKeyContextKind context)
        {
            switch (context)
            {
            case GHKeyContextKind.Location: return "While choosing a location";
            case GHKeyContextKind.Direction: return "While choosing a direction";
            default: return "While playing";
            }
        }

        private static bool IsValidInContext(KeyBindingsListItem item, GHKeyContextKind context)
        {
            if (item.Target.Kind != GHKeyTargetKind.Name)
                return true;
            return GHKeyCode.ContextOfName(item.Target.Name) == context;
        }

        /* What the rows of an action list report to and take their width from: the actions panel's list or the action
           picker's. It holds the page weakly, so that a list's templates never keep the page alive. */
        private sealed class RowHost : IKeyBindingsRowHost
        {
            private readonly WeakReference<KeyBindingsPage> _page;
            private readonly bool _picker;

            public RowHost(KeyBindingsPage page, bool picker, double rowWidth)
            {
                _page = new WeakReference<KeyBindingsPage>(page);
                _picker = picker;
                RowWidth = rowWidth;
            }

            /* Set by the page from its own size or the popup's width, which then tells the rows of a change through
               their items; UI thread only */
            public double RowWidth { get; set; }

            public bool HeadersCollapse
            {
                get { return !_picker; }
            }

            public void OnRowTapped(KeyBindingsListItem item)
            {
                KeyBindingsPage page;
                if (!_page.TryGetTarget(out page))
                    return;
                if (_picker)
                {
                    page.OnPickerRowTapped(item);
                }
                else
                {
                    page.OnItemTapped(item);
                    page.CloseDropdown();
                }
            }

            public void OnChipTapped(KeyBindingsListItem item, GHKeyIdentity key)
            {
                KeyBindingsPage page;
                if (!_page.TryGetTarget(out page))
                    return;
                if (_picker)
                {
                    page.OnPickerRowTapped(item);
                }
                else
                {
                    page.OnChipTapped(item, key);
                    page.CloseDropdown();
                }
            }

            public void OnHeaderTapped(KeyBindingsListItem header)
            {
                KeyBindingsPage page;
                if (!_picker && _page.TryGetTarget(out page))
                    page.OnHeaderTapped(header);
            }
        }

        /* Ends the action picker's opening: its rows, selection and binding are dropped */
        private void ClearPickerState()
        {
            _pickerReady = false;
            _pickerAllItems.Clear();
            _pickerCandidates.Clear();
            _pickerSelected = null;
            _pickerDisplay = null;
            if (_pickerItems.Count > 0)
                _pickerItems.ReplaceAll(null);
        }

        /* The action picker's current card, magnifier and list card, built by its first opening; opening the page
           builds none of them */
        private void EnsurePickerViews()
        {
            if (_pickerView != null)
                return;
            bool dark = GHApp.DarkMode;
            Color outline = GHSegmentedControl.OutlineColor(dark);
            Color body = GHSegmentedControl.BodyTextColor(dark);
            Color secondary = KeyBindingsStyle.SecondaryTextColor(dark);

            Grid current = new Grid();
            current.ColumnSpacing = 10;
            current.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            current.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            _pickerCurrentBar = KeyBindingsStyle.CreateSwatch(GHColors.Transparent, 0);
            current.Children.Add(_pickerCurrentBar);
            StackLayout texts = new StackLayout();
            texts.Spacing = 1;
            Label caption = new Label();
            caption.Text = "CURRENT";
            caption.FontFamily = "LatoBold";
            caption.FontSize = 11;
            caption.CharacterSpacing = 1;
            caption.TextColor = secondary;
            texts.Children.Add(caption);
            _pickerCurrentName = new Label();
            _pickerCurrentName.FontFamily = "LatoBold";
            _pickerCurrentName.FontSize = 15;
            _pickerCurrentName.TextColor = body;
            _pickerCurrentName.LineBreakMode = LineBreakMode.TailTruncation;
            _pickerCurrentName.MaxLines = 1;
            texts.Children.Add(_pickerCurrentName);
            _pickerCurrentDetail = new Grid();
            _pickerCurrentDetail.ColumnSpacing = 0;
            _pickerCurrentDetail.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            _pickerCurrentDetail.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pickerCurrentDescription = new Label();
            _pickerCurrentDescription.FontFamily = "LatoRegular";
            _pickerCurrentDescription.FontSize = 12;
            _pickerCurrentDescription.TextColor = secondary;
            _pickerCurrentDescription.LineBreakMode = LineBreakMode.TailTruncation;
            _pickerCurrentDescription.MaxLines = 1;
            _pickerCurrentDetail.Children.Add(_pickerCurrentDescription);
            _pickerCurrentDefault = new Label();
            _pickerCurrentDefault.FontFamily = "LatoRegular";
            _pickerCurrentDefault.FontSize = 12;
            _pickerCurrentDefault.TextColor = secondary;
            _pickerCurrentDefault.LineBreakMode = LineBreakMode.NoWrap;
            _pickerCurrentDefault.MaxLines = 1;
            Grid.SetColumn(_pickerCurrentDefault, 1);
            _pickerCurrentDetail.Children.Add(_pickerCurrentDefault);
            texts.Children.Add(_pickerCurrentDetail);
#if GNH_MAUI
            foreach (Label label in new Label[] { caption, _pickerCurrentName, _pickerCurrentDescription,
                _pickerCurrentDefault })
                label.FontAutoScalingEnabled = false;
#endif
            Grid.SetColumn(texts, 1);
            current.Children.Add(texts);
            PickerCurrentHost.Content = KeyBindingsStyle.CreateBox(current, outline, KeyBindingsStyle.CardFill(dark), 8,
                new Thickness(12, 8, 12, 8));

            PopupEntryGlyphHost.Content = KeyBindingsStyle.CreateMagnifierIcon(body);

            Grid captions = new Grid();
            captions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            captions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Label actionCaption = new Label();
            actionCaption.Text = "ACTION";
            actionCaption.FontFamily = "LatoBold";
            actionCaption.FontSize = 11;
            actionCaption.CharacterSpacing = 1;
            actionCaption.TextColor = secondary;
            captions.Children.Add(actionCaption);
            Label keysCaption = new Label();
            keysCaption.Text = "KEYS";
            keysCaption.FontFamily = "LatoBold";
            keysCaption.FontSize = 11;
            keysCaption.CharacterSpacing = 1;
            keysCaption.TextColor = secondary;
            keysCaption.HorizontalOptions = LayoutOptions.End;
            Grid.SetColumn(keysCaption, 1);
            captions.Children.Add(keysCaption);

            Grid list = new Grid();
            list.RowSpacing = 0;
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Star });
            list.Children.Add(KeyBindingsStyle.CreateHeaderBox(captions, KeyBindingsStyle.CardHeaderFill(dark), 7,
                new Thickness(12, 6, 12, 6)));

            /* The rows' width is set before the list is bound, so that the first rows are bound at the right width */
            _pickerRowHost = new RowHost(this, true, PopupContainer.WidthRequest - PickerListChrome);
            _pickerView = new CollectionView();
            _pickerView.SelectionMode = SelectionMode.None;
            _pickerView.ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems;
            _pickerView.BackgroundColor = GHColors.Transparent;
            _pickerView.VerticalScrollBarVisibility = ScrollBarVisibility.Always;
            _pickerView.HorizontalOptions = LayoutOptions.Fill;
            _pickerView.VerticalOptions = LayoutOptions.Fill;
            _pickerView.ItemTemplate = CreateListTemplate(_pickerRowHost);
            _pickerView.ItemsSource = _pickerItems;
            Grid.SetRow(_pickerView, 1);
            list.Children.Add(_pickerView);
            PickerListHost.Content = KeyBindingsStyle.CreateBox(list, outline, KeyBindingsStyle.CardFill(dark), 8,
                new Thickness(0));
#if DEBUG && GNH_MAUI
            AssertNoWin2DViews();
#endif
        }

        /* The current card from the key's binding in the popup's context: the action's name and category color, or
           Nothing, and a line with its description and its default; the binding is kept for the status line */
        private void FillPickerCurrent()
        {
            GHKeyBindingDisplay d = _editor.Resolver.Resolve(_popupKey, _popupContext);
            _pickerDisplay = d;
            bool dark = GHApp.DarkMode;
            bool hasAction = d != null && d.HasAction;
            _pickerCurrentName.Text = hasAction ? GHKeyBindingCommandText.ActionDisplayName(d.Action, _isMac)
                : "Nothing";
            _pickerCurrentName.TextColor = hasAction ? GHSegmentedControl.BodyTextColor(dark)
                : KeyBindingsStyle.SecondaryTextColor(dark);
            _pickerCurrentBar.BackgroundColor = hasAction
                ? ToColor(GHKeyboardView.CategoryColor(GHKeyBindingCommandText.ActionCategory(d.Action, _catalog)))
                : GHColors.Transparent;

            string description = d != null ? ActionDescription(d.Action) : null;
            bool hasDescription = !string.IsNullOrEmpty(description);
            _pickerCurrentDescription.Text = hasDescription ? description : "";
            string defaultText = "";
            if (d != null)
            {
                string def = d.DefaultAction.Kind != GHKeyTargetKind.None
                    && d.DefaultAction.Kind != GHKeyTargetKind.Nothing
                    ? GHKeyBindingCommandText.ActionDisplayName(d.DefaultAction, _isMac) : "none";
                defaultText = (hasDescription ? InspectorSeparator : "") + "Default: " + def;
            }
            _pickerCurrentDefault.Text = defaultText;
            PickerClearButton.IsEnabled = CanClearKey(d);
        }

        /* Lists the rows that match the search, each category's header before its first listed row. Every other listed
           row of a category is banded, starting with its second. After a search change the first match is selected, or
           nothing without a search; otherwise the selection stays while its row is listed. */
        private void RebuildPickerItems(bool searchChanged)
        {
            if (!_pickerReady)
                return;
            string search = (PopupEntry.Text ?? "").Trim().ToLowerInvariant();
            bool searching = search.Length > 0;
            List<KeyBindingsListItem> shown = new List<KeyBindingsListItem>();
            _pickerCandidates.Clear();
            KeyBindingsListItem header = null;
            int rowInCategory = 0;
            foreach (KeyBindingsListItem item in _pickerAllItems)
            {
                if (item.IsHeader)
                {
                    header = item;
                    rowInCategory = 0;
                    continue;
                }
                if (searching && !item.MatchesLowercaseSearch(search))
                    continue;
                if (header != null)
                {
                    shown.Add(header);
                    header = null;
                }
                item.IsBanded = rowInCategory % 2 == 1;
                rowInCategory++;
                shown.Add(item);
                _pickerCandidates.Add(item);
            }

            KeyBindingsListItem first = searching && _pickerCandidates.Count > 0 ? _pickerCandidates[0] : null;
            KeyBindingsListItem selected;
            if (searchChanged)
                selected = first;
            else if (_pickerSelected != null && _pickerCandidates.Contains(_pickerSelected))
                selected = _pickerSelected;
            else
                selected = first;

            bool same = shown.Count == _pickerItems.Count;
            int i;
            for (i = 0; same && i < shown.Count; i++)
                same = ReferenceEquals(shown[i], _pickerItems[i]);
            if (!same)
                _pickerItems.ReplaceAll(shown);
            SetPickerSelected(selected);
        }

        private void SetPickerSelected(KeyBindingsListItem item)
        {
            if (!ReferenceEquals(_pickerSelected, item))
            {
                if (_pickerSelected != null)
                    _pickerSelected.IsSelected = false;
                _pickerSelected = item;
                if (item != null)
                    item.IsSelected = true;
            }
            RefreshPickerStatus();
        }

        /* The status line says what Assign will do, and Assign is enabled only when it would change the key */
        private void RefreshPickerStatus()
        {
            if (_popupMode == PopupMode.MacroStep)
            {
                RefreshMacroStepStatus();
                return;
            }
            string keyText = GHKeyBindingCommandText.KeyDisplayText(_popupKey, _isMac);
            GHKeyBindingDisplay d = _pickerDisplay;
            KeyBindingsListItem item = _pickerSelected;
            int count = _pickerCandidates.Count;
            bool canAssign = false;
            string status;
            if (count == 0)
            {
                status = "No actions match \"" + (PopupEntry.Text ?? "").Trim() + "\".";
            }
            else if (item == null)
            {
                status = "Select an action for " + keyText + ".";
            }
            else if (d != null && d.HasAction && item.Matches(d.Action))
            {
                status = keyText + " already has this action.";
            }
            else if (d != null && d.HasAction && !GHKeyBindingResolver.IsAliasDefault(d))
            {
                status = keyText + " is " + GHKeyBindingCommandText.ActionDisplayName(d.Action, _isMac)
                    + " now; it will be replaced.";
                canAssign = true;
            }
            else
            {
                status = "Assigns " + item.Title + " to " + keyText + ".";
                canAssign = true;
            }
            PickerStatusLabel.Text = status;
            PickerCountLabel.Text = count == 0 ? "" : count == 1 ? "1 action"
                : count.ToString(CultureInfo.InvariantCulture) + " actions";
            PopupOkButton.IsEnabled = canAssign;
        }

        /* A click or tap on a row of the action picker selects it; on the selected row it assigns the row's action */
        internal void OnPickerRowTapped(KeyBindingsListItem item)
        {
            if (item == null || item.IsHeader || !IsPickerPopup || !_pickerReady
                || !_pickerCandidates.Contains(item))
                return;
            if (ReferenceEquals(item, _pickerSelected))
                AssignPickerSelection(true);
            else
                SetPickerSelected(item);
        }

        /* Up and Down: the neighbor of the selected row, stopping at the ends; with no selection, the first row for
           Down and the last for Up */
        private void MovePickerSelection(int delta)
        {
            if (!_pickerReady || _pickerCandidates.Count == 0)
                return;
            int index = _pickerSelected != null ? _pickerCandidates.IndexOf(_pickerSelected) : -1;
            int next;
            if (index < 0)
                next = delta > 0 ? 0 : _pickerCandidates.Count - 1;
            else
                next = Math.Max(0, Math.Min(_pickerCandidates.Count - 1, index + delta));
            KeyBindingsListItem item = _pickerCandidates[next];
            SetPickerSelected(item);
            if (_pickerView != null)
                _pickerView.ScrollTo(item, null, ScrollToPosition.MakeVisible, false);
        }

        /* Assigns the selected row's action to the key and closes the picker, when Assign is enabled; for a macro's step
           the action goes to the edited macro */
        private void AssignPickerSelection(bool playSound)
        {
            if (!IsPickerPopup || !_pickerReady || _pickerSelected == null || !PopupOkButton.IsEnabled)
                return;
            if (_popupMode == PopupMode.MacroStep)
            {
                if (playSound)
                    AppUtils.PlayButtonClickedSound();
                AddMacroCommand(_pickerSelected.Target);
                return;
            }
            GHKeyIdentity key = _popupKey;
            GHKeyContextKind ctx = _popupContext;
            GHKeyTarget target = _pickerSelected.Target;
            ClosePopup(playSound);
            AssignAction(key, ctx, target);
        }

        private void PickerClearButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            if (_popupMode != PopupMode.ActionPicker || _editor == null)
                return;
            GHKeyIdentity key = _popupKey;
            GHKeyContextKind ctx = _popupContext;
            ClosePopup(false);
            ApplyResult(_editor.Clear(key, ctx), default(GHKeyIdentity), false);
        }

        private void PickerCodeButton_Clicked(object sender, EventArgs e)
        {
            if (_popupMode != PopupMode.ActionPicker)
                return;
            GHKeyIdentity key = _popupKey;
            ClosePopup(true);
            OpenKeyCodePopup(key);
        }

        /* A key code: any classic key as the options file writes it (M-x, ^x, a character) or a byte value */
        private void OpenKeyCodePopup(GHKeyIdentity id)
        {
            _popupKey = id;
            ShowPopup(PopupMode.KeyCode, "Send a Key Code",
                "Type a key such as M-x, ^x or ? , or a code from 1 to 255.", true, "OK", "Cancel");
            SetPopupHeader(GHKeyBindingCommandText.KeyDisplayText(id, _isMac), null);
            PopupEntry.Placeholder = "Key or code";
            PopupScrollView.IsVisible = false;
            RefreshKeyCodePopup();
        }

        private bool TryParseKeyCode(out int code)
        {
            code = 0;
            string text = PopupEntry.Text ?? "";
            if (text.Trim().Length == 0)
                return false;
            return GHKeyCode.TryParseClassic(text, out code) && code >= 1 && code <= 255;
        }

        private void RefreshKeyCodePopup()
        {
            int code;
            bool ok = TryParseKeyCode(out code);
            PopupOkButton.IsEnabled = ok;
            PopupMessageLabel.IsVisible = true;
            if (ok)
                PopupMessageLabel.Text = "Sends " + GHKeyBindingCommandText.KeyPhrase(code, _isMac)
                    + " (" + code.ToString(CultureInfo.InvariantCulture) + ") in every context.";
            else
                PopupMessageLabel.Text = "Type a key such as M-x, ^x or ? , or a code from 1 to 255.";
        }

        private void ApplyKeyCode()
        {
            int code;
            if (!TryParseKeyCode(out code))
                return;
            GHKeyIdentity key = _popupKey;
            ClosePopup(true);
            ApplyResult(_editor.SetKeyCode(key, code), default(GHKeyIdentity), false);
        }

        /* ---------- Capture ---------- */

        private void OpenCapture(KeyBindingsListItem item)
        {
            if (_editor == null || item == null || _openedWithController)
                return;
            _captureItem = item;
            _capturedKey = default(GHKeyIdentity);
            _capturePhysicalKey = GHPhysicalKey.None;
            ShowPopup(PopupMode.Capture, "Press a Key", "", false, "Assign", "Cancel");
            SetPopupHeader(null, "For " + item.Title + CaptionSeparator + "Esc cancels");
            PopupScrollView.IsVisible = false;
            RefreshCapturePopup();
        }

        private void RefreshCapturePopup()
        {
            if (_popupMode != PopupMode.Capture || _captureItem == null)
                return;
            StringBuilder sb = new StringBuilder();
            sb.Append("Modifier: ").Append(GHKeyboardViewStates.LayerDisplayName(EffectiveLayer(), _isMac));
            PopupOkButton.IsEnabled = false;
            if (!_capturedKey.IsEmpty)
            {
                GHKeyContextKind ctx = ContextForAction(_captureItem.Target);
                string keyText = GHKeyBindingCommandText.KeyDisplayText(_capturedKey, _isMac);
                GHKeyBindingDisplay d = _editor.Resolver.Resolve(_capturedKey, ctx);
                sb.Append("\n").Append(keyText.Replace("+", " + "));
                if ((d.Flags & GHKeyBindingFlags.Reserved) != 0)
                {
                    sb.Append("\nThis key is reserved: ").Append(d.ReservedOwner).Append(".");
                }
                else if ((d.Flags & GHKeyBindingFlags.Unavailable) != 0)
                {
                    sb.Append("\nThis key can't be used here: ").Append(d.UnavailableReason).Append(".");
                }
                else if (d.IsLocked)
                {
                    sb.Append("\nThe Movement keys setting uses this key.");
                }
                else
                {
                    PopupOkButton.IsEnabled = true;
                    if (d.HasAction && !_captureItem.Matches(d.Action) && !GHKeyBindingResolver.IsAliasDefault(d))
                        sb.Append("\n").Append(keyText).Append(" is ").Append(GHKeyBindingCommandText.ActionDisplayName(d.Action, _isMac))
                            .Append(" now; it will be replaced.");
                    else if (d.HasAction && _captureItem.Matches(d.Action))
                        sb.Append("\n").Append(keyText).Append(" already has this action.");
                }
            }
            PopupMessageLabel.Text = sb.ToString();
            PopupMessageLabel.IsVisible = true;
        }

        /* A key press while capturing: modifiers only change the layer shown; a key the platform cannot deliver or a
           reserved one is reported and listening goes on */
        private void OnCaptured(GHKeyIdentity id)
        {
            if (id.IsEmpty)
            {
                _capturedKey = default(GHKeyIdentity);
                RefreshCapturePopup();
                PopupMessageLabel.Text += "\nThis key can't be used here.";
                return;
            }
            _capturedKey = id;
            RefreshCapturePopup();
        }

        private void AssignCaptured()
        {
            if (_popupMode != PopupMode.Capture || _captureItem == null || _capturedKey.IsEmpty || !PopupOkButton.IsEnabled)
                return;
            KeyBindingsListItem item = _captureItem;
            GHKeyIdentity key = _capturedKey;
            ClosePopup(false);
            AssignAction(key, ContextForAction(item.Target), item.Target);
        }

        /* ---------- Templates ---------- */

        private void TemplatesButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenTemplates();
        }

        private void OpenTemplates()
        {
            OpenTemplates(null);
        }

        /* The Presets popup; failure, when not null, is shown instead of its message */
        private void OpenTemplates(string failure)
        {
            if (_editor == null || _openedWithController)
                return;
            ShowPopup(PopupMode.Templates, "Presets", TemplatesText, false, null, "Close");
            GHKeyBindingTemplate activeSystem;
            GHKeyBindingTemplateOptions activeOptions;
            if (ActiveSystemTemplate(out activeSystem, out activeOptions) && activeSystem.HasShiftMovesFarOption)
                _templateShiftMovesFar = activeOptions.ShiftMovesFar;
            PopupScrollView.IsVisible = true;
            TemplateNewButton.IsVisible = true;
            TemplateImportButton.IsVisible = true;
            RefreshTemplates(failure);
        }

        /* Lists the custom templates again and fills the Presets popup. A failed listing shows its reason after
           failure. failure, when not null, is shown instead of the popup's message. */
        private void RefreshTemplates(string failure)
        {
            string message = failure ?? TemplatesText;
            string listFailure = ListUserTemplates();
            if (listFailure != null)
                message = (failure != null ? failure + "\n" : "") + listFailure;
            /* Without a listing, neither the template limit nor the names in use can be checked */
            TemplateNewButton.IsEnabled = !_userTemplatesReadFailed;
            TemplateImportButton.IsEnabled = !_userTemplatesReadFailed;
            FillTemplatesList();
            SetPopupMessage(message);
            RefreshTemplateSubtitle();
        }

        /* Lists the custom templates into _userTemplates; the active custom template is looked up again afterwards. A
           listed folder that no longer has the active template makes it inactive. Null on success, else the reason to
           show; a failed listing lists no custom template and forgets nothing. */
        private string ListUserTemplates()
        {
            List<string> diagnostics = new List<string>();
            string failure = null;
            _activeTemplate = null;
            _activeTemplateReadId = null;
            try
            {
                _userTemplates = TemplateStore.List(diagnostics);
                _userTemplatesReadFailed = false;
                _userTemplatesListed = true;
                string active = _editor != null ? _editor.ActiveTemplateId : null;
                if (active != null && FindUserTemplate(active) == null && !IsKnownSystemActiveId(active))
                    _editor.ForgetTemplate(active);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: listing the custom templates: " + ex.Message);
                _userTemplates = new List<GHKeyBindingUserTemplate>();
                _userTemplatesReadFailed = true;
                _userTemplatesListed = false;
                failure = "Your presets could not be read: " + ex.Message;
            }
            foreach (string diagnostic in diagnostics)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + diagnostic);
            return failure;
        }

        /* Lists the custom templates when they have not been listed, and refreshes the line under the title then; false
           with the reason when the folder is not available or the listing fails */
        private bool EnsureListed(out string failure)
        {
            failure = null;
            if (_userTemplatesListed)
                return true;
            failure = ListUserTemplates();
            RefreshTemplateSubtitle();
            return failure == null;
        }

        /* Lists the custom templates again after a template file was written, so that the listing and the line under
           the title have the file as it is now */
        private void RelistAfterWrite()
        {
            ListUserTemplates();
            RefreshTemplateSubtitle();
        }

        /* The custom templates' folder; throws when its path was not known */
        private GHKeyBindingUserTemplateStore TemplateStore
        {
            get
            {
                if (_templateStore == null)
                    throw new InvalidOperationException("The folder of your presets is not available.");
                return _templateStore;
            }
        }

        /* The listed custom template with the id; null for none */
        private GHKeyBindingUserTemplate FindUserTemplate(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (GHKeyBindingUserTemplate t in _userTemplates)
            {
                if (string.Equals(t.Id, id, StringComparison.Ordinal))
                    return t;
            }
            return null;
        }

        /* Whether the id names a system template this version knows */
        private static bool IsKnownSystemActiveId(string id)
        {
            GHKeyBindingTemplate template;
            GHKeyBindingTemplateOptions options;
            return GHKeyBindingTemplates.TryParseActiveId(id, out template, out options);
        }

        /* The active system template and its options; false when the active template is a custom one or none */
        private bool ActiveSystemTemplate(out GHKeyBindingTemplate template, out GHKeyBindingTemplateOptions options)
        {
            template = null;
            options = null;
            if (_editor == null || !GHKeyBindingTemplates.TryParseActiveId(_editor.ActiveTemplateId, out template, out options))
                return false;
            if (options == null)
                options = new GHKeyBindingTemplateOptions();
            options.Mac = _isMac;
            return true;
        }

        /* Whether the bindings are the system template's, for the selected layout. Its bindings are built once per
           template, options, layout and options-file model. */
        private bool SystemTemplateMatches(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options)
        {
            if (_editor == null || template == null)
                return false;
            string id = GHKeyBindingTemplates.ActiveId(template, options);
            if (_systemSnapshot == null || !string.Equals(_systemSnapshotId, id, StringComparison.Ordinal)
                || !ReferenceEquals(_systemSnapshotLayout, _layout)
                || !ReferenceEquals(_systemSnapshotOptionsFile, _editor.OptionsFile))
            {
                _systemSnapshot = null;
                try
                {
                    _systemSnapshot = _editor.SnapshotFromBuiltIn(template, options, _layout, new List<string>());
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("KeyBindingsPage: building " + template.DisplayName + ": " + ex.Message);
                }
                _systemSnapshotId = id;
                _systemSnapshotLayout = _layout;
                _systemSnapshotOptionsFile = _editor.OptionsFile;
            }
            return _systemSnapshot != null && _editor.Matches(_systemSnapshot);
        }

        /* Makes a system template active as one edit, with the WASD option chosen on its card, and closes the popup */
        private void ApplySystemTemplate(GHKeyBindingTemplate template)
        {
            if (_editor == null || template == null || _popupMode != PopupMode.Templates)
                return;
            GHKeyBindingTemplateOptions options = new GHKeyBindingTemplateOptions();
            options.ShiftMovesFar = _templateShiftMovesFar;
            options.Mac = _isMac;
            ClosePopup(false);
            ApplyResult(_editor.ActivateBuiltIn(template, options, _layout), default(GHKeyIdentity), false);
        }

        private static List<string> SystemTemplateNames()
        {
            List<string> names = new List<string>();
            foreach (GHKeyBindingTemplate template in GHKeyBindingTemplates.All)
                names.Add(template.DisplayName);
            return names;
        }

        /* Null when no other custom template and no system template has the name, else what is wrong with it */
        private string ValidateTemplateName(string name, string exceptId, out string trimmed)
        {
            return GHKeyBindingUserTemplateFile.ValidateName(name, _userTemplates, SystemTemplateNames(), exceptId,
                out trimmed);
        }

        /* The CURRENT KEY BINDINGS card while the bindings differ from the active template's or no template is active,
           the system templates' cards, the custom templates' cards and, when the screen has learned characters for the
           selected layout, the learned keys' card, each group under its caption */
        private void FillTemplatesList()
        {
            bool dark = GHApp.DarkMode;
            _templateButtonsBelow = GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(PopupContainer.WidthRequest);
            PopupListLayout.Children.Clear();

            GHKeyBindingTemplate activeSystem;
            GHKeyBindingTemplateOptions activeSystemOptions;
            bool systemActive = ActiveSystemTemplate(out activeSystem, out activeSystemOptions);
            bool systemModified = systemActive && !SystemTemplateMatches(activeSystem, activeSystemOptions);
            GHKeyBindingUserTemplate active = systemActive ? null
                : FindUserTemplate(_editor != null ? _editor.ActiveTemplateId : null);
            if (active != null && !active.IsReadable)
                active = null;
            bool activeModified = active != null && !_editor.Matches(active.Snapshot);

            SetPopupHeader(null, null);

            string activeName;
            if (!ActivePresetMatches(out activeName))
            {
                PopupListLayout.Children.Add(CreatePopupCaption("CURRENT KEY BINDINGS", dark));
                PopupListLayout.Children.Add(CreateCurrentBindingsCard(activeName, dark));
            }

            PopupListLayout.Children.Add(CreatePopupCaption("BUILT-IN PRESETS", dark));
            _optionApplyButton = null;
            foreach (GHKeyBindingTemplate template in GHKeyBindingTemplates.All)
            {
                /* The active system template stays active when its bindings are changed; its card then says Modified */
                bool isActive = systemActive && activeSystem.Kind == template.Kind;
                bool otherOption = isActive && template.HasShiftMovesFarOption
                    && _templateShiftMovesFar != activeSystemOptions.ShiftMovesFar;
                PopupListLayout.Children.Add(CreateTemplateCard(template, isActive, isActive && systemModified,
                    !isActive || otherOption));
                if (template.HasShiftMovesFarOption)
                {
                    _optionApplyExact = isActive;
                    _optionActiveShiftMovesFar = isActive && activeSystemOptions.ShiftMovesFar;
                }
            }

            PopupListLayout.Children.Add(CreatePopupCaption("YOUR PRESETS", dark));
            if (_userTemplates.Count > 0)
            {
                foreach (GHKeyBindingUserTemplate t in _userTemplates)
                    PopupListLayout.Children.Add(CreateUserTemplateCard(t, ReferenceEquals(t, active), activeModified,
                        _templateButtonsBelow));
            }
            else if (!_userTemplatesReadFailed)
            {
                Label empty = new Label();
                empty.Text = "You have no presets of your own yet. Choose Save... to keep your current key bindings, "
                    + "Duplicate on a preset to start from it, or Import... to add one someone shared.";
                empty.FontFamily = "LatoRegular";
                empty.FontSize = 13;
                empty.TextColor = GHSegmentedControl.BodyTextColor(dark);
                empty.LineBreakMode = LineBreakMode.WordWrap;
                PopupListLayout.Children.Add(KeyBindingsStyle.CreateBox(empty, GHSegmentedControl.OutlineColor(dark),
                    KeyBindingsStyle.CardFill(dark), 8, new Thickness(12, 10, 12, 10)));
            }

            if (_overrides != null && _overrides.Count > 0)
            {
                PopupListLayout.Children.Add(CreatePopupCaption("LEARNED KEYS", dark));

                Label description = new Label();
                description.Text = "Forgets the characters this screen learned from your keyboard for "
                    + SelectedLayoutName() + ".";
                description.FontFamily = "LatoRegular";
                description.FontSize = 13;
                description.TextColor = GHSegmentedControl.BodyTextColor(dark);
                description.LineBreakMode = LineBreakMode.WordWrap;
                description.VerticalOptions = LayoutOptions.Center;
                GHFlatButton forget = new GHFlatButton();
                forget.Text = "Forget";
                forget.DarkMode = dark;
                forget.VerticalOptions = LayoutOptions.Center;
                SetButtonDescription(forget, "Forget the learned keys");
                forget.Clicked += (s, e) => ForgetLearnedKeys();
                PopupListLayout.Children.Add(CreatePopupCard(description, forget, dark));
            }
        }

        /* A system template's card: its name, with an ACTIVE pill on the active template, its description, a second
           line Modified while the active template's bindings are changed, and the WASD template's Shift moves far
           option; the active card is outlined and filled in the active color. Its buttons are beside the text, or under
           it in a narrow popup: the labeled Apply, shown when canApply, and Duplicate. A tap on the text of a template
           that is not active applies it. */
        private View CreateTemplateCard(GHKeyBindingTemplate t, bool active, bool modified, bool canApply)
        {
            bool dark = GHApp.DarkMode;
            StackLayout text = new StackLayout();
            text.Spacing = 2;
            text.VerticalOptions = LayoutOptions.Center;
            text.Children.Add(CreateTemplateTitleRow(t.DisplayName, active, dark));
            Label description = new Label();
            description.Text = t.Description;
            description.FontFamily = "LatoRegular";
            description.FontSize = 13;
            description.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            description.LineBreakMode = LineBreakMode.WordWrap;
            text.Children.Add(description);
            if (modified)
            {
                Label modifiedLabel = new Label();
                modifiedLabel.Text = "Modified";
                modifiedLabel.FontFamily = "LatoRegular";
                modifiedLabel.FontSize = 13;
                modifiedLabel.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
                text.Children.Add(modifiedLabel);
            }
            if (t.HasShiftMovesFarOption)
                text.Children.Add(CreateShiftMovesFarOption(dark));
            if (!active)
            {
                /* The option's own taps stay with the option: only the name and description apply the template */
                int i;
                for (i = 0; i < 2; i++)
                {
                    View part = (View)text.Children[i];
                    TapGestureRecognizer tap = new TapGestureRecognizer();
                    tap.Tapped += (s, e) =>
                    {
                        try
                        {
                            AppUtils.PlayButtonClickedSound();
                            ApplySystemTemplate(t);
                        }
                        catch (Exception ex)
                        {
                            GHApp.ReportCaughtException(ex);
                        }
                    };
                    part.GestureRecognizers.Add(tap);
                    UIUtils.SetViewCursorOnHandler(part, GameCursorType.Info);
                }
            }

            StackLayout buttons = new StackLayout();
            buttons.Orientation = StackOrientation.Horizontal;
            buttons.Spacing = GHKeyBindingsPopupLayout.TemplateCardButtonGap;
            buttons.VerticalOptions = LayoutOptions.Center;
            GHFlatButton apply = new GHFlatButton();
            apply.Text = "Apply";
            apply.DarkMode = dark;
            apply.IsAccent = true;
            apply.Icon = GHButtonIcon.Apply;
            apply.VerticalOptions = LayoutOptions.Center;
            apply.IsVisible = canApply;
            SetButtonDescription(apply, "Apply " + t.DisplayName);
            apply.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                ApplySystemTemplate(t);
            };
            if (t.HasShiftMovesFarOption)
                _optionApplyButton = apply;
            buttons.Children.Add(apply);
            buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Duplicate, "Duplicate " + t.DisplayName + "...",
                () => OpenDuplicatePreset(t, null)));
            return CreatePopupCard(text, buttons, dark, active, _templateButtonsBelow);
        }

        /* The CURRENT KEY BINDINGS card: that the bindings differ from the active template's, or that no template is
           active (activeName is null), with Save..., which opens the Save Preset popup, and, while the active template
           can be read, Revert */
        private View CreateCurrentBindingsCard(string activeName, bool dark)
        {
            Label text = new Label();
            text.Text = activeName != null ? "Your key bindings differ from \"" + activeName + "\"."
                : "Your key bindings are not saved in a preset.";
            text.FontFamily = "LatoRegular";
            text.FontSize = 13;
            text.TextColor = GHSegmentedControl.BodyTextColor(dark);
            text.LineBreakMode = LineBreakMode.WordWrap;
            text.VerticalOptions = LayoutOptions.Center;

            StackLayout buttons = new StackLayout();
            buttons.Orientation = StackOrientation.Horizontal;
            buttons.Spacing = GHKeyBindingsPopupLayout.TemplateCardButtonGap;
            buttons.VerticalOptions = LayoutOptions.Center;
            GHFlatButton save = new GHFlatButton();
            save.Text = "Save...";
            save.DarkMode = dark;
            save.Icon = GHButtonIcon.Save;
            save.VerticalOptions = LayoutOptions.Center;
            SetButtonDescription(save, "Save your key bindings as a preset...");
            save.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                OpenPresetSave(PresetSaveOrigin.Presets);
            };
            buttons.Children.Add(save);
            if (activeName != null)
            {
                GHFlatButton revert = new GHFlatButton();
                revert.Text = "Revert";
                revert.DarkMode = dark;
                revert.Icon = GHButtonIcon.Revert;
                revert.VerticalOptions = LayoutOptions.Center;
                SetButtonDescription(revert, "Put back the key bindings of \"" + activeName + "\"");
                revert.Clicked += (s, e) =>
                {
                    AppUtils.PlayButtonClickedSound();
                    RevertToActiveTemplate();
                };
                buttons.Children.Add(revert);
            }
            return CreatePopupCard(text, buttons, dark, false, _templateButtonsBelow);
        }

        /* Applies the active template's own bindings as one edit and closes the popup: a system template with the
           options of its active id, a custom template with its saved bindings and versions of its macros */
        private void RevertToActiveTemplate()
        {
            if (_editor == null || _popupMode != PopupMode.Templates)
                return;
            GHKeyBindingTemplate system;
            GHKeyBindingTemplateOptions options;
            if (ActiveSystemTemplate(out system, out options))
            {
                ClosePopup(false);
                ApplyResult(_editor.ActivateBuiltIn(system, options, _layout), default(GHKeyIdentity), false);
                return;
            }
            GHKeyBindingUserTemplate t = ActiveUserTemplate();
            if (t == null)
                return;
            ClosePopup(false);
            ApplyResult(_editor.LoadSnapshot(t.Snapshot, t.Id, null, true), default(GHKeyIdentity), false);
        }

        /* A template's name in bold, with the ACTIVE pill after it on the active template */
        private static View CreateTemplateTitleRow(string text, bool active, bool dark)
        {
            Grid titleRow = new Grid();
            titleRow.ColumnSpacing = 8;
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Label name = new Label();
            name.Text = text;
            name.FontFamily = "LatoBold";
            name.FontSize = 15;
            name.TextColor = GHSegmentedControl.BodyTextColor(dark);
            name.LineBreakMode = LineBreakMode.WordWrap;
            name.VerticalOptions = LayoutOptions.Center;
            titleRow.Children.Add(name);
            if (active)
            {
                View pill = CreateActivePill("ACTIVE", dark);
                pill.VerticalOptions = LayoutOptions.Center;
                Grid.SetColumn(pill, 1);
                titleRow.Children.Add(pill);
            }
            return titleRow;
        }

        /* A pill outlined in the active color: a drawn check mark and the text in small letter-spaced capitals, in the
           active color */
        private static View CreateActivePill(string text, bool dark)
        {
            Color color = KeyBindingsStyle.ActiveColor(dark);
            double iconSize = 11;
            StackLayout row = new StackLayout();
            row.Orientation = StackOrientation.Horizontal;
            row.Spacing = 4;
            Image check = new Image();
            check.WidthRequest = iconSize;
            check.HeightRequest = iconSize;
            check.Aspect = Aspect.AspectFit;
            check.VerticalOptions = LayoutOptions.Center;
            check.Source = GHButtonIcons.ImageSourceFor(GHButtonIcon.Check, color, iconSize);
            row.Children.Add(check);
            Label label = new Label();
            label.Text = text.ToUpperInvariant();
            label.FontFamily = "LatoBold";
            label.FontSize = 10;
            label.CharacterSpacing = 1;
            label.TextColor = color;
            label.VerticalOptions = LayoutOptions.Center;
            row.Children.Add(label);
            return KeyBindingsStyle.CreateBox(row, color, GHColors.Transparent, 4, new Thickness(6, 1, 6, 1));
        }

        /* The WASD template's Shift moves far option, On or Off, kept in _templateShiftMovesFar */
        private View CreateShiftMovesFarOption(bool dark)
        {
            StackLayout option = new StackLayout();
            option.Orientation = StackOrientation.Horizontal;
            option.Spacing = 10;
            option.Margin = new Thickness(0, 6, 0, 0);
            Label optionLabel = new Label();
            optionLabel.Text = "Shift moves far";
            optionLabel.FontFamily = "LatoRegular";
            optionLabel.FontSize = 13;
            optionLabel.TextColor = GHSegmentedControl.BodyTextColor(dark);
            optionLabel.VerticalOptions = LayoutOptions.Center;
            option.Children.Add(optionLabel);
            GHSegmentedControl onOff = new GHSegmentedControl();
            onOff.Items = new string[] { "On", "Off" };
            onOff.SelectedIndex = _templateShiftMovesFar ? 0 : 1;
            onOff.DarkMode = dark;
            if (GHApp.IsDesktop)
                onOff.SegmentHeight = 30;
            onOff.VerticalOptions = LayoutOptions.Center;
            onOff.SelectedIndexChanged += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                _templateShiftMovesFar = onOff.SelectedIndex == 0;
                if (_optionApplyButton != null)
                    _optionApplyButton.IsVisible = !_optionApplyExact
                        || _templateShiftMovesFar != _optionActiveShiftMovesFar;
            };
            option.Children.Add(onOff);
            return option;
        }

        /* A caption over a group of the popup's cards, in small letter-spaced capitals, followed by a hairline to the
           end of the row */
        private static View CreatePopupCaption(string text, bool dark)
        {
            Grid row = new Grid();
            row.ColumnSpacing = 10;
            row.Margin = new Thickness(0, 4, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            Label caption = new Label();
            caption.Text = text;
            caption.FontFamily = "LatoBold";
            caption.FontSize = 11;
            caption.CharacterSpacing = 1;
            caption.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            caption.VerticalOptions = LayoutOptions.Center;
            row.Children.Add(caption);
            View line = KeyBindingsStyle.CreateSwatch(KeyBindingsStyle.DividerColor(dark), 0);
            line.HeightRequest = 1;
            line.VerticalOptions = LayoutOptions.Center;
            Grid.SetColumn(line, 1);
            row.Children.Add(line);
            return row;
        }

        /* A card of the in-page popups: the content at the left and the button at the right */
        private static View CreatePopupCard(View content, View button, bool dark)
        {
            return CreatePopupCard(content, button, dark, false, false);
        }

        /* A card of the in-page popups: the button at the right of the content, or under it, or none; the active
           template's card is outlined at 2 DIP and filled in the active color */
        private static View CreatePopupCard(View content, View button, bool dark, bool active, bool buttonBelow)
        {
            View inner;
            if (button == null)
            {
                inner = content;
            }
            else if (buttonBelow)
            {
                StackLayout stack = new StackLayout();
                stack.Spacing = 8;
                button.HorizontalOptions = LayoutOptions.Start;
                stack.Children.Add(content);
                stack.Children.Add(button);
                inner = stack;
            }
            else
            {
                Grid grid = new Grid();
                grid.ColumnSpacing = 12;
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.Children.Add(content);
                Grid.SetColumn(button, 1);
                grid.Children.Add(button);
                inner = grid;
            }
            if (!active)
                return KeyBindingsStyle.CreateBox(inner, GHSegmentedControl.OutlineColor(dark), KeyBindingsStyle.CardFill(dark),
                    8, new Thickness(12, 10, 12, 10));
            /* The wider outline takes its extra DIP from the padding, so the content does not move */
            return KeyBindingsStyle.CreateBox(inner, KeyBindingsStyle.ActiveColor(dark), KeyBindingsStyle.ActiveFill(dark), 8,
                new Thickness(11, 9, 11, 9), 2);
        }

        /* A custom template's card: its name, with an ACTIVE pill on the active template, and on the second line
           Modified while the active template's bindings are changed, else when the template was saved; the active card
           is outlined and filled in the active color. Its five icon buttons are beside the text, or under it in a narrow
           popup, as wide as fits there: the filled Apply on a template that is not active (an empty slot on the active
           one), Duplicate, Rename, Share and Delete. An unreadable template has only Delete, after four empty slots. A
           tap on the text of a template that is not active applies it. */
        private View CreateUserTemplateCard(GHKeyBindingUserTemplate t, bool active, bool activeModified,
            bool buttonsBelow)
        {
            bool dark = GHApp.DarkMode;
            bool readable = t.IsReadable;

            StackLayout text = new StackLayout();
            text.Spacing = 2;
            text.VerticalOptions = LayoutOptions.Center;
            text.Children.Add(CreateTemplateTitleRow(readable ? t.Name : "Unreadable preset", active, dark));
            Label detail = new Label();
            if (!readable)
                detail.Text = "This preset could not be read.";
            else if (active && activeModified)
                detail.Text = "Modified";
            else
                detail.Text = "Saved " + t.SavedUtc.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            detail.FontFamily = "LatoRegular";
            detail.FontSize = 13;
            detail.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            detail.LineBreakMode = LineBreakMode.WordWrap;
            text.Children.Add(detail);
            if (readable && !active)
            {
                text.BackgroundColor = GHColors.Transparent;
                TapGestureRecognizer tap = new TapGestureRecognizer();
                tap.Tapped += (s, e) =>
                {
                    try
                    {
                        AppUtils.PlayButtonClickedSound();
                        RunTemplateConfirmation(() => ApplyUserTemplateAsync(t));
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                };
                text.GestureRecognizers.Add(tap);
                UIUtils.SetViewCursorOnHandler(text, GameCursorType.Info);
            }

            StackLayout buttons = new StackLayout();
            buttons.Orientation = StackOrientation.Horizontal;
            buttons.Spacing = GHKeyBindingsPopupLayout.TemplateCardButtonGap;
            buttons.VerticalOptions = LayoutOptions.Center;
            GHFlatButton delete = CreateTemplateIconButton(GHButtonIcon.Delete,
                readable ? "Delete \"" + t.Name + "\"..." : "Delete the unreadable preset...",
                () => RunTemplateConfirmation(() => ConfirmDeleteTemplateAsync(t)));
            double iconWidth = buttonsBelow
                ? GHKeyBindingsPopupLayout.TemplateCardIconWidth(
                    PopupContainer.WidthRequest - GHKeyBindingsPopupLayout.BodySideChrome - TemplateCardSideChrome,
                    delete.ButtonHeight, UserTemplateCardButtons)
                : delete.ButtonHeight;
            int emptySlots;
            if (readable)
            {
                if (active)
                {
                    emptySlots = 1;
                }
                else
                {
                    emptySlots = 0;
                    GHFlatButton apply = CreateTemplateIconButton(GHButtonIcon.Apply, "Apply \"" + t.Name + "\"",
                        () => RunTemplateConfirmation(() => ApplyUserTemplateAsync(t)));
                    apply.IsAccent = true;
                    buttons.Children.Add(apply);
                }
            }
            else
            {
                emptySlots = UserTemplateCardButtons - 1;
            }
            /* Empty slots keep Duplicate, Rename, Share and Delete in their columns */
            int slot;
            for (slot = 0; slot < emptySlots; slot++)
            {
                ContentView spacer = new ContentView();
                spacer.WidthRequest = iconWidth;
                buttons.Children.Insert(0, spacer);
            }
            if (readable)
            {
                buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Duplicate, "Duplicate \"" + t.Name + "\"...",
                    () => OpenDuplicatePreset(null, t)));
                buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Rename, "Rename \"" + t.Name + "\"...",
                    () => OpenRenameTemplate(t)));
                buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Share, "Share \"" + t.Name + "\"...",
                    () => RunTemplateConfirmation(() => ShareUserTemplateAsync(t))));
            }
            buttons.Children.Add(delete);
            foreach (View button in buttons.Children)
                button.WidthRequest = iconWidth;

            return CreatePopupCard(text, buttons, dark, active, buttonsBelow);
        }

        /* A square icon-only button of a template's card, named by its description; a click plays the click sound and
           runs onClick */
        private static GHFlatButton CreateTemplateIconButton(GHButtonIcon icon, string description, Action onClick)
        {
            GHFlatButton button = new GHFlatButton();
            button.HorizontalTextPadding = 0;
            button.Text = "";
            button.DarkMode = GHApp.DarkMode;
            button.Icon = icon;
            button.WidthRequest = button.ButtonHeight;
            button.VerticalOptions = LayoutOptions.Center;
            SetButtonDescription(button, description);
            button.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                onClick();
            };
            return button;
        }

        /* A confirmation started from a card's button; an exception is reported */
        private async void RunTemplateConfirmation(Func<Task> confirmation)
        {
            try
            {
                await confirmation();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Makes a custom template active with its bindings as one edit and closes the popup; asks first which versions of
           differing macros to use */
        private async Task ApplyUserTemplateAsync(GHKeyBindingUserTemplate t)
        {
            if (_editor == null || t == null || !t.IsReadable || _popupMode != PopupMode.Templates)
                return;
            bool replaceMacros = false;
            List<GHMacro> differing = _editor.DifferingMacros(t.Snapshot);
            if (differing.Count > 0)
            {
                replaceMacros = await AskUsePresetMacrosAsync(t.Name, differing);
                if (_closing || _editor == null || _popupMode != PopupMode.Templates)
                    return;
            }
            ClosePopup(false);
            ApplyResult(_editor.LoadSnapshot(t.Snapshot, t.Id, null, replaceMacros), default(GHKeyIdentity), false);
        }

        /* Whether to take a preset's versions of the macros that the player has with other steps */
        private Task<bool> AskUsePresetMacrosAsync(string presetName, List<GHMacro> differing)
        {
            return ShowMessagePopupAsync(differing.Count == 1 ? "Different Macro" : "Different Macros",
                GHKeyBindingCommandText.MacroVersionsText(presetName, differing, _editor.Macros, _isMac), "Use Preset's", "Keep Mine");
        }

        /* Update in the Save Preset popup: saves the current bindings into the active custom template once the player
           confirms, lists the templates again and continues as after Save; a failure is shown in the popup, which stays
           open. The bindings and the undo steps do not change. */
        private async Task ConfirmSaveActiveTemplateAsync()
        {
            if (_editor == null)
                return;
            GHKeyBindingUserTemplate t = FindUserTemplate(_editor.ActiveTemplateId);
            if (t == null || !t.IsReadable)
                return;
            bool save = await ShowMessagePopupAsync("Update Preset?", "The key bindings saved in \"" + t.Name
                + "\" will be replaced with your current ones. This cannot be undone.", "Update", "Cancel");
            if (!save || _closing || _popupMode != PopupMode.PresetSave || _editor == null
                || !string.Equals(_editor.ActiveTemplateId, t.Id, StringComparison.Ordinal))
                return;
            try
            {
                TemplateStore.Save(t.Id, _editor.CurrentSnapshot());
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: saving a custom template: " + ex.Message);
                SetPopupMessage("The preset could not be updated: " + ex.Message);
                return;
            }
            RelistAfterWrite();
            PresetSaveOrigin origin = _presetSaveOrigin;
            ClosePopup(false);
            if (origin == PresetSaveOrigin.ClosePrompt)
                ContinueClose();
        }

        /* Deletes a custom template once the player confirms; no undo or redo step names it afterwards. The bindings do
           not change. */
        private async Task ConfirmDeleteTemplateAsync(GHKeyBindingUserTemplate t)
        {
            if (_editor == null || t == null)
                return;
            string message = (t.IsReadable ? "\"" + t.Name + "\"" : "The unreadable preset")
                + " will be deleted from this device. Your current key bindings stay as they are. This cannot be undone.";
            bool delete = await ShowMessagePopupAsync("Delete Preset?", message, "Delete", "Cancel",
                titleColor: GHColors.Red);
            if (!delete || _closing || _popupMode != PopupMode.Templates || _editor == null)
                return;
            string failure = null;
            try
            {
                TemplateStore.Delete(t.Id);
                _editor.ForgetTemplate(t.Id);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: deleting a custom template: " + ex.Message);
                failure = "The preset could not be deleted: " + ex.Message;
            }
            RefreshTemplates(failure);
        }

        /* Writes a copy of a custom template into the archive folder and shares it. On the active template with unsaved
           changes, the player first confirms that the changes are left out. The Presets popup stays open. */
        private async Task ShareUserTemplateAsync(GHKeyBindingUserTemplate t)
        {
            if (_templateFileOperationBusy || _editor == null || t == null || !t.IsReadable
                || _popupMode != PopupMode.Templates)
                return;
            _templateFileOperationBusy = true;
            try
            {
                if (string.Equals(_editor.ActiveTemplateId, t.Id, StringComparison.Ordinal)
                    && !_editor.Matches(t.Snapshot))
                {
                    bool share = await ShowMessagePopupAsync("Share Preset?", "Your unsaved changes are not in the "
                        + "shared file. Update the preset first to include them.", "Share", "Cancel");
                    if (!share || _closing || _popupMode != PopupMode.Templates)
                        return;
                }

                string path;
                try
                {
                    string folder = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                    Directory.CreateDirectory(folder);
                    path = TemplateStore.WriteExportCopy(t.Id, folder);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is InvalidDataException
                    || ex is UnauthorizedAccessException)
                {
                    GHApp.MaybeWriteGHLog("KeyBindingsPage: sharing a custom template: " + ex.Message);
                    SetPopupMessage("The preset could not be shared: " + ex.Message);
                    return;
                }
                await AppUtils.ShareFile(this, path, "GnollHack Key Binding Preset");
            }
            finally
            {
                _templateFileOperationBusy = false;
            }
        }

        private async void TemplateImportButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                AppUtils.PlayButtonClickedSound();
                await ImportTemplatesAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Imports the files the player picks, in order, as new custom templates, and says what happened in the
           Presets popup's message, or in the toast when that popup has closed or changed meanwhile. Nothing is loaded
           or activated. With MaxTemplates custom templates, the Presets popup says so instead. Nothing is imported
           while the custom templates cannot be listed. */
        private async Task ImportTemplatesAsync()
        {
            if (_templateFileOperationBusy || _editor == null || _popupMode != PopupMode.Templates
                || _userTemplatesReadFailed)
                return;
            if (_userTemplates.Count >= GHKeyBindingUserTemplateStore.MaxTemplates)
            {
                SetPopupMessage(TooManyTemplatesText());
                return;
            }
            _templateFileOperationBusy = true;
            try
            {
                /* Any file type: the content decides */
                IEnumerable<FileResult> files = await FilePicker.PickMultipleAsync(new PickOptions
                {
                    PickerTitle = "Import Key Binding Presets"
                });
                if (files == null || _closing || _userTemplatesReadFailed)
                    return;
                List<FileResult> picked = new List<FileResult>();
                foreach (FileResult file in files)
                {
                    if (file != null)
                        picked.Add(file);
                }
                if (picked.Count == 0)
                    return;

                List<string> imported = new List<string>();
                List<KeyValuePair<string, int>> skipped = new List<KeyValuePair<string, int>>();
                List<string> failed = new List<string>();
                List<string> notTemplates = new List<string>();
                int limitRefused = 0;
                foreach (FileResult file in picked)
                {
                    byte[] bytes;
                    try
                    {
                        bytes = await ReadPickedTemplateFileAsync(file);
                    }
                    catch (Exception ex)
                    {
                        GHApp.MaybeWriteGHLog("KeyBindingsPage: reading a picked file: " + ex.Message);
                        if (_closing)
                            return;
                        failed.Add(file.FileName);
                        continue;
                    }
                    if (_closing)
                        return;
                    /* A listing that failed meanwhile leaves nothing to check the limit and the names against */
                    if (_userTemplatesReadFailed)
                        break;

                    List<string> diagnostics = new List<string>();
                    GHKeyBindingImportResult result;
                    try
                    {
                        result = TemplateStore.ImportBytes(bytes, _userTemplates, SystemTemplateNames(), diagnostics);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                        || ex is InvalidOperationException)
                    {
                        GHApp.MaybeWriteGHLog("KeyBindingsPage: importing a custom template: " + ex.Message);
                        result = null;
                    }
                    foreach (string diagnostic in diagnostics)
                        GHApp.MaybeWriteGHLog("KeyBindingsPage: " + diagnostic);
                    if (result == null)
                        failed.Add(file.FileName);
                    else if (result.Failure == GHKeyBindingImportFailure.None && result.Template != null)
                    {
                        imported.Add(result.Template.Name);
                        if (result.SkippedBindings > 0)
                            skipped.Add(new KeyValuePair<string, int>(result.Template.Name, result.SkippedBindings));
                    }
                    else if (result.Failure == GHKeyBindingImportFailure.NotATemplate)
                        notTemplates.Add(file.FileName);
                    else if (result.Failure == GHKeyBindingImportFailure.LimitReached)
                        limitRefused++;
                    else
                        failed.Add(file.FileName);
                }

                string summary = GHKeyBindingImportSummary.Text(imported, skipped, failed, notTemplates, limitRefused);
                if (_popupMode == PopupMode.Templates)
                    RefreshTemplates(string.IsNullOrEmpty(summary) ? null : summary);
                else if (!string.IsNullOrEmpty(summary))
                    ShowToast(summary, false, false);
            }
            finally
            {
                _templateFileOperationBusy = false;
            }
        }

        /* At most MaxImportBytes + 1 bytes of a picked file, so that a larger file is found too large without reading
           all of it */
        private static async Task<byte[]> ReadPickedTemplateFileAsync(FileResult file)
        {
            int limit = GHKeyBindingUserTemplateFile.MaxImportBytes + 1;
            byte[] buffer = new byte[limit];
            int total = 0;
            using (Stream stream = await AppUtils.OpenPickedFileAsync(file))
            {
                if (stream == null)
                    throw new IOException("The file could not be opened.");
                while (total < limit)
                {
                    int read = await stream.ReadAsync(buffer, total, limit - total);
                    if (read <= 0)
                        break;
                    total += read;
                }
            }
            if (total == limit)
                return buffer;
            byte[] bytes = new byte[total];
            Array.Copy(buffer, bytes, total);
            return bytes;
        }

        private void PresetSaveButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenPresetSave(PresetSaveOrigin.Page);
        }

        private void TemplateNewButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenPresetSave(PresetSaveOrigin.Presets);
        }

        /* Null when a new custom template can be written: the custom templates are listed, which this lists them for
           when they have not been, and there are fewer than MaxTemplates; else why not */
        private string NewPresetRefusal()
        {
            string failure;
            if (!EnsureListed(out failure))
                return failure;
            if (_userTemplates.Count >= GHKeyBindingUserTemplateStore.MaxTemplates)
                return TooManyTemplatesText();
            return null;
        }

        /* Shows in the Presets popup why a preset cannot be created, opening the popup when another one is shown; a
           failed listing shows its own reason */
        private void ShowPresetRefusal(string refusal)
        {
            string message = _userTemplatesReadFailed ? null : refusal;
            if (_popupMode == PopupMode.Templates)
                RefreshTemplates(message);
            else
                OpenTemplates(message);
        }

        /* The Save Preset popup, opened from the command row, the Presets popup or the Unsaved Changes popup: a name,
           first free among "My preset", "My preset 2"..., for the current bindings, and, while a readable custom
           template is active, the OR UPDATE card that saves them into it instead. Back shows when it was opened from a
           popup. When no preset can be created, the Presets popup says why; the Unsaved Changes popup disables its
           Save... card for the same reasons, and is shown again. */
        private void OpenPresetSave(PresetSaveOrigin origin)
        {
            if (_editor == null || _openedWithController)
                return;
            string refusal = NewPresetRefusal();
            if (refusal != null)
            {
                if (origin == PresetSaveOrigin.ClosePrompt)
                    OpenUnsavedChanges();
                else
                    ShowPresetRefusal(refusal);
                return;
            }
            string name = GHKeyBindingUserTemplateFile.FirstFreeName(_userTemplates, SystemTemplateNames());
            ShowPopup(PopupMode.PresetSave, "Save Preset", PresetSaveText, true, "Save", "Cancel");
            _presetSaveOrigin = origin;
            PopupEntry.MaxLength = GHKeyBindingUserTemplateFile.MaxNameLength;
            PopupEntry.Placeholder = "Preset name";
            PopupBackButton.IsVisible = origin != PresetSaveOrigin.Page;
            SetButtonDescription(PopupBackButton,
                origin == PresetSaveOrigin.ClosePrompt ? "Back to Unsaved Changes" : "Back to the presets");
            FillPresetSaveList();
            PopupScrollView.IsVisible = PopupListLayout.Children.Count > 0;
            /* After ShowPopup, which clears and focuses the entry */
            PopupEntry.Text = name;
            RefreshNamePopup();
            SelectPopupEntryText();
        }

        /* The OR UPDATE card of the Save Preset popup while a readable custom template is active: its name, and Update,
           enabled while the bindings or the names of their macros differ from the template's, which saves them into it */
        private void FillPresetSaveList()
        {
            bool dark = GHApp.DarkMode;
            PopupListLayout.Children.Clear();
            GHKeyBindingUserTemplate t = FindUserTemplate(_editor != null ? _editor.ActiveTemplateId : null);
            if (t == null || !t.IsReadable)
                return;
            PopupListLayout.Children.Add(CreatePopupCaption("OR UPDATE", dark));
            StackLayout text = new StackLayout();
            text.Spacing = 2;
            text.VerticalOptions = LayoutOptions.Center;
            text.Children.Add(CreateTemplateTitleRow(t.Name, false, dark));
            Label description = new Label();
            description.Text = "Replace its saved key bindings with your current ones.";
            description.FontFamily = "LatoRegular";
            description.FontSize = 13;
            description.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            description.LineBreakMode = LineBreakMode.WordWrap;
            text.Children.Add(description);
            GHFlatButton update = new GHFlatButton();
            update.Text = "Update";
            update.DarkMode = dark;
            update.Icon = GHButtonIcon.Save;
            update.VerticalOptions = LayoutOptions.Center;
            update.IsEnabled = _editor.UpdateWouldChange(t.Snapshot);
            SetButtonDescription(update, "Save your current key bindings to \"" + t.Name + "\"...");
            update.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                RunTemplateConfirmation(ConfirmSaveActiveTemplateAsync);
            };
            PopupListLayout.Children.Add(CreatePopupCard(text, update, dark, false,
                GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(PopupContainer.WidthRequest)));
        }

        /* Selects all of the popup entry's text, so typing replaces it */
        private void SelectPopupEntryText()
        {
            string text = PopupEntry.Text;
            int length = text == null ? 0 : text.Length;
            // WORKAROUND(WA-AVALONIA-0028): ACM's entry does not report caret moves back to the Entry
            PopupEntry.SelectionLength = 0;
            PopupEntry.CursorPosition = 0;
            PopupEntry.SelectionLength = length;
        }

        private static string TooManyTemplatesText()
        {
            return "You can have at most " + GHKeyBindingUserTemplateStore.MaxTemplates.ToString(CultureInfo.InvariantCulture)
                + " presets of your own. Delete one first.";
        }

        /* The name popups: Save, Create or Rename is enabled while the name is valid, and the message says what is
           wrong with it */
        private void RefreshNamePopup()
        {
            bool rename = _popupMode == PopupMode.TemplateRename;
            string trimmed;
            string message = ValidateTemplateName(PopupEntry.Text, rename ? _renameTemplateId : null, out trimmed);
            PopupOkButton.IsEnabled = message == null;
            string valid = rename ? RenameTemplateText
                : _popupMode == PopupMode.PresetDuplicate ? DuplicatePresetText() : PresetSaveText;
            SetPopupMessage(message ?? valid);
        }

        /* The name a new preset is given in the Save Preset or Duplicate Preset popup, or null when it is refused: the
           popup then shows why and stays open */
        private string ValidNewPresetName()
        {
            string trimmed;
            string invalid = ValidateTemplateName(PopupEntry.Text, null, out trimmed);
            if (invalid != null)
            {
                PopupOkButton.IsEnabled = false;
                SetPopupMessage(invalid);
                return null;
            }
            if (_userTemplates.Count >= GHKeyBindingUserTemplateStore.MaxTemplates)
            {
                SetPopupMessage(TooManyTemplatesText());
                return null;
            }
            return trimmed;
        }

        /* Writes a new custom template with the snapshot, loads it as one edit, which makes it active, and lists the
           templates again. Null with the edit's result on success, else the failure to show; a refused load deletes
           the file again. */
        private string CreatePreset(string name, GHKeyBindingSnapshot snapshot, List<string> notes,
            bool replaceDifferingMacros, out GHKeyBindingEditResult result)
        {
            result = null;
            GHKeyBindingUserTemplate t;
            try
            {
                t = TemplateStore.Create(name, snapshot);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: creating a custom template: " + ex.Message);
                return "The preset could not be saved: " + ex.Message;
            }

            GHKeyBindingEditResult loaded = _editor.LoadSnapshot(t.Snapshot, t.Id, notes, replaceDifferingMacros);
            if (!loaded.Succeeded)
            {
                try
                {
                    TemplateStore.Delete(t.Id);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("KeyBindingsPage: deleting a refused custom template: " + ex.Message);
                }
                return loaded.RefusalReason ?? "The preset could not be loaded.";
            }
            RelistAfterWrite();
            result = loaded;
            return null;
        }

        /* Save in the Save Preset popup: writes the current bindings as a new preset and makes it active as one edit,
           then closes the popup, and the screen too when the popup was opened from the Unsaved Changes popup. A
           failure is shown in the popup, which stays open. */
        private void SavePreset(bool playSound)
        {
            if (_popupMode != PopupMode.PresetSave || _editor == null)
                return;
            string name = ValidNewPresetName();
            if (name == null)
                return;
            GHKeyBindingEditResult result;
            string failure = CreatePreset(name, _editor.CurrentSnapshot(), null, false, out result);
            if (failure != null)
            {
                SetPopupMessage(failure);
                return;
            }
            PresetSaveOrigin origin = _presetSaveOrigin;
            ClosePopup(playSound);
            ApplyResult(result, default(GHKeyIdentity), false);
            if (origin == PresetSaveOrigin.ClosePrompt)
                ContinueClose();
        }

        /* The Duplicate Preset popup's message: it also says that the copy replaces the current bindings while they
           differ from the active preset, or no preset is active */
        private string DuplicatePresetText()
        {
            string name;
            return ActivePresetMatches(out name) ? PresetDuplicateText : PresetDuplicateText + PresetDuplicateReplacesText;
        }

        /* The Duplicate Preset popup for a system template, with the Shift moves far choice its card has now, or for a
           readable custom template: a name, first free among "<name> copy", "<name> copy 2"... When no preset can be
           created, the Presets popup says why. */
        private void OpenDuplicatePreset(GHKeyBindingTemplate system, GHKeyBindingUserTemplate user)
        {
            if (_editor == null || _openedWithController || _popupMode != PopupMode.Templates)
                return;
            if (system == null && (user == null || !user.IsReadable))
                return;
            string refusal = NewPresetRefusal();
            if (refusal != null)
            {
                ShowPresetRefusal(refusal);
                return;
            }
            bool shiftMovesFar = _templateShiftMovesFar;
            string source = system != null ? system.DisplayName : user.Name;
            string name = GHKeyBindingUserTemplateFile.FirstFreeCopyName(source, _userTemplates, SystemTemplateNames());
            ShowPopup(PopupMode.PresetDuplicate, "Duplicate Preset", DuplicatePresetText(), true, "Create", "Cancel");
            _duplicateSystem = system;
            _duplicateUser = system == null ? user : null;
            _duplicateShiftMovesFar = shiftMovesFar;
            SetPopupHeader(null, source);
            PopupEntry.MaxLength = GHKeyBindingUserTemplateFile.MaxNameLength;
            PopupEntry.Placeholder = "Preset name";
            PopupBackButton.IsVisible = true;
            SetButtonDescription(PopupBackButton, "Back to the presets");
            PopupScrollView.IsVisible = false;
            /* After ShowPopup, which clears and focuses the entry */
            PopupEntry.Text = name;
            RefreshNamePopup();
            SelectPopupEntryText();
        }

        /* Create in the Duplicate Preset popup: writes the copy as a new preset and makes it active as one edit, like
           Apply, and closes the popup. A system template is copied as applied to empty layers; a custom template as
           saved, not with the current bindings, after asking which versions of differing macros to use. A failure is shown
           in the popup, which stays open. */
        private async Task DuplicatePresetAsync(bool playSound)
        {
            if (_popupMode != PopupMode.PresetDuplicate || _editor == null)
                return;
            string name = ValidNewPresetName();
            if (name == null)
                return;
            List<string> notes = new List<string>();
            GHKeyBindingSnapshot snapshot;
            bool replaceMacros = false;
            if (_duplicateSystem != null)
            {
                GHKeyBindingTemplateOptions options = new GHKeyBindingTemplateOptions();
                options.ShiftMovesFar = _duplicateShiftMovesFar;
                options.Mac = _isMac;
                try
                {
                    snapshot = _editor.SnapshotFromBuiltIn(_duplicateSystem, options, _layout, notes);
                }
                catch (InvalidOperationException ex)
                {
                    SetPopupMessage(ex.Message);
                    return;
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                    SetPopupMessage("The preset could not be saved: " + ex.Message);
                    return;
                }
            }
            else if (_duplicateUser != null && _duplicateUser.IsReadable)
            {
                GHKeyBindingUserTemplate source = _duplicateUser;
                snapshot = source.Snapshot;
                List<GHMacro> differing = _editor.DifferingMacros(snapshot);
                if (differing.Count > 0)
                {
                    replaceMacros = await AskUsePresetMacrosAsync(source.Name, differing);
                    if (_closing || _editor == null || _popupMode != PopupMode.PresetDuplicate
                        || !ReferenceEquals(source, _duplicateUser))
                        return;
                }
            }
            else
            {
                return;
            }

            GHKeyBindingEditResult result;
            string failure = CreatePreset(name, snapshot, notes, replaceMacros, out result);
            if (failure != null)
            {
                SetPopupMessage(failure);
                return;
            }
            ClosePopup(playSound);
            ApplyResult(result, default(GHKeyIdentity), false);
        }

        /* The Rename Template popup: the name, selected, so typing replaces it */
        private void OpenRenameTemplate(GHKeyBindingUserTemplate t)
        {
            if (_editor == null || _openedWithController || t == null || !t.IsReadable
                || _popupMode != PopupMode.Templates)
                return;
            ShowPopup(PopupMode.TemplateRename, "Rename Preset", RenameTemplateText, true, "Rename", "Cancel");
            _renameTemplateId = t.Id;
            SetPopupHeader(null, t.Name);
            PopupEntry.MaxLength = GHKeyBindingUserTemplateFile.MaxNameLength;
            PopupEntry.Placeholder = "Preset name";
            PopupScrollView.IsVisible = false;
            /* After ShowPopup, which clears and focuses the entry */
            PopupEntry.Text = t.Name;
            RefreshNamePopup();
            SelectPopupEntryText();
        }

        /* Renames the template and returns to the Presets popup, which shows a failure; the template's own name in
           any letter case is valid, and an unchanged name writes nothing */
        private void RenameTemplate(bool playSound)
        {
            if (_popupMode != PopupMode.TemplateRename || _editor == null)
                return;
            string id = _renameTemplateId;
            string trimmed;
            string invalid = ValidateTemplateName(PopupEntry.Text, id, out trimmed);
            if (invalid != null)
            {
                PopupOkButton.IsEnabled = false;
                SetPopupMessage(invalid);
                return;
            }
            if (playSound)
                AppUtils.PlayButtonClickedSound();
            string failure = null;
            GHKeyBindingUserTemplate t = FindUserTemplate(id);
            if (t == null || !string.Equals(t.Name, trimmed, StringComparison.Ordinal))
            {
                try
                {
                    TemplateStore.Rename(id, trimmed);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("KeyBindingsPage: renaming a custom template: " + ex.Message);
                    failure = "The preset could not be renamed: " + ex.Message;
                }
            }
            OpenTemplates(failure);
        }

        private string SelectedLayoutName()
        {
            GHKeyboardLayout layout = _layoutChoiceIndex >= 0 && _layoutChoiceIndex < _layoutChoices.Count ? _layoutChoices[_layoutChoiceIndex] : _detectedLayout;
            return layout != null ? layout.DisplayName : "this layout";
        }

        /* Removes the characters learned for the selected layout and shows the layout's own again */
        private void ForgetLearnedKeys()
        {
            string id = _overrides != null ? _overrides.LayoutId : null;
            ClosePopup(true);
            if (id == null)
                return;
            try
            {
                Preferences.Remove(LearnedLayoutPreferencePrefix + id);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: forgetting learned keys: " + ex.Message);
            }
            ApplyLayoutChoice(_layoutChoiceIndex);
            BuildLayerButtons();
            RebuildStates();
            RefreshDetails();
        }

        /* Back in the Save Preset and Duplicate Preset popups goes where Cancel goes; elsewhere it opens the Presets
           popup */
        private void PopupBackButton_Clicked(object sender, EventArgs e)
        {
            if (_popupMode == PopupMode.PresetSave || _popupMode == PopupMode.PresetDuplicate)
            {
                CancelPopup(true);
                return;
            }
            AppUtils.PlayButtonClickedSound();
            OpenTemplates();
        }

        /* ---------- Saving and closing ---------- */

        /* Save with a failure shown in the toast */
        private bool Save()
        {
            string error;
            if (TrySave(out error))
                return true;
            ShowToast("The key bindings could not be saved: " + error, false, false);
            return false;
        }

        /* Writes the changed files and the Default Vi-Keys setting and puts the macros and the frontend key map in use;
           writes nothing when nothing changed. The two binding files are written together, so after a failure both
           layers still need saving and the files match as before; macros.gnh is written before them. A failure is
           logged and its reason returned; nothing is shown. */
        private bool TrySave(out string error)
        {
            error = null;
            if (_editor == null || !_editor.NeedsSave)
                return true;
            try
            {
                string newline = Environment.NewLine;
                bool engineChanged = _editor.EngineLayerChanged;
                bool frontendChanged = _editor.FrontendLayerChanged;
                bool macrosChanged = _editor.MacrosChanged;
                GHKeyBindingFile.WriteFiles(GHApp.KeyBindingsFilePath, engineChanged ? _editor.EngineBindings : null,
                    _keyBindingsNeedsBackup ? GHApp.KeyBindingsFilePath + GHKeyBindingFile.BackupSuffix : null,
                    GHApp.KeymapFilePath, frontendChanged ? _editor.FrontendEntries : null,
                    _keymapNeedsBackup ? GHApp.KeymapFilePath + GHKeyBindingFile.BackupSuffix : null,
                    GHApp.MacrosFilePath, macrosChanged ? _editor.Macros : null,
                    _macrosNeedsBackup ? GHApp.MacrosFilePath + GHKeyBindingFile.BackupSuffix : null, newline);
                /* Before the key map, whose entries name the macros */
                if (macrosChanged)
                {
                    _macrosNeedsBackup = false;
                    _editor.MarkMacrosSaved();
                    GHApp.ApplyMacros(_editor.Macros);
                }
                if (engineChanged)
                {
                    _keyBindingsNeedsBackup = false;
                    _editor.MarkEngineSaved();
                }
                if (frontendChanged)
                {
                    _keymapNeedsBackup = false;
                    _editor.MarkFrontendSaved();
                    GHApp.ApplyKeyMap(GHKeyMapResolver.Create(_editor.FrontendEntries));
                }
                if (_editor.DefaultViKeysChanged)
                {
                    GHApp.DefaultVIKeys = _editor.DefaultViKeys;
                    Preferences.Set("DefaultVIKeys", _editor.DefaultViKeys);
                }
                if (_editor.ActiveTemplateChanged)
                    Preferences.Set(ActiveTemplatePreferenceKey, _editor.ActiveTemplateId ?? "");
                _editor.MarkSaved();
                return true;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: saving failed: " + ex.Message);
                error = ex.Message;
                return false;
            }
        }

        /* ISavesOnAppExit: the app exits with the screen open; a failure is logged and nothing is asked */
        public void SaveOnAppExit()
        {
            try
            {
                if (_editor == null || !_editor.NeedsSave)
                    return;
                string error;
                if (!TrySave(out error))
                    GHApp.MaybeWriteGHLog("KeyBindingsPage: the key bindings were not saved as the app exited");
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: saving as the app exited: " + ex.Message);
            }
        }

        private void DoneButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            SaveAndClose();
        }

        /* Saves and closes; asks first when ShouldAskBeforeClose */
        private void SaveAndClose()
        {
            try
            {
                if (_closing)
                    return;
                if (IsInPagePopupOpen)
                    ClosePopup(false);
                if (ShouldAskBeforeClose())
                {
                    OpenUnsavedChanges();
                    return;
                }
                ContinueClose();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Whether Close asks before closing: the bindings differ from those the screen opened with and from the
           active template's, or no template is active. Changed macros without a key are saved without asking. Never while the
           app exits, while a controller is in use or while editing waits for a keyboard. */
        private bool ShouldAskBeforeClose()
        {
            if (_closingForAppExit || GHGamepadService.IsActive || _openedWithController || _editor == null)
                return false;
            if (!_editor.ChangedSinceOpened || _editor.Matches(_openedSnapshot))
                return false;
            string name;
            return !ActivePresetMatches(out name);
        }

        /* The Unsaved Changes popup: Close keeps the changed bindings in use, Go Back returns to the screen, and
           two cards: Save... opens the Save Preset popup, disabled with the reason as its text when no preset can be
           created, and Discard puts back the bindings the screen opened with and closes */
        private void OpenUnsavedChanges()
        {
            if (_editor == null || _closing)
            {
                if (IsInPagePopupOpen)
                    ClosePopup(false);
                return;
            }
            string refusal = NewPresetRefusal();
            string activeName;
            ActivePresetMatches(out activeName);
            string message = activeName != null
                ? "Your key bindings differ from \"" + activeName + "\". Close keeps them in use as \""
                    + ModifiedName(activeName) + "\"."
                : "Your key bindings are not saved in a preset. Close keeps them in use.";
            ShowPopup(PopupMode.UnsavedChanges, "Unsaved Changes", message, false, "Close", "Go Back");
            bool dark = GHApp.DarkMode;
            bool below = GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(PopupContainer.WidthRequest);

            GHFlatButton save = new GHFlatButton();
            save.Text = "Save...";
            save.DarkMode = dark;
            save.Icon = GHButtonIcon.Save;
            save.VerticalOptions = LayoutOptions.Center;
            save.IsEnabled = refusal == null;
            SetButtonDescription(save, "Save your key bindings as a preset...");
            save.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                OpenPresetSave(PresetSaveOrigin.ClosePrompt);
            };
            PopupListLayout.Children.Add(CreatePopupCard(CreatePromptCardText("Save as a preset",
                refusal ?? "Keeps your changes under a name of your own.", dark), save, dark, false, below));

            GHFlatButton discard = new GHFlatButton();
            discard.Text = "Discard";
            discard.DarkMode = dark;
            discard.Icon = GHButtonIcon.Revert;
            discard.VerticalOptions = LayoutOptions.Center;
            SetButtonDescription(discard, "Discard your changes and close");
            discard.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                DiscardAndClose();
            };
            PopupListLayout.Children.Add(CreatePopupCard(CreatePromptCardText("Discard changes",
                "Puts back the key bindings and macros you had when you opened this screen. Changes to your presets "
                + "themselves are kept.", dark), discard, dark, false, below));
        }

        /* A card's text in the Unsaved Changes popup: the title in bold and the description under it */
        private static View CreatePromptCardText(string title, string description, bool dark)
        {
            StackLayout text = new StackLayout();
            text.Spacing = 2;
            text.VerticalOptions = LayoutOptions.Center;
            text.Children.Add(CreateTemplateTitleRow(title, false, dark));
            Label descriptionLabel = new Label();
            descriptionLabel.Text = description;
            descriptionLabel.FontFamily = "LatoRegular";
            descriptionLabel.FontSize = 13;
            descriptionLabel.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            descriptionLabel.LineBreakMode = LineBreakMode.WordWrap;
            text.Children.Add(descriptionLabel);
            return text;
        }

        /* Discard in the Unsaved Changes popup: puts back the bindings, the macros and the active template the screen
           opened with, shows them, and saves and closes; when saving fails and the player keeps editing, the screen
           shows what it opened with */
        private void DiscardAndClose()
        {
            if (_popupMode != PopupMode.UnsavedChanges || _editor == null)
                return;
            ClosePopup(false);
            _editor.RestoreOpened();
            HideToast();
            RefreshAll();
            ContinueClose();
        }

        /* Saves and closes; when saving fails, the player chooses between editing on and closing without saving */
        private async void ContinueClose()
        {
            try
            {
                if (_closing)
                    return;
                _closing = true;
                DoneButton.IsEnabled = false;
                if (IsInPagePopupOpen)
                    ClosePopup(false);
                string error;
                if (!TrySave(out error))
                {
                    /* Dismissing the message keeps the screen open */
                    bool discard = await AppUtils.DisplayMessageBox(this, "Key Bindings Not Saved",
                        "Your key bindings could not be saved: " + error, "Close Without Saving", "Go Back");
                    if (_closingForAppExit)
                        return;
                    if (!discard)
                    {
                        _closing = false;
                        DoneButton.IsEnabled = true;
                        return;
                    }
                }
                await PopPageAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                if (!_closingForAppExit && !_popping)
                {
                    _closing = false;
                    DoneButton.IsEnabled = true;
                }
            }
        }

        /* The app exits: open popups close unanswered, the edits are saved once and the screen closes without asking */
        private async void CloseForAppExit()
        {
            try
            {
                if (_closingForAppExit)
                    return;
                _closingForAppExit = true;
                _closing = true;
                DoneButton.IsEnabled = false;
                if (MessagePopup.IsPopupOpen)
                    MessagePopup.ClosePopup();
                if (IsInPagePopupOpen)
                    ClosePopup(false);
                SaveOnAppExit();
                await PopPageAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Pops the screen once; a second request while the pop is in flight does nothing */
        private async Task PopPageAsync()
        {
            if (_popping)
                return;
            _popping = true;
            await GHApp.PopModalPageAsync();
        }

        /* Escape outside a capture: the popups first, then the search dropdown, then the screen. While GHApp closes
           the pages for the app's exit the screen closes at once, saving once and asking nothing. */
        public void ClosePage()
        {
            bool forAppExit = GHApp.ClosingModalPagesForExit;
            Action close = () =>
            {
                try
                {
                    if (forAppExit)
                        CloseForAppExit();
                    else if (MessagePopup.IsPopupOpen)
                        MessagePopup.ClosePopup();
                    else if (IsInPagePopupOpen)
                        CancelPopup(true);
                    else if (_dropdownOpen)
                        CloseDropdown();
                    else
                        SaveAndClose();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
            /* PopAllModalPagesAboveGamePageAsync relies on the close for the app's exit running at once; any other close
               runs after the key that asked for it, which on Windows arrives in the keyboard hook */
            if (forAppExit)
                MainThread.BeginInvokeOnMainThread(close);
            else
                PostToUiThread(close);
        }

        private Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
                MessagePopup.ClosePopup();
            else if (IsInPagePopupOpen)
                CancelPopup(false);
            else if (_dropdownOpen)
                CloseDropdown();
            else
                SaveAndClose();
            return Task.FromResult(false);
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            GHApp.ModifiersChanged += GHApp_ModifiersChanged;
            if (_keyboardView == null)
            {
                _keyboardView = new GHKeyboardView();
                InvalidateLayout();
            }
            _windowActive = true;
#if GNH_MAUI
            Window window = Window;
            if (window != null)
            {
                window.Stopped += Window_Stopped;
                window.Activated += Window_Activated;
                window.Deactivated += Window_Deactivated;
            }
#endif
            _gamepadNavigator.Attach();
            if (_editor != null)
                GHKeyBindingCommandText.Macros = _editor.Macros;
            if (!_mainShown)
                ShowMainGridLater();
            if (!_contentShown)
                ShowContentLater();
            if (_keyboardRepaintPending)
                InvalidateKeyboard();
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            GHApp.ModifiersChanged -= GHApp_ModifiersChanged;
#if GNH_MAUI
            Window window = Window;
            if (window != null)
            {
                window.Stopped -= Window_Stopped;
                window.Activated -= Window_Activated;
                window.Deactivated -= Window_Deactivated;
            }
#endif
            _gamepadNavigator.Detach();
            GHKeyBindingCommandText.Macros = null;
            GHKeyboardView view = _keyboardView;
            _keyboardView = null;
            _viewLayout = null;
            ClearLayoutCache();
            if (view != null)
                view.Dispose();
        }

#if GNH_MAUI
        /* The app goes to the background: the edits so far are saved */
        private void Window_Stopped(object sender, EventArgs e)
        {
            try
            {
                Save();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
#endif

        /* ---------- Keyboard ---------- */

        private bool IsTextBoxFocused
        {
            get
            {
                return SearchEntry.IsFocused || (PopupEntryBox.IsVisible && PopupEntry.IsFocused) || IsMacroCountFocused;
            }
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (_editor == null)
                return false;
            if (_popupMode == PopupMode.Capture)
            {
                if (key == 27 && !isCtrl && !isMeta)
                {
                    ClosePopup(true);
                    return true;
                }
                /* Ctrl+M and Ctrl+J have these codes too */
                if ((key == '\r' || key == '\n') && !isCtrl && !_capturedKey.IsEmpty && PopupOkButton.IsEnabled)
                {
                    AssignCaptured();
                    return true;
                }
                GHKeyIdentity id = GHApp.CurrentKeyIdentity;
                if (id.IsEmpty)
                    id = GHKeyIdentity.FromCharacter(key, isCtrl, isMeta, GHApp.ShiftDown, _capturePhysicalKey);
                _capturePhysicalKey = GHPhysicalKey.None;
                OnCaptured(id);
                return true;
            }
            if (key == 27)
            {
                ClosePage();
                return true;
            }
            if (IsTextBoxFocused)
                return false;
            /* A picker with the native focus would select an item by a typed character */
            if (key > ' ' && !isCtrl && !isMeta)
                return true;
            if (IsInPagePopupOpen)
                return false;
            if (key == 26 || (isCtrl && (key == 'z' || key == 'Z')))
            {
                PostKeyAction(DoUndo);
                return true;
            }
            if (key == 25 || (isCtrl && (key == 'y' || key == 'Y')))
            {
                PostKeyAction(DoRedo);
                return true;
            }
            if ((key == '\r' || key == '\n') && _focusKey != GHPhysicalKey.None && !_dropdownOpen)
            {
                PostOpenActionPicker();
                return true;
            }
            return false;
        }

        /* Runs a key's action once the key has been handled. On Windows keys arrive in the keyboard hook, which must
           return quickly; actions run in the order of the keys. */
        private void PostKeyAction(Action action)
        {
            PostToUiThread(() =>
            {
                if (_closing)
                    return;
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
        }

        /* A repeated Enter does not open the picker twice */
        private void PostOpenActionPicker()
        {
            PostKeyAction(() =>
            {
                if (!IsInPagePopupOpen)
                    OpenActionPickerForSelectedKey();
            });
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            if (_editor == null)
            {
                if (key == GHSpecialKey.Escape)
                {
                    ClosePage();
                    return true;
                }
                return false;
            }
            if (_popupMode == PopupMode.Capture)
            {
                if (key == GHSpecialKey.Escape && !isCtrl && !isMeta)
                {
                    ClosePopup(true);
                    return true;
                }
                if (key == GHSpecialKey.Enter && !_capturedKey.IsEmpty && PopupOkButton.IsEnabled)
                {
                    AssignCaptured();
                    return true;
                }
                GHKeyIdentity id = GHApp.CurrentKeyIdentity;
                if (id.IsEmpty)
                    id = GHApp.KeyIdentityOfSpecialKey(key, isCtrl, isMeta, isShift, _capturePhysicalKey);
                _capturePhysicalKey = GHPhysicalKey.None;
                OnCaptured(id);
                return true;
            }
            if (key == GHSpecialKey.Escape)
            {
                ClosePage();
                return true;
            }
            if (IsInPagePopupOpen)
            {
                if (IsPickerPopup)
                {
                    if (key == GHSpecialKey.Enter && !PopupEntry.IsFocused)
                    {
                        PostKeyAction(() => AssignPickerSelection(true));
                        return true;
                    }
                    if ((key == GHSpecialKey.Up || key == GHSpecialKey.Down) && !isCtrl && !isMeta)
                    {
                        int delta = key == GHSpecialKey.Up ? -1 : 1;
                        PostKeyAction(() => MovePickerSelection(delta));
                        return true;
                    }
                }
                return false;
            }
            if (IsTextBoxFocused)
                return false;
            if (isCtrl && !isMeta && key == GHSpecialKey.Z)
            {
                PostKeyAction(DoUndo);
                return true;
            }
            if (isCtrl && !isMeta && key == SpecialKeyY)
            {
                PostKeyAction(DoRedo);
                return true;
            }
            if (!isCtrl && !isMeta && !isShift && _dropdownOpen)
            {
                /* With the search dropdown open and its box not focused, the arrows and Enter do nothing. They count as
                   handled, because a picker that has the native focus would change its selection on them. */
                switch (key)
                {
                case GHSpecialKey.Left:
                case GHSpecialKey.Right:
                case GHSpecialKey.Up:
                case GHSpecialKey.Down:
                case GHSpecialKey.Enter:
                    return true;
                default:
                    return false;
                }
            }
            if (!isCtrl && !isMeta && !isShift)
            {
                switch (key)
                {
                case GHSpecialKey.Left: PostKeyAction(() => MoveFocus(-1, 0)); return true;
                case GHSpecialKey.Right: PostKeyAction(() => MoveFocus(1, 0)); return true;
                case GHSpecialKey.Up: PostKeyAction(() => MoveFocus(0, -1)); return true;
                case GHSpecialKey.Down: PostKeyAction(() => MoveFocus(0, 1)); return true;
                case GHSpecialKey.Enter:
                    if (_focusKey != GHPhysicalKey.None)
                    {
                        PostOpenActionPicker();
                        return true;
                    }
                    return false;
                default:
                    break;
                }
            }
            return false;
        }

        /* Every physical key: modifiers update the shown layer through GHApp.ModifiersChanged; the first key from a
           keyboard enables editing on a screen opened with a controller; a character teaches the layout what the key
           types; while capturing, a named key is taken here and a character key from the key press that follows, whose
           identity is the one play receives */
        public bool HandlePhysicalKey(GHPhysicalKey key, bool isDown, string text)
        {
            if (_editor == null || !isDown)
                return false;
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return false;

            bool shift = GHApp.ShiftDown;
            bool ctrl = GHApp.CtrlDown;
            bool alt = GHApp.AltDown;
            bool capsLock = GHApp.CapsLockOn;
            PostKeyAction(() =>
            {
                EnableEditingFromKeyboard(key);
                LearnKey(key, text, shift, ctrl, alt, capsLock);
            });

            if (_popupMode != PopupMode.Capture)
                return false;
            if (key == GHPhysicalKey.Escape)
                return false;
            if ((key == GHPhysicalKey.Enter || key == GHPhysicalKey.NumpadEnter) && !_capturedKey.IsEmpty && PopupOkButton.IsEnabled)
            {
                AssignCaptured();
                return true;
            }
            GHNamedKey named = GHKeyIdentity.NamedKeyOf(key);
            if (named != GHNamedKey.None)
            {
                GHKeyModifiers mods = GHKeyModifiers.None;
                if (shift)
                    mods |= GHKeyModifiers.Shift;
                if (ctrl)
                    mods |= GHKeyModifiers.Ctrl;
                if (alt)
                    mods |= GHKeyModifiers.Alt;
                OnCaptured(GHKeyIdentity.FromNamed(named, mods, key));
                return true;
            }
            if (GHPhysicalKeys.IsAlphanumericBlock(key))
            {
                _capturePhysicalKey = key;
                return false;
            }
            OnCaptured(GHKeyIdentity.From(key, text, shift, ctrl, alt));
            return true;
        }

        /* A screen opened with a controller allows editing from the first key of a real keyboard. Keys typed on the
           on-screen keyboard the controller opened do not count, nor do the grip keys of the gamepad key bridge, which
           the Avalonia keyboard hook gives to the controller before they reach a page. */
        private void EnableEditingFromKeyboard(GHPhysicalKey key)
        {
            if (!_openedWithController || _editor == null || _closing)
                return;
            if (GHScreenKeyboard.IsShown || IsGamepadBridgeKey(key))
                return;
            _openedWithController = false;
            SetEditingAvailable(true);
            ShowLayoutNote();
            RefreshAll();
        }

        private static bool IsGamepadBridgeKey(GHPhysicalKey key)
        {
            if (!GHGamepadKeyMap.BridgeActive)
                return false;
            foreach (GHKeyIdentity id in GHGamepadKeyMap.BridgeKeys)
            {
                if (id.PhysicalKey == key)
                    return true;
            }
            return false;
        }

        /* Learned characters belong to the keyboard in use, so they are learned only while the selected layout is the
           detected one. iOS does not report the layout, and its detected layout is a guess; there they are learned only
           for a layout the player chose. Linux and macOS learn nothing: their readers give every level of the live
           layout, and a key press there does not tell AltGr or Option from no modifier. */
        private bool CanLearnLayout()
        {
            if (!UsesLearnedKeys)
                return false;
            if (GHApp.IsiOS)
                return _layoutChoiceIndex > 0;
            GHKeyboardLayout selected = _layoutChoiceIndex >= 0 && _layoutChoiceIndex < _layoutChoices.Count ? _layoutChoices[_layoutChoiceIndex] : null;
            return selected != null && _detectedLayout != null
                && string.Equals(selected.Id ?? "", _detectedLayout.Id ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /* Stores what a character key typed on its level when it differs from the selected layout; nothing while Caps
           Lock is on, where the platform reports it, nor a letter that is what Caps Lock makes of the shown one. The
           modifiers and Caps Lock are those of the key press. */
        private void LearnKey(GHPhysicalKey key, string text, bool shift, bool ctrl, bool alt, bool capsLock)
        {
            if (capsLock)
                return;
            if (_layout == null || _overrides == null || string.IsNullOrEmpty(text) || !GHPhysicalKeys.IsAlphanumericBlock(key)
                || key == GHPhysicalKey.Space)
                return;
            if (!CanLearnLayout())
                return;
            if (char.IsControl(text[0]) || text.Length > 2)
                return;
            bool altGr = (ctrl && alt) || (_isMac && alt && !ctrl);
            if ((ctrl || alt) && !altGr)
                return;
            GHKeyboardLevel level = GHKeyboardLayout.LevelOf(shift, altGr);
            if (string.Equals(_layout.GetText(key, level), text, StringComparison.Ordinal))
                return;
            if (_layout.IsCapsLockVariant(key, level, text))
                return;
            if (!_overrides.Set(key, level, text))
                return;
            try
            {
                Preferences.Set(LearnedLayoutPreferencePrefix + _overrides.LayoutId, _overrides.Serialize());
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: storing a learned key: " + ex.Message);
            }
            _layout = _layout.WithOverrides(_overrides);
            RebuildStates();
        }

        /* ---------- Controller ---------- */

        /* The main layer holds Close, and B closes an open search dropdown, else saves and closes; an open popup's
           Cancel closes it with B, or returns from a macro popup as Escape does */
        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(DoneButton);
            main.SetInitialFocus(DoneButton);
            main.Back = () =>
            {
                if (_dropdownOpen)
                    CloseDropdown();
                else
                    SaveAndClose();
                return true;
            };

            GHGamepadPageNavigator.Layer popup = _gamepadNavigator.AddOverlay(() => PopupGrid.IsVisible);
            popup.AddButton(PopupOkButton);
            popup.AddButton(PopupCancelButton);
            popup.HorizontalMoves = true;
            popup.SetInitialFocus(PopupCancelButton);
            popup.Back = () =>
            {
                if (IsMacroPopup)
                    CancelPopup(true);
                else
                    ClosePopup(true);
                return true;
            };
            PopupGrid.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(PopupGrid.IsVisible))
                    _gamepadNavigator.RefreshVisuals();
            };
            main.FocusInitial();
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            return _gamepadNavigator.HandleButton(e);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        /* IMessagePopupPage: the message box only; the in-page popups take their keys through the page */
        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        void IMessagePopupPage.ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
        /* The keyboard under the message box keeps its layer until the box closes */
        public async Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false)
        {
            bool result = await MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
            if (!_closing)
                SyncShownLayer();
            return result;
        }
    }

    /* The shown rows of the action list; ReplaceAll changes them with one Reset notification */
    public sealed class KeyBindingsItemCollection : ObservableCollection<KeyBindingsListItem>
    {
        public void ReplaceAll(IEnumerable<KeyBindingsListItem> items)
        {
            CheckReentrancy();
            Items.Clear();
            if (items != null)
            {
                foreach (KeyBindingsListItem item in items)
                    Items.Add(item);
            }
            OnPropertyChanged(new PropertyChangedEventArgs("Count"));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    /* A row of the action list: a category header or an action with its keys */
    public sealed class KeyBindingsListItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        private bool _isCollapsed;
        private bool _isBanded;
        private readonly List<GHKeyTarget> _targets = new List<GHKeyTarget>();

        public event PropertyChangedEventHandler PropertyChanged;

        public bool IsHeader { get; private set; }
        public GHKeyBindingCategory Category { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public GHKeyTarget Target { get; private set; }
        public string KeysText { get; private set; }
        public string DefaultKeysText { get; private set; }
        public bool IsChanged { get; private set; }
        public List<string> Chips { get; private set; }
        /* The keys of the first chips, in order; an "(internal)" chip after them has none */
        public List<GHKeyIdentity> ChipKeys { get; private set; }

        /* The row's action and the actions shown with it */
        public IReadOnlyList<GHKeyTarget> Targets { get { return _targets; } }

        private string _searchText;

        private KeyBindingsListItem()
        {
            KeysText = "";
            DefaultKeysText = "";
            Chips = new List<string>();
            ChipKeys = new List<GHKeyIdentity>();
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value)
                    return;
                _isSelected = value;
                RaisePropertyChanged(nameof(IsSelected));
            }
        }

        /* An action row drawn with the alternating band */
        public bool IsBanded
        {
            get { return _isBanded; }
            set
            {
                if (_isBanded == value)
                    return;
                _isBanded = value;
                RaisePropertyChanged(nameof(IsBanded));
            }
        }

        /* A header whose category's rows are hidden */
        public bool IsCollapsed
        {
            get { return _isCollapsed; }
            set
            {
                if (_isCollapsed == value)
                    return;
                _isCollapsed = value;
                RaisePropertyChanged(nameof(IsCollapsed));
            }
        }

        public static KeyBindingsListItem ForHeader(GHKeyBindingCategory category)
        {
            KeyBindingsListItem item = new KeyBindingsListItem();
            item.IsHeader = true;
            item.Category = category;
            item.Title = GHKeyBindingCommandText.CategoryDisplayName(category);
            return item;
        }

        public static KeyBindingsListItem ForAction(GHKeyTarget target, GHKeyBindingCatalog catalog, bool mac, List<GHKeyTarget> also,
            string description = null)
        {
            KeyBindingsListItem item = new KeyBindingsListItem();
            item.Target = target;
            item._targets.Add(target);
            if (also != null)
                item._targets.AddRange(also);
            item.Category = GHKeyBindingCommandText.ActionCategory(target, catalog);
            item.Title = GHKeyBindingCommandText.ActionDisplayName(target, mac);
            item.Description = description;
            string name = target.Kind == GHKeyTargetKind.Name ? target.Name : "";
            item._searchText = (item.Title + " " + name + " " + (description ?? "")).ToLowerInvariant();
            return item;
        }

        /* A macro's row: its name, its steps as the description, and a search text that also has the engine names of its
           commands */
        public static KeyBindingsListItem ForMacro(GHMacro macro, bool mac)
        {
            KeyBindingsListItem item = new KeyBindingsListItem();
            item.Target = macro.Target;
            item._targets.Add(macro.Target);
            item.Category = GHKeyBindingCategory.Macros;
            item.Title = macro.Name;
            item.Description = macro.StepsDisplayText(mac);
            StringBuilder search = new StringBuilder();
            search.Append(item.Title).Append(' ').Append(item.Description);
            foreach (GHMacroStep step in macro.Steps)
            {
                if (!step.IsDirection && step.Action.Kind == GHKeyTargetKind.Name)
                    search.Append(' ').Append(step.Action.Name);
            }
            item._searchText = search.ToString().ToLowerInvariant();
            return item;
        }

        /* Whether the other row is for the same action and has the same texts, apart from the keys */
        public bool SameAction(KeyBindingsListItem other)
        {
            return other != null && Target == other.Target && Title == other.Title && Description == other.Description
                && _searchText == other._searchText;
        }

        /* A copy of an action row for the action picker, which lists the same actions while the page's list shows
           them: the same action, texts and keys, not selected and not banded */
        public KeyBindingsListItem CopyForPicker()
        {
            KeyBindingsListItem copy = new KeyBindingsListItem();
            copy.IsHeader = IsHeader;
            copy.Category = Category;
            copy.Title = Title;
            copy.Description = Description;
            copy.Target = Target;
            copy._targets.AddRange(_targets);
            copy._searchText = _searchText;
            copy.Chips = new List<string>(Chips);
            copy.ChipKeys = new List<GHKeyIdentity>(ChipKeys);
            copy.KeysText = KeysText;
            copy.DefaultKeysText = DefaultKeysText;
            copy.IsChanged = IsChanged;
            return copy;
        }

        public bool Matches(GHKeyTarget action)
        {
            foreach (GHKeyTarget t in _targets)
            {
                if (t == action)
                    return true;
            }
            return false;
        }

        public bool MatchesSearch(string search)
        {
            return MatchesLowercaseSearch(search.ToLowerInvariant());
        }

        /* As MatchesSearch, for a search already in lowercase */
        public bool MatchesLowercaseSearch(string search)
        {
            return _searchText != null && _searchText.IndexOf(search, StringComparison.Ordinal) >= 0;
        }

        /* The keys of every target of the row; an internal key shows as "(internal)" */
        public void UpdateKeys(GHKeyBindingResolver resolver, GHKeyBindingResolver defaults, GHEngineBindings engine, bool mac)
        {
            List<GHKeyIdentity> keys = new List<GHKeyIdentity>();
            List<GHKeyIdentity> defaultKeys = new List<GHKeyIdentity>();
            foreach (GHKeyTarget t in _targets)
            {
                foreach (GHKeyIdentity id in resolver.KeysFor(t))
                {
                    if (!keys.Contains(id))
                        keys.Add(id);
                }
                foreach (GHKeyIdentity id in defaults.KeysFor(t))
                {
                    if (!defaultKeys.Contains(id))
                        defaultKeys.Add(id);
                }
            }
            List<string> chips = new List<string>();
            foreach (GHKeyIdentity id in keys)
                chips.Add(GHKeyBindingCommandText.KeyDisplayText(id, mac));
            if (Target.Kind == GHKeyTargetKind.Name && engine != null && engine.InternalKeyOf(Target.Name) != 0)
                chips.Add("(internal)");
            List<string> defaultChips = new List<string>();
            foreach (GHKeyIdentity id in defaultKeys)
                defaultChips.Add(GHKeyBindingCommandText.KeyDisplayText(id, mac));

            bool changed = keys.Count != defaultKeys.Count;
            if (!changed)
            {
                foreach (GHKeyIdentity id in keys)
                {
                    if (!defaultKeys.Contains(id))
                    {
                        changed = true;
                        break;
                    }
                }
            }
            string keysText = string.Join(", ", chips.ToArray());
            bool notify = keysText != KeysText || changed != IsChanged;
            Chips = chips;
            ChipKeys = keys;
            KeysText = keysText;
            DefaultKeysText = string.Join(", ", defaultChips.ToArray());
            IsChanged = changed;
            if (notify)
                RaisePropertyChanged(nameof(KeysText));
        }

        /* The property name with which an item tells its row that the list's row width changed */
        public const string RowWidthPropertyName = "RowWidth";

        /* Tells the item's row that the list's row width changed, so that it arranges itself again */
        public void NotifyRowWidthChanged()
        {
            RaisePropertyChanged(RowWidthPropertyName);
        }

        private void RaisePropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
                handler(this, new PropertyChangedEventArgs(name));
        }
    }

    /* What the rows of an action list report to and take their width from */
    public interface IKeyBindingsRowHost
    {
        double RowWidth { get; }
        /* Category headers show a chevron and collapse their rows when tapped */
        bool HeadersCollapse { get; }
        void OnRowTapped(KeyBindingsListItem item);
        void OnChipTapped(KeyBindingsListItem item, GHKeyIdentity key);
        void OnHeaderTapped(KeyBindingsListItem header);
    }

    /* Header rows and action rows of an action list */
    public sealed class KeyBindingsListTemplateSelector : DataTemplateSelector
    {
        private readonly DataTemplate _header;
        private readonly DataTemplate _action;

        public KeyBindingsListTemplateSelector(IKeyBindingsRowHost host)
        {
            _header = new DataTemplate(() => new KeyBindingsHeaderRowView(host));
            _action = new DataTemplate(() => new KeyBindingsActionRowView(host));
        }

        protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
        {
            KeyBindingsListItem row = item as KeyBindingsListItem;
            return row != null && row.IsHeader ? _header : _action;
        }
    }

#if GNH_AVALONIA
    // WORKAROUND(WA-AVALONIA-0030): ACM's CollectionView cannot build rows from a DataTemplateSelector
    /* A row of an action list that shows its item as a category header or an action row; each kind of row is built
       on first use, and the one not shown holds no item */
    public sealed class KeyBindingsListRowView : ContentView
    {
        private readonly IKeyBindingsRowHost _host;
        private KeyBindingsHeaderRowView _header;
        private KeyBindingsActionRowView _action;

        public KeyBindingsListRowView(IKeyBindingsRowHost host)
        {
            _host = host;
        }

        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            KeyBindingsListItem item = BindingContext as KeyBindingsListItem;
            View shown;
            if (item != null && item.IsHeader)
            {
                if (_header == null)
                    _header = new KeyBindingsHeaderRowView(_host);
                if (_action != null)
                    _action.BindingContext = null;
                _header.BindingContext = item;
                shown = _header;
            }
            else
            {
                if (_action == null)
                    _action = new KeyBindingsActionRowView(_host);
                if (_header != null)
                    _header.BindingContext = null;
                _action.BindingContext = item;
                shown = _action;
            }
            if (!ReferenceEquals(Content, shown))
                Content = shown;
        }
    }
#endif

    /* A category header. Where the host's headers collapse: the category color as a bar, a chevron pointing down when
       expanded and right when collapsed, the name in letter-spaced capitals and a hairline to the right edge; a tap
       anywhere on the row collapses or expands the category. Elsewhere: a dot in the category color, in line with the
       action rows' names, then the name and the hairline, and the row takes no taps. */
    public sealed class KeyBindingsHeaderRowView : ContentView
    {
        private readonly IKeyBindingsRowHost _host;
        private readonly Label _label = new Label();
        /* Null where the headers do not collapse */
        private readonly Label _chevron;
        /* The bar or the dot in the category color */
        private readonly View _bar;
        private readonly ContentView _rule = new ContentView();
        private KeyBindingsListItem _item;

        public KeyBindingsHeaderRowView(IKeyBindingsRowHost host)
        {
            _host = host;
            bool dark = GHApp.DarkMode;
            Grid grid = new Grid();
            grid.ColumnSpacing = 8;
            grid.BackgroundColor = GHColors.Transparent;
            int labelColumn;
            if (host.HeadersCollapse)
            {
                grid.Padding = new Thickness(0, 16, 12, 4);
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
                grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(KeyBindingsStyle.ChevronSize)
                });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                _bar = new ContentView();
                grid.Children.Add(_bar);
                _chevron = KeyBindingsStyle.CreateChevronIcon(true, KeyBindingsStyle.SecondaryTextColor(dark));
                _chevron.VerticalOptions = LayoutOptions.Center;
                _chevron.HorizontalOptions = LayoutOptions.Center;
                Grid.SetColumn(_chevron, 1);
                grid.Children.Add(_chevron);
                labelColumn = 2;
            }
            else
            {
                grid.Padding = new Thickness(12, 10, 12, 4);
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                _bar = KeyBindingsStyle.CreateSwatch(GHColors.Transparent, 4);
                _bar.WidthRequest = 8;
                _bar.HeightRequest = 8;
                _bar.VerticalOptions = LayoutOptions.Center;
                grid.Children.Add(_bar);
                _chevron = null;
                labelColumn = 1;
            }
            _label.FontFamily = "LatoBold";
            _label.FontSize = 12;
            _label.CharacterSpacing = 1;
            _label.VerticalOptions = LayoutOptions.Center;
            _label.TextColor = GHSegmentedControl.BodyTextColor(dark);
            Grid.SetColumn(_label, labelColumn);
            grid.Children.Add(_label);
            _rule.HeightRequest = 1;
            _rule.VerticalOptions = LayoutOptions.Center;
            _rule.BackgroundColor = KeyBindingsStyle.DividerColor(dark);
            _rule.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(_rule, labelColumn + 1);
            grid.Children.Add(_rule);
            if (host.HeadersCollapse)
            {
                TapGestureRecognizer tap = new TapGestureRecognizer();
                tap.Tapped += Header_Tapped;
                grid.GestureRecognizers.Add(tap);
                UIUtils.SetViewCursorOnHandler(grid, GameCursorType.Info);
            }
            Content = grid;
        }

        private void Header_Tapped(object sender, EventArgs e)
        {
            try
            {
                if (_item != null)
                {
                    AppUtils.PlayButtonClickedSound();
                    _host.OnHeaderTapped(_item);
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            if (_item != null)
                _item.PropertyChanged -= Item_PropertyChanged;
            _item = BindingContext as KeyBindingsListItem;
            if (_item != null)
                _item.PropertyChanged += Item_PropertyChanged;
            Fill();
        }

        /* A header does not depend on the row width */
        private void Item_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == KeyBindingsListItem.RowWidthPropertyName)
                return;
            Fill();
        }

        private void Fill()
        {
            KeyBindingsListItem item = _item;
            if (item == null)
                return;
            _label.Text = (item.Title ?? "").ToUpperInvariant();
            if (_chevron != null)
                KeyBindingsStyle.SetChevronDirection(_chevron, !item.IsCollapsed);
            SKColor c = GHKeyboardView.CategoryColor(item.Category);
            _bar.BackgroundColor = Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, 1.0);
        }
    }

    /* An action row, drawn on one canvas as GHKeyBindingsRowLayout arranges it: the name (bold with a dot when changed
       from the default) and the keys as chips in one right-aligned line that never wraps, at most MaxChips and a "+N"
       chip. The chips share the name's line when both fit at their measured widths, else they go to a line of their
       own under the name, which takes at most two lines; when even that line is too narrow, fewer chips show and "+N"
       counts the rest. The arrangement is decided only when the row is bound, when its item changes and when its item
       reports a new row width, from the host's RowWidth and the texts' widths measured with Skia; the row never reacts
       to its own size and painting sets no property, since a virtualized list must not have its items change during
       layout. The chips are drawn right-aligned to the canvas's own width. A tap is reported to the host, and a tap
       on or next to a key chip with its key: in the actions panel it selects the action, and a chip also shows its key
       on the keyboard. On desktop the row's tooltip lists the keys "+N" counts, and a screen reader reads the name and
       the keys as one text. A selected row has the accent bar and fill; otherwise every other row in a category is
       banded. */
    public sealed class KeyBindingsActionRowView : ContentView
    {
        /* Text measuring and drawing for every row, and through its paint the rows' shapes; UI thread only, and set
           completely before each use */
        private static GHSkiaFontPaint _sharedPaint;
        /* A failed paint is reported once */
        private static bool _paintFailureReported = false;

        private readonly IKeyBindingsRowHost _host;
#if GNH_MAUI
        private readonly SkiaSharp.Views.Maui.Controls.SKCanvasView _canvas =
            new SkiaSharp.Views.Maui.Controls.SKCanvasView();
#else
        private readonly SKCanvasView _canvas = new SKCanvasView();
#endif
        private readonly SKColor _textColor;
        private readonly SKColor _secondaryTextColor;
        private readonly SKColor _accentColor;
        private readonly SKColor _bandFill;
        private readonly SKColor _selectedFill;
        private readonly SKColor _chipStroke;
        private readonly SKColor _chipFill;
        private readonly SKColor _mutedChipStroke;
        private readonly SKColor _mutedChipFill;
        private KeyBindingsListItem _item;
        /* The arrangement of _item; null without an item */
        private GHKeyBindingsRowLayout _layout;
#if GNH_MAUI
        private string _toolTip;
#endif
        private string _description;

        public KeyBindingsActionRowView(IKeyBindingsRowHost host)
        {
            _host = host;
            bool dark = GHApp.DarkMode;
            _textColor = GHSegmentedControl.BodyTextColor(dark).ToSKColor();
            _secondaryTextColor = KeyBindingsStyle.SecondaryTextColor(dark).ToSKColor();
            _accentColor = GHSegmentedControl.AccentColor(dark).ToSKColor();
            _bandFill = KeyBindingsStyle.BandFill(dark).ToSKColor();
            _selectedFill = KeyBindingsStyle.SelectedRowFill(dark).ToSKColor();
            _chipStroke = KeyBindingsStyle.ChipStroke(false, dark).ToSKColor();
            _chipFill = KeyBindingsStyle.ChipFill(false, dark).ToSKColor();
            _mutedChipStroke = KeyBindingsStyle.ChipStroke(true, dark).ToSKColor();
            _mutedChipFill = KeyBindingsStyle.ChipFill(true, dark).ToSKColor();

            _canvas.HorizontalOptions = LayoutOptions.Fill;
            _canvas.VerticalOptions = LayoutOptions.Fill;
            _canvas.PaintSurface += Canvas_PaintSurface;
            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += Row_Tapped;
            _canvas.GestureRecognizers.Add(tap);
            UIUtils.SetViewCursorOnHandler(_canvas, GameCursorType.Info);
            Content = _canvas;
        }

        /* A tap on or next to a key chip reports its key; elsewhere, and on "No key", "+N" and "(internal)", it is a
           tap on the row. The legacy build has no tap position and reports the row. */
        private void Row_Tapped(object sender, EventArgs e)
        {
            try
            {
                KeyBindingsListItem item = _item;
                if (item == null)
                    return;
                int key = -1;
#if GNH_MAUI
                GHKeyBindingsRowLayout layout = _layout;
                TappedEventArgs tapped = e as TappedEventArgs;
                Microsoft.Maui.Graphics.Point? point = tapped != null ? tapped.GetPosition(_canvas) : null;
                if (layout != null && point.HasValue)
                {
                    double width = _canvas.Width > 0 ? _canvas.Width : layout.Width;
                    key = layout.ChipAt(point.Value.X - (width - layout.Width), point.Value.Y);
                }
#endif
                if (key >= 0 && key < item.ChipKeys.Count)
                    _host.OnChipTapped(item, item.ChipKeys[key]);
                else
                    _host.OnRowTapped(item);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            if (_item != null)
                _item.PropertyChanged -= Item_PropertyChanged;
            _item = BindingContext as KeyBindingsListItem;
            if (_item != null)
                _item.PropertyChanged += Item_PropertyChanged;
            Fill();
        }

        /* The selection and the band change only the drawing */
        private void Item_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_layout != null && (e.PropertyName == nameof(KeyBindingsListItem.IsSelected)
                || e.PropertyName == nameof(KeyBindingsListItem.IsBanded)))
            {
                _canvas.InvalidateSurface();
                return;
            }
            Fill();
        }

        /* Arranges the row for its item at the host's RowWidth and asks for a paint; the height, the tooltip and the
           description are set only when they change */
        private void Fill()
        {
            KeyBindingsListItem item = _item;
            if (item == null)
            {
                _layout = null;
                _canvas.InvalidateSurface();
                return;
            }
            GHKeyBindingsRowLayoutInput input = new GHKeyBindingsRowLayoutInput();
            input.Name = item.Title;
            input.IsChanged = item.IsChanged;
            input.Keys = item.Chips;
            input.RowWidth = _host.RowWidth;
            input.Touch = !GHApp.IsDesktop;
            input.Measure = MeasureText;
            GHKeyBindingsRowLayout layout = GHKeyBindingsRowLayout.Arrange(input);
            _layout = layout;
            if (Math.Abs(_canvas.HeightRequest - layout.Height) >= 0.01)
                _canvas.HeightRequest = layout.Height;
#if GNH_MAUI
            if (GHApp.IsDesktop)
                SetToolTip(layout.HiddenKeys > 0 ? HiddenChipsText(item, layout.ShownKeys) : null);
#endif
            SetDescription(Description(item));
            _canvas.InvalidateSurface();
        }

        /* The keys the "+N" chip counts, one per line */
        private static string HiddenChipsText(KeyBindingsListItem item, int shown)
        {
            StringBuilder sb = new StringBuilder();
            int i;
            for (i = shown; i < item.Chips.Count; i++)
            {
                if (sb.Length > 0)
                    sb.Append('\n');
                sb.Append(item.Chips[i]);
            }
            return sb.ToString();
        }

#if GNH_MAUI
        /* The row's desktop tooltip, null for none */
        private void SetToolTip(string tip)
        {
            if (string.Equals(_toolTip, tip, StringComparison.Ordinal))
                return;
            _toolTip = tip;
            ToolTipProperties.SetText(_canvas, tip);
        }
#endif

        /* The name, then "No key", or "Key:" or "Keys:" and every key */
        private static string Description(KeyBindingsListItem item)
        {
            int count = item.Chips.Count;
            string keys = count == 0 ? GHKeyBindingsRowLayout.NoKeyText
                : (count == 1 ? "Key: " : "Keys: ") + item.KeysText;
            return (item.Title ?? "") + ", " + keys;
        }

        /* The row's text for screen readers */
        private void SetDescription(string description)
        {
            if (string.Equals(_description, description, StringComparison.Ordinal))
                return;
            _description = description;
#if WINDOWS
            /* The list names a row's container from the description of the template's root */
            SemanticProperties.SetDescription(this, description);
#elif GNH_MAUI
            SemanticProperties.SetDescription(_canvas, description);
#else
            AutomationProperties.SetName(_canvas, description);
#endif
        }

        private static GHSkiaFontPaint SharedPaint()
        {
            if (_sharedPaint == null)
                _sharedPaint = new GHSkiaFontPaint();
            return _sharedPaint;
        }

        /* ChangedMark in DejaVu Sans Mono, every other text in Lato */
        private static SKTypeface TextTypeface(bool mark, bool bold)
        {
            SKTypeface typeface = mark ? GHApp.DejaVuSansMonoTypeface : bold ? GHApp.LatoBold : GHApp.LatoRegular;
            return typeface ?? GHApp.LatoRegular ?? SKTypeface.Default;
        }

        /* A text's width for GHKeyBindingsRowLayout: the Skia width rounded up, plus 1 */
        private static double MeasureText(string text, double size, bool bold)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            try
            {
                bool mark = size == GHKeyBindingsRowLayout.DotFontSize
                    && string.Equals(text, GHKeyBindingsRowLayout.ChangedMark, StringComparison.Ordinal);
                GHSkiaFontPaint paint = SharedPaint();
                paint.Reset();
                paint.Typeface = TextTypeface(mark, bold);
                paint.TextSize = (float)size;
                return Math.Ceiling(paint.MeasureText(text)) + 1;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsActionRowView: measuring a text: " + ex.Message);
                return size * 0.6 * text.Length;
            }
        }

        /* Draws whenever the surface has a size: the whole canvas is cleared, then the row is drawn in DIPs, clipped to
           the row */
        private void Canvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            try
            {
                SKCanvas canvas = e.Surface.Canvas;
                canvas.Clear(SKColors.Transparent);
                KeyBindingsListItem item = _item;
                GHKeyBindingsRowLayout layout = _layout;
                if (item == null || layout == null || e.Info.Width <= 0 || e.Info.Height <= 0)
                    return;
                float scale = PaintScale(e.Info, layout);
                float width = e.Info.Width / scale;
                float height = e.Info.Height / scale;
                int saved = canvas.Save();
                try
                {
                    canvas.Scale(scale);
                    canvas.ClipRect(new SKRect(0, 0, width, height));
                    PaintRow(canvas, item, layout, width, height);
                }
                finally
                {
                    canvas.RestoreToCount(saved);
                }
            }
            catch (Exception ex)
            {
                if (!_paintFailureReported)
                {
                    _paintFailureReported = true;
                    GHApp.ReportCaughtException(ex);
                }
            }
        }

        /* Pixels per DIP: the surface's width over the canvas's; where the canvas has no width yet, the surface's
           height over the row's; else the display's density */
        private float PaintScale(SKImageInfo info, GHKeyBindingsRowLayout layout)
        {
            double scale = 0;
            double canvasWidth = _canvas.Width;
            if (canvasWidth > 0)
                scale = info.Width / canvasWidth;
            else if (layout.Height > 0)
                scale = info.Height / layout.Height;
            if (scale > 0 && !double.IsInfinity(scale))
                return (float)scale;
            float density = GHApp.DisplayDensity;
            return density > 0 ? density : 1.0f;
        }

        private void PaintRow(SKCanvas canvas, KeyBindingsListItem item, GHKeyBindingsRowLayout layout, float width,
            float height)
        {
            GHSkiaFontPaint paint = SharedPaint();
            if (item.IsSelected || item.IsBanded)
            {
                SKPaint fill = ShapePaint(paint, item.IsSelected ? _selectedFill : _bandFill, false);
                canvas.DrawRect(0, 0, width, height, fill);
            }
            if (item.IsSelected)
            {
                SKPaint bar = ShapePaint(paint, _accentColor, false);
                float barTop = (float)GHKeyBindingsRowLayout.VerticalPadding;
                canvas.DrawRect(0, barTop, (float)GHKeyBindingsRowLayout.BarWidth, height - 2 * barTop, bar);
            }

            /* The name's lines, and the dot on the last line's baseline */
            SetTextPaint(paint, TextTypeface(false, item.IsChanged), GHKeyBindingsRowLayout.NameFontSize, _textColor);
            float nameOffset = BaselineOffset(paint, GHKeyBindingsRowLayout.NameLineHeight);
            float left = (float)GHKeyBindingsRowLayout.SidePadding;
            float baseline = 0;
            string last = "";
            int i;
            for (i = 0; i < layout.NameLines.Count; i++)
            {
                last = layout.NameLines[i] ?? "";
                baseline = (float)(layout.NameTop + i * GHKeyBindingsRowLayout.NameLineHeight) + nameOffset;
                if (last.Length > 0)
                    paint.DrawTextOnCanvas(canvas, last, left, baseline);
            }
            if (item.IsChanged && layout.NameLines.Count > 0)
            {
                float markLeft = left + (last.Length > 0 ? paint.MeasureText(last) : 0);
                SetTextPaint(paint, TextTypeface(true, false), GHKeyBindingsRowLayout.DotFontSize, _accentColor);
                paint.DrawTextOnCanvas(canvas, GHKeyBindingsRowLayout.ChangedMark, markLeft, baseline);
            }

            /* The chips, right-aligned to the drawn width: the fill and the 1 DIP outline on the same rounded rectangle
               half a DIP inside the chip, then the text */
            float shift = (float)(width - layout.Width);
            float inset = (float)GHKeyBindingsRowLayout.ChipOutline / 2;
            float radius = (float)GHKeyBindingsRowLayout.ChipCornerRadius;
            float textLeft = (float)(GHKeyBindingsRowLayout.ChipOutline + GHKeyBindingsRowLayout.ChipHorizontalPadding);
            for (i = 0; i < layout.Chips.Count; i++)
            {
                GHKeyBindingsRowChip chip = layout.Chips[i];
                float x = (float)chip.X + shift;
                float y = (float)chip.Y;
                SKRect rect = new SKRect(x + inset, y + inset, x + (float)chip.Width - inset,
                    y + (float)chip.Height - inset);
                SKColor fill = chip.Muted ? _mutedChipFill : _chipFill;
                if (fill.Alpha > 0)
                    canvas.DrawRoundRect(rect, radius, radius, ShapePaint(paint, fill, false));
                SKColor stroke = chip.Muted ? _mutedChipStroke : _chipStroke;
                canvas.DrawRoundRect(rect, radius, radius, ShapePaint(paint, stroke, true));
                SetTextPaint(paint, TextTypeface(false, false), GHKeyBindingsRowLayout.ChipFontSize,
                    chip.Muted ? _secondaryTextColor : _textColor);
                paint.DrawTextOnCanvas(canvas, chip.Text, x + textLeft, y + BaselineOffset(paint, chip.Height));
            }
        }

        /* The shared paint for a filled shape or a 1 DIP outline */
        private static SKPaint ShapePaint(GHSkiaFontPaint paint, SKColor color, bool outline)
        {
            paint.Reset();
            SKPaint shape = paint.Paint;
            shape.IsAntialias = true;
            shape.Style = outline ? SKPaintStyle.Stroke : SKPaintStyle.Fill;
            shape.StrokeWidth = outline ? (float)GHKeyBindingsRowLayout.ChipOutline : 0;
            shape.Color = color;
            return shape;
        }

        private static void SetTextPaint(GHSkiaFontPaint paint, SKTypeface typeface, double size, SKColor color)
        {
            paint.Reset();
            paint.IsAntialias = true;
            paint.Typeface = typeface;
            paint.TextSize = (float)size;
            paint.Color = color;
        }

        /* From the top of a line to the baseline of the paint's font, with the font's ascent and descent centered in
           the line */
        private static float BaselineOffset(GHSkiaFontPaint paint, double lineHeight)
        {
            SKFontMetrics metrics = paint.FontMetrics;
            return (float)((lineHeight - (metrics.Descent - metrics.Ascent)) / 2) - metrics.Ascent;
        }
    }

    /* Colors and framed boxes of the Key Bindings screen. In light mode the page draws LiftedParchment, the parchment
       with its dark edges lifted; text directly on the page then meets 4.5:1 and outlines 3:1 at
       the darkest pixels of those edges, and controls and information bars sit on near-opaque plates. The light-mode
       values are in GHKeyBindingsPalette, checked by GHKeyBindingsPaletteTests. On the dark marble, text meets 4.5:1
       and outlines 3:1 throughout. */
    public static class KeyBindingsStyle
    {
        private static SKImage _liftedParchment;

        /* Captions and hints on a card, plate or popup: dark gray on parchment, light gray on dark marble */
        public static Color SecondaryTextColor(bool dark)
        {
            return dark ? GHColors.LightGray : GHColors.DarkerGray;
        }

        /* Captions and hints directly on the page: a warm near-black on parchment, light gray on dark marble */
        public static Color PageSecondaryTextColor(bool dark)
        {
            return dark ? GHColors.LightGray : GHSegmentedControl.FromArgb(GHKeyBindingsPalette.PageSecondaryText);
        }

        /* The old-paper background with its dark tones lifted toward cream, opaque, at the bitmap's size; null when the
           bitmap is not loaded. Made once, on the UI thread, and kept: drawing it costs no more than the dark marble,
           where a color filter at draw time would make every repaint many times slower. */
        public static SKImage LiftedParchment
        {
            get
            {
                if (_liftedParchment == null && GHApp.OldPaperBackgroundBitmap != null)
                    _liftedParchment = CreateLiftedParchment(GHApp.OldPaperBackgroundBitmap);
                return _liftedParchment;
            }
        }

        /* Opaque, so that it draws without blending */
        private static SKImage CreateLiftedParchment(SKImage source)
        {
            SKImageInfo info = new SKImageInfo(source.Width, source.Height, SKImageInfo.PlatformColorType,
                SKAlphaType.Opaque);
            using (SKSurface surface = SKSurface.Create(info))
            {
                if (surface == null)
                    return null;
                /* SkiaSharp 3 and later reject a null table, so alpha has an identity table */
                using (SKColorFilter lift = SKColorFilter.CreateTable(GHContrast.CreateIdentityTable(),
                    GHKeyBindingsPalette.CreateParchmentLiftTable(0), GHKeyBindingsPalette.CreateParchmentLiftTable(1),
                    GHKeyBindingsPalette.CreateParchmentLiftTable(2)))
                using (SKPaint paint = new SKPaint())
                {
                    paint.ColorFilter = lift;
                    surface.Canvas.Clear(SKColors.Black);
                    surface.Canvas.DrawImage(source, new SKRect(0, 0, source.Width, source.Height)
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , paint);
                }
                return surface.Snapshot();
            }
        }

        public static Color CardFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.06) : Color.FromRgba(1.0, 0.98, 0.94, 0.55);
        }

        /* The popups' panel, opaque: CardFill over the average color of the parchment and of the dark marble */
        public static Color PopupFill(bool dark)
        {
            return dark ? Color.FromRgba(0x24 / 255.0, 0x24 / 255.0, 0x24 / 255.0, 1.0)
                : Color.FromRgba(0xEE / 255.0, 0xDE / 255.0, 0xC5 / 255.0, 1.0);
        }

        /* The selection bar, on the page itself: CardFill on parchment, a half-transparent gray on dark marble */
        public static Color PageCardFill(bool dark)
        {
            return dark ? Color.FromRgba(0x41 / 255.0, 0x41 / 255.0, 0x41 / 255.0, 0.50) : CardFill(false);
        }

        /* The side list's panel: CardFill on parchment; on dark marble as light as PageCardFill but less transparent,
           which keeps the marble's grain fainter than the rows' bands */
        public static Color ListPanelFill(bool dark)
        {
            return dark ? Color.FromRgba(0x2F / 255.0, 0x2F / 255.0, 0x2F / 255.0, 0.85) : CardFill(false);
        }

        /* The list as a dropdown, opaque: ListPanelFill over the average color of the parchment and of the dark marble */
        public static Color DropdownFill(bool dark)
        {
            return dark ? Color.FromRgba(0x2B / 255.0, 0x2B / 255.0, 0x2B / 255.0, 1.0) : PopupFill(false);
        }

        public static Color CardHeaderFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.10) : Color.FromRgba(0x5A / 255.0, 0x46 / 255.0, 0x30 / 255.0, 0.14);
        }

        /* Picker boxes: the controls' plate on parchment */
        public static Color FieldFill(bool dark)
        {
            return dark ? PageCardFill(true) : GHSegmentedControl.PlateColor(false);
        }

        /* The search box is inset: darker than the card in light mode */
        public static Color SearchFill(bool dark)
        {
            return dark ? Color.FromRgba(0.0, 0.0, 0.0, 0.35) : Color.FromRgba(0x5A / 255.0, 0x46 / 255.0, 0x30 / 255.0, 0.10);
        }

        /* Information bars: a pale gold plate on parchment, a faint silver on dark marble */
        public static Color InfoBarFill(bool dark)
        {
            return dark ? AccentWithAlpha(true, 0.12) : GHSegmentedControl.FromArgb(GHKeyBindingsPalette.NoteFill);
        }

        public static Color InfoBarStroke(bool dark)
        {
            return dark ? AccentWithAlpha(true, 0.40) : GHSegmentedControl.OutlineColor(false);
        }

        /* The band of every other action row: 5.5% darker on parchment, 8% lighter on dark marble */
        public static Color BandFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.08) : Color.FromRgba(0.0, 0.0, 0.0, 0.055);
        }

        public static Color SelectedRowFill(bool dark)
        {
            return AccentWithAlpha(dark, dark ? 0.20 : 0.15);
        }

        /* The active template's green, apart from the accent that fills primary buttons */
        public static Color ActiveColor(bool dark)
        {
            return dark ? Color.FromRgba(0x5B / 255.0, 0xC8 / 255.0, 0x8A / 255.0, 1.0) : Color.FromRgba(0x1B / 255.0, 0x5E / 255.0, 0x37 / 255.0, 1.0);
        }

        public static Color ActiveFill(bool dark)
        {
            return dark ? Color.FromRgba(0x5B / 255.0, 0xC8 / 255.0, 0x8A / 255.0, 0.14) : Color.FromRgba(0x1B / 255.0, 0x5E / 255.0, 0x37 / 255.0, 0.10);
        }

        private static Color AccentWithAlpha(bool dark, double alpha)
        {
            return dark ? Color.FromRgba(0xC9 / 255.0, 0xCC / 255.0, 0xD1 / 255.0, alpha) : Color.FromRgba(0x8C / 255.0, 0x62 / 255.0, 0x00 / 255.0, alpha);
        }

        /* A key chip's outline and fill, also the key cap's; a muted chip ("No key", "+N") has a faint outline and no
           fill */
        internal static Color ChipStroke(bool muted, bool dark)
        {
            if (muted)
                return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.25) : Color.FromRgba(0.0, 0.0, 0.0, 0.25);
            return GHSegmentedControl.OutlineColor(dark);
        }

        internal static Color ChipFill(bool muted, bool dark)
        {
            if (muted)
                return GHColors.Transparent;
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.10) : Color.FromRgba(1.0, 1.0, 1.0, 0.60);
        }

        /* A rounded box with a 1 DIP outline: a Border under MAUI, a Frame under Xamarin.Forms */
        public static View CreateBox(View content, Color stroke, Color fill, double radius, Thickness padding)
        {
            return CreateBox(content, stroke, fill, radius, padding, 1);
        }

        /* A rounded box with an outline of the given width; Xamarin.Forms' Frame draws 1 DIP whatever the width */
        public static View CreateBox(View content, Color stroke, Color fill, double radius, Thickness padding,
            double strokeThickness)
        {
#if GNH_MAUI
            Border box = new Border();
            box.StrokeThickness = strokeThickness;
            box.Stroke = new SolidColorBrush(stroke);
            box.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(radius) };
#else
            Frame box = new Frame();
            box.BorderColor = stroke;
            box.CornerRadius = (float)radius;
            box.HasShadow = false;
            box.IsClippedToBounds = true;
#endif
            box.BackgroundColor = fill;
            box.Padding = padding;
            box.Content = content;
            return box;
        }

        /* A filled bar along the top of a box with the given outer radius; under Xamarin.Forms the box's Frame clips it */
        public static View CreateHeaderBox(View content, Color fill, double radius, Thickness padding)
        {
#if GNH_MAUI
            Border box = new Border();
            box.StrokeThickness = 0;
            box.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(radius, radius, 0, 0) };
#else
            ContentView box = new ContentView();
#endif
            box.BackgroundColor = fill;
            box.Padding = padding;
            box.Content = content;
            return box;
        }

        public static void SetBoxColors(View box, Color stroke, Color fill)
        {
#if GNH_MAUI
            Border border = box as Border;
            if (border != null)
                border.Stroke = new SolidColorBrush(stroke);
#else
            Frame frame = box as Frame;
            if (frame != null)
                frame.BorderColor = stroke;
#endif
            box.BackgroundColor = fill;
        }

        /* Hairlines: black or white at 15% */
        public static Color DividerColor(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0x26 / 255.0) : Color.FromRgba(0.0, 0.0, 0.0, 0x26 / 255.0);
        }

        public const double IconStroke = 1.75;
        public const double ChevronSize = 12;
        /* DejaVu Sans Mono's triangles are 0.6 em wide, 6 DIP at this size */
        public const double ChevronFontSize = 10;
        /* DejaVu Sans Mono's cross is 0.48 em wide, 9 DIP at this size */
        public const double CrossFontSize = 19;
        public const string ChevronDownGlyph = "▼";
        public const string ChevronRightGlyph = "▶";
        public const string CrossGlyph = "✕";

        /* A filled rectangle: a rounded Border under MAUI and a Frame under Xamarin.Forms when radius is above 0, else a
           content view with a background; never a BoxView, which is a Win2D control on Windows */
        public static View CreateSwatch(Color color, double radius)
        {
            View swatch;
            if (radius > 0)
            {
#if GNH_MAUI
                Border box = new Border();
                box.StrokeThickness = 0;
                box.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(radius) };
#else
                Frame box = new Frame();
                box.CornerRadius = (float)radius;
                box.HasShadow = false;
                box.IsClippedToBounds = true;
#endif
                box.Padding = new Thickness(0);
                swatch = box;
            }
            else
            {
                swatch = new ContentView();
            }
            swatch.BackgroundColor = color;
            swatch.InputTransparent = true;
            return swatch;
        }

        /* A glyph of DejaVu Sans Mono, centered in a column of a fixed width, that lets taps through */
        private static Label CreateGlyphIcon(string glyph, double width, double fontSize, Color color)
        {
            Label label = new Label();
            label.Text = glyph;
            label.FontFamily = "DejaVuSansMono";
            label.FontSize = fontSize;
            label.TextColor = color;
            label.LineBreakMode = LineBreakMode.NoWrap;
            label.HorizontalTextAlignment = TextAlignment.Center;
            label.VerticalTextAlignment = TextAlignment.Center;
            label.WidthRequest = width;
            label.HorizontalOptions = LayoutOptions.Center;
            label.VerticalOptions = LayoutOptions.Center;
            label.InputTransparent = true;
            return label;
        }

        /* A magnifier, 18 DIP: a ring and a handle at 45 degrees, drawn with Skia in IconStroke */
        public static View CreateMagnifierIcon(Color color)
        {
            const float size = 18f;
            SKColor stroke = color.ToSKColor();
            OverlayCanvasView icon = new OverlayCanvasView();
            icon.CanvasType = CanvasTypes.General;
            icon.EnableTouchEvents = false;
            icon.InputTransparent = true;
            icon.WidthRequest = size;
            icon.HeightRequest = size;
            icon.HorizontalOptions = LayoutOptions.Center;
            icon.VerticalOptions = LayoutOptions.Center;
            icon.PaintSurface += (s, e) =>
            {
                SKCanvas canvas = e.Surface.Canvas;
                canvas.Clear(SKColors.Transparent);
                float scale = icon.Width > 0 ? (float)(e.Info.Width / icon.Width) : 1f;
                using (SKPaint paint = new SKPaint())
                {
                    paint.IsAntialias = true;
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = (float)IconStroke * scale;
                    paint.StrokeCap = SKStrokeCap.Round;
                    paint.Color = stroke;
                    /* The ring's outer edge spans 1 to 13 DIP */
                    float r = 6f - (float)IconStroke / 2f;
                    canvas.DrawCircle(7f * scale, 7f * scale, r * scale, paint);
                    canvas.DrawLine(11.2f * scale, 11.2f * scale, 16.5f * scale, 16.5f * scale, paint);
                }
            };
            return icon;
        }

        /* A cross glyph, ChevronSize DIP wide */
        public static View CreateCrossIcon(Color color)
        {
            return CreateGlyphIcon(CrossGlyph, ChevronSize, CrossFontSize, color);
        }

        /* A triangle glyph, ChevronSize DIP wide, pointing down or right */
        public static Label CreateChevronIcon(bool down, Color color)
        {
            return CreateGlyphIcon(down ? ChevronDownGlyph : ChevronRightGlyph, ChevronSize, ChevronFontSize, color);
        }

        public static void SetChevronDirection(Label chevron, bool down)
        {
            string glyph = down ? ChevronDownGlyph : ChevronRightGlyph;
            if (!string.Equals(chevron.Text, glyph, StringComparison.Ordinal))
                chevron.Text = glyph;
        }

        /* The "i" of an information bar */
        public static View CreateInfoIcon(bool dark)
        {
            Label label = new Label();
            label.Text = "i";
            label.FontFamily = "LatoBold";
            label.FontSize = 13;
            label.TextColor = GHSegmentedControl.AccentTextColor(dark);
            label.HorizontalTextAlignment = TextAlignment.Center;
            label.VerticalTextAlignment = TextAlignment.Center;
            label.HorizontalOptions = LayoutOptions.Fill;
            label.VerticalOptions = LayoutOptions.Fill;
            Color accent = GHSegmentedControl.AccentColor(dark);
            View box = CreateBox(label, accent, accent, 10, new Thickness(0));
            box.WidthRequest = 20;
            box.HeightRequest = 20;
            box.VerticalOptions = LayoutOptions.Center;
            return box;
        }

        /* The inspector's key cap: Lato Bold 14, centered in a box of radius 5 with the key chip's colors, at least
           28 DIP wide and 28 DIP high */
        public static View CreateKeyCap(Label label, bool dark)
        {
            label.FontFamily = "LatoBold";
            label.FontSize = 14;
            label.LineBreakMode = LineBreakMode.NoWrap;
            label.HorizontalTextAlignment = TextAlignment.Center;
            label.VerticalTextAlignment = TextAlignment.Center;
            label.HorizontalOptions = LayoutOptions.Center;
            label.VerticalOptions = LayoutOptions.Center;
            label.TextColor = GHSegmentedControl.BodyTextColor(dark);
            View cap = CreateBox(label, ChipStroke(false, dark), ChipFill(false, dark), 5, new Thickness(8, 0, 8, 0));
            cap.MinimumWidthRequest = 28;
            cap.HeightRequest = 28;
            cap.HorizontalOptions = LayoutOptions.Start;
            cap.VerticalOptions = LayoutOptions.Center;
            return cap;
        }
    }
}
