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
       Keys: Escape cancels a capture, then closes the popup, then saves and closes the screen; Ctrl+Z and Ctrl+Y undo
       and redo outside text boxes; the arrows move the focus on the drawn keyboard and Enter opens its action picker;
       in the action picker, Up and Down move the selection and Enter assigns it. With a controller, B saves and closes;
       rebinding itself needs a keyboard. */
    public partial class KeyBindingsPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage,
        IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IPhysicalKeyListeningPage, ISavesOnAppExit
    {
        public const string LayoutPreferenceKey = "KeyBindingsKeyboardLayout";
        public const string SizePreferenceKey = "KeyBindingsKeyboardSize";
        public const string LearnedLayoutPreferencePrefix = "KeyBindingsLearnedLayout_";
        public const string AutoLayoutId = "auto";
        private const double NarrowWidth = 1024.0;
        private const int ToastMilliseconds = 8000;
        private const double ActionPanelWidth = 400.0;
        /* Between the actions panel's width and its rows' width: the 1 DIP outline on each side, the list body's 12 DIP
           padding on each side and a 12 DIP allowance for the scroll bar */
        private const double ActionListChrome = 2.0 + 24.0 + 12.0;
        private const int ListRebindDelayMilliseconds = 150;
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
        private const double MinCanvasHeight = 120.0;
        /* Roughly the height above, beside and under the keyboard in the two-column form: the command bar with the
           title, a note, the selectors, the legend, the inspector and the footer */
        private const double InitialChromeHeightEstimate = 424.0;
        /* Between the title and the pickers when they share a row, in addition to the command bar's column spacing */
        private const double TitleInRowGap = 8.0;
        /* Under the title when it has a row of its own */
        private const double TitleRowBottomMargin = 12.0;
        /* Above the command buttons when they have a row of their own, in the one-view form */
        private const double CommandBarRowGap = 8.0;
        /* Width left free when deciding whether the title fits in the pickers' row */
        private const double TitleFitAllowance = 8.0;
        /* The inspector line's row when the buttons are under it */
        private const double InspectorLineHeight = 28.0;
        private const double InspectorPadding = 10.0;
        /* The width from which the inspector's buttons are beside the line, and the extra width for their glyphs */
        private const double InspectorOneRowMinWidth = 760.0;
        private const double InspectorGlyphsWidth = 80.0;
        private const double InspectorTitleFontSize = 15.0;
        private const double InspectorFontSize = 14.0;
        private const double WideSegmentTextPadding = 16.0;
        private const double NarrowSegmentTextPadding = 10.0;
        private const double DisabledButtonOpacity = 0.5;
        private const double ToastMaxWidth = 720.0;
        private const double ToastMinWidth = 200.0;
        /* The popups' widths: the action picker and the two template popups are wide, the others small; at least
           PopupMinWidth and at most the page's width less 20 DIP. Under PopupStackedFooterWidth the image buttons of
           the action picker and the template preview get a row of their own, and under PickerShortTitleWidth the
           action picker's title is shortened. */
        private const double PopupWideWidth = 640.0;
        private const double PopupSmallWidth = 480.0;
        private const double PopupMinWidth = 280.0;
        private const double PopupStackedFooterWidth = 500.0;
        private const double PickerShortTitleWidth = 420.0;
        /* The action picker's list height is the page's height less the rest of the popup, within these limits; a page
           lower than PickerCompactPageHeight gets the compact form, without the category chips, the status line and the
           current action's detail line */
        private const double PickerListMaxHeight = 460.0;
        private const double PickerListMinHeight = 120.0;
        private const double PickerChromeHeight = 400.0;
        private const double PickerCompactChromeHeight = 290.0;
        private const double PickerCompactPageHeight = 620.0;
        /* Between the popup's width and the action picker's rows' width: the panel's 1 DIP outline on each side, the
           body's 14 DIP padding on each side, the list card's outline and a 12 DIP allowance for the scroll bar */
        private const double PickerListChrome = 2.0 + 28.0 + 2.0 + 12.0;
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
            TemplatePreview,
        }

        private readonly GamePage _gamePage;
        private readonly GHKeyBindingCatalog _catalog;
        private GHKeyBindingEditor _editor;
        private readonly bool _isMac;
        /* Opened while a controller was in use: editing waits for the first key from a real keyboard */
        private bool _openedWithController;
        private GHKeyboardView _keyboardView = new GHKeyboardView();
        private readonly List<GHKeyboardLayout> _layoutChoices = new List<GHKeyboardLayout>();
        private readonly KeyBindingsItemCollection _items = new KeyBindingsItemCollection();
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
        /* What the Layer segments' marks were last computed for */
        private KeyBindingsListItem _marksItem;
        private GHKeyContextKind _marksContext = GHKeyContextKind.Play;
        private GHKeyBindingResolver _marksResolver;
        private GHKeyboardGeometry _marksGeometry;
        private GHKeyboardLayout _marksLayout;
        /* The text of the inspector's key cap */
        private Label _inspectorKeyLabel;
        private ActionFilter _filter = ActionFilter.All;
        private bool _narrow = false;
        private bool _titleInRow = false;
        private bool _showActions = false;
        private bool _updatingPickers = false;
        private bool _closing = false;
        /* The app is exiting: the page saves once and closes without asking */
        private bool _closingForAppExit = false;
        private bool _popping = false;
        private double _pageWidth = 0;
        private bool _updatingLeftColumn = false;
        private double _contentSide = 0;
        private int _listRebindSerial = 0;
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
        /* One layout pass is queued for any number of size events; what it last laid out for */
        private bool _layoutPassQueued = false;
        private bool _columnLayoutDirty = false;
        private bool _viewModeApplied = false;
        private double _passContentWidth = -1;
        private double _passContentHeight = -1;
        private double _passLeftWidth = -1;
        /* While the window is inactive or the app suspended, modifier changes are ignored and the keyboard is not
           repainted; activation resyncs the layer and repaints once */
        private bool _windowActive = true;
        private bool _keyboardResyncPending = false;
        private bool _keyboardRepaintPending = false;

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
        /* The category chip chosen; null for All */
        private GHKeyBindingCategory? _pickerCategory;
        /* The popup key's binding when the picker opened */
        private GHKeyBindingDisplay _pickerDisplay;
        /* True from the moment an opening has filled the picker until the popup closes */
        private bool _pickerReady = false;
        private int _pickerRebindSerial = 0;
        /* The action picker's views, built when it first opens */
        private RowHost _pickerRowHost;
        private CollectionView _pickerView;
        private View _pickerCurrentBar;
        private Label _pickerCurrentName;
        private Label _pickerCurrentDetail;
        private readonly List<PickerChip> _pickerChips = new List<PickerChip>();
        private KeyBindingsListItem _captureItem;
        private GHKeyIdentity _capturedKey;
        private GHPhysicalKey _capturePhysicalKey = GHPhysicalKey.None;
        private GHTemplatePlan _templatePlan;
        private bool _templateShiftMovesFar = true;

        private int _toastSerial = 0;
        private GHKeyIdentity _toastSwapA;
        private GHKeyIdentity _toastSwapB;
        private GHKeyContextKind _toastSwapContext;

        public KeyBindingsPage(GamePage gamePage)
        {
            InitializeComponent();
#if WINDOWS
            /* A modal page with a background color keeps the page under it in the window, so a transparent page
               shows Settings, with the same background and frame, until its own background has painted */
            BackgroundColor = GHColors.Transparent;
#endif
            bkgView.FirstPaint += BkgView_FirstPaint;
            _gamePage = gamePage;
            _isMac = GHApp.IsMacOS || GHApp.IsiOS;
            _openedWithController = GHGamepadService.IsActive;
            _catalog = GHApp.KeyBindingCatalog;

            BuildChrome();
            ApplyDarkMode();
            ContentGrid.Opacity = 0;
            KeyboardCanvas.MousePointer += KeyboardCanvas_MousePointer;
            _listRowHost = new RowHost(this, false, ActionPanelWidth - ActionListChrome);
            ActionsView.ItemTemplate = new KeyBindingsListTemplateSelector(_listRowHost);
            ActionsView.ItemsSource = _items;

            InitializeLayouts();
            InitializeSelectors();
            InitializeGamepadNavigation();
            SetInitialCanvasHeight();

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
            public GHKeyBindingsEngineState EngineState;
            public bool RestOnSpace;
            public bool DefaultViKeys;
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
            public List<KeyBindingsListItem> Items;
            public GHKeyBindingResolver DefaultResolver;
            public bool DefaultViKeys;
            public Dictionary<GHPhysicalKey, GHKeyCapState> States;
            public GHKeyboardGeometry StatesGeometry;
            public GHKeyboardLayer StatesLayer;
            public GHKeyContextKind StatesContext;
            public GHKeyboardLayout StatesLayout;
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
            ShowMainGrid();
        }

        /* The title, the frame's content and the footer show; the load's gate opens a frame later */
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
            inputs.EngineState = GHApp.KeyBindingsEngineState;
            bool isRunningGame = inputs.EngineState != null;
            if (!isRunningGame && _gamePage != null)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: opened from a game that has published no key input state");
            inputs.RestOnSpace = isRunningGame && string.Equals(GHApp.GetLiveCommandName(' '), "wait", StringComparison.Ordinal);
            inputs.DefaultViKeys = Preferences.Get("DefaultVIKeys", false);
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
            result.Editor = CreateEditor(inputs);
            if (result.Editor == null)
                return result;
            result.Items = CreateActionItems(inputs.Catalog, inputs.Mac);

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
                ShowNote("Key bindings cannot be changed with this version of the game library.");
                _loadApplied = true;
                TryShowContent();
                return;
            }

            if (_openedWithController)
            {
                SetEditingAvailable(false);
                ShowNote("A keyboard is needed to change key bindings.");
            }
            else
            {
                SetEditingAvailable(true);
                ShowLayoutNote();
            }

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
            if (result.States != null && ReferenceEquals(result.StatesGeometry, _geometry) && result.StatesLayer == layer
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

        /* The keyboard's first height from the best estimate of the page's size, so that the first layout is close */
        private void SetInitialCanvasHeight()
        {
            double width = 0;
            double height = 0;
            try
            {
                if (_gamePage != null && _gamePage.CurrentPageWidth > 0)
                {
                    width = _gamePage.CurrentPageWidth;
                    height = _gamePage.CurrentPageHeight;
                }
                else
                {
#if GNH_MAUI
                    Application app = Application.Current;
                    if (app != null && app.Windows.Count > 0 && app.Windows[0] != null)
                    {
                        width = app.Windows[0].Width;
                        height = app.Windows[0].Height;
                    }
#else
                    Page main = Application.Current != null ? Application.Current.MainPage : null;
                    if (main != null)
                    {
                        width = main.Width;
                        height = main.Height;
                    }
#endif
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: estimating the page size: " + ex.Message);
                width = 0;
            }
            if (width <= 0 || height <= 0 || double.IsNaN(width) || double.IsNaN(height) || _layout == null)
                return;

            bool narrow = width < NarrowWidth;
            double side = FrameBandInnerEdge * FrameScale(width, height) + ContentMargin;
            double column = narrow ? width - 2 * side : width - 2 * side - ActionPanelWidth - 16;
            if (column <= 0)
                return;
            GHKeyboardGeometry geometry = narrow ? GHKeyboardGeometry.Create(_layout.FormFactor, GHKeyboardSize.Compact, _isMac) : _geometry;
            if (geometry == null)
                return;
            double canvas = GHKeyboardViewLayout.PreferredHeight((float)column, geometry);
            if (!narrow)
                canvas = Math.Min(canvas, height - InitialChromeHeightEstimate);
            KeyboardCanvas.HeightRequest = Math.Max(MinCanvasHeight, Math.Floor(canvas));
        }

        /* ---------- Setup ---------- */

        private static GHKeyBindingEditor CreateEditor(LoadInputs inputs)
        {
            GHKeyBindingCatalog catalog = inputs.Catalog;
            GHOptionsFileBindings optionsFile = GHOptionsFileBindings.Empty;
            GHEngineBindings engine = new GHEngineBindings();
            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>();
            try
            {
                optionsFile = GHKeyBindingFile.ReadOptionsFileBindings(inputs.OptionsFilePath, catalog);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.OptionsFileName + ": " + ex.Message);
            }
            try
            {
                engine = GHKeyBindingFile.ReadKeyBindingsFile(inputs.KeyBindingsFilePath, catalog).Bindings;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.KeyBindingsFileName + ": " + ex.Message);
            }
            try
            {
                entries = GHKeyBindingFile.ReadKeymapFile(inputs.KeymapFilePath).Entries;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.KeymapFileName + ": " + ex.Message);
            }

            GHKeyBindingsEngineState state = inputs.EngineState;
            bool isRunningGame = state != null;
            try
            {
                return new GHKeyBindingEditor(catalog, optionsFile, engine, entries, inputs.DefaultViKeys, inputs.RestOnSpace, isRunningGame,
                    isRunningGame ? state.Scheme : null, inputs.RunningEngineBindings, inputs.Platform,
                    inputs.GamepadBridgeActive, inputs.Steam);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                return null;
            }
        }

        private static GHKeyBindingPlatform CurrentPlatform()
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
            InspectorCard.Content = KeyBindingsStyle.CreateBox(inspector, outline, KeyBindingsStyle.CardFill(dark), 8,
                new Thickness(16, InspectorPadding, 16, InspectorPadding));
            _inspectorKeyLabel = new Label();
            InspectorKeyHost.Content = KeyBindingsStyle.CreateKeyCap(_inspectorKeyLabel, dark);

            View header = ActionHeaderBar.Content;
            ActionHeaderBar.Content = null;
            ActionHeaderBar.Content = KeyBindingsStyle.CreateHeaderBox(header, KeyBindingsStyle.CardHeaderFill(dark), 7, new Thickness(12, 8, 12, 8));
            View panel = ActionPanel.Content;
            ActionPanel.Content = null;
            ActionPanel.Content = KeyBindingsStyle.CreateBox(panel, outline, KeyBindingsStyle.CardFill(dark), 8, new Thickness(0));

            View search = SearchBox.Content;
            SearchBox.Content = null;
            SearchBox.Content = KeyBindingsStyle.CreateBox(search, outline, KeyBindingsStyle.SearchFill(dark), 6, new Thickness(8, 0, 4, 0));
            FitSearchEntry(SearchEntry);
            Color iconColor = GHSegmentedControl.BodyTextColor(dark);
            SearchGlyphHost.Content = KeyBindingsStyle.CreateMagnifierIcon(iconColor);
            SearchClearButton.Content = KeyBindingsStyle.CreateCrossIcon(iconColor);
            SearchClearButton.WidthRequest = GHApp.IsDesktop ? 32 : 44;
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
            PickerClearButton.Glyph = ClearGlyph;
            SetButtonDescription(PickerClearButton, "Clear the key");
            SetButtonDescription(PickerCodeButton, "Send a key code...");
            SetButtonDescription(PopupBackButton, "Back to the templates");

            BuildEmptyView(dark);
            SetSelectorCaptionWidths();

            StyleImageButton(ResetButton, FooterButtonHeight, DoneButtonMinWidth, ResetButton.TextColor);
            StyleImageButton(DoneButton, FooterButtonHeight, DoneButtonMinWidth, GHColors.White);
            ToastUndoButton.DarkMode = true;
            ToastSwapButton.DarkMode = true;
            SetButtonDescription(TemplatesButton, "Templates...");
            SetButtonDescription(ChangeButton, "Change the key's action...");
            SetButtonDescription(AddKeyButton, "Add a key to the action...");
            SetButtonDescription(ClearButton, "Clear the key");
            SetButtonDescription(RestoreButton, "Restore the key's default");
            SetButtonDescription(ShowInActionsButton, "Show the action in the list");
            SetButtonDescription(MoveHereButton, "Move the bindings to this screen...");
            SetButtonDescription(ResetButton, "Reset all key bindings to the defaults...");
            SetButtonDescription(DoneButton, "Save and close");

            ContextSegments.Items = new List<string> { "While playing", "Choosing a location", "Choosing a direction" };
            List<string> layers = new List<string>();
            foreach (GHKeyboardLayer layer in LayerOrder)
                layers.Add(GHKeyboardViewStates.LayerDisplayName(layer, _isMac));
            LayerSegments.Items = layers;
            FilterSegments.Items = new List<string> { "All", "Changed", "No key" };
            FilterSegments.SelectedIndex = 0;
            ViewSegments.Items = new List<string> { "Keyboard", "Actions" };
            ViewSegments.SelectedIndex = 0;
            LayerHintLabel.Text = "Hold Shift, Ctrl or " + (_isMac ? "Option" : "Alt") + " to preview a layer";

            HeaderLabel.SizeChanged += (s, e) => QueueLayoutPass(false);
            CommandButtonsLayout.SizeChanged += (s, e) => QueueLayoutPass(false);
            ContentGrid.SizeChanged += (s, e) => QueueLayoutPass(false);
            LeftColumn.SizeChanged += (s, e) => QueueLayoutPass(false);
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

        /* A picker in a rounded box with a chevron glyph at its right. On WinUI and Avalonia the chevron lies over the
           combo box's own glyph area and lets clicks through, and the native glyph is hidden; elsewhere a tap on it
           opens the picker. The picker's width is fixed from its items by FitPickerWidth. */
        private void WrapPicker(ContentView host, Picker picker, bool dark)
        {
            host.Content = null;
            Grid grid = new Grid();
            grid.Children.Add(picker);
            View chevron = KeyBindingsStyle.CreateChevronIcon(true, GHSegmentedControl.BodyTextColor(dark));
            chevron.HorizontalOptions = LayoutOptions.End;
            chevron.VerticalOptions = LayoutOptions.Center;
            if (GHApp.IsDesktop)
            {
                chevron.Margin = new Thickness(0, 0, 10, 0);
                chevron.InputTransparent = true;
                HideNativeDropDownGlyph(picker);
            }
            else
            {
                picker.Margin = new Thickness(0, 0, 24, 0);
                chevron.Margin = new Thickness(0, 0, 8, 0);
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
                chevron.GestureRecognizers.Add(tap);
            }
            grid.Children.Add(chevron);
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

        /* CONTEXT and LAYER get the width of the wider caption, so both segmented controls start at the same x on one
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
           stretches over its whole width, so a click anywhere in the box opens it. */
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
#endif
        }

        /* The search box draws the outline and sets the height, so the native text box's border, minimum height and
           vertical padding are removed and its text is centered */
        private static void FitSearchEntry(Entry entry)
        {
#if WINDOWS
            entry.HandlerChanged += (s, e) =>
            {
                Microsoft.UI.Xaml.Controls.TextBox textBox = entry.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.TextBox;
                if (textBox == null)
                    return;
                textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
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
            };
#endif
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
            foreach (Label label in new Label[] { HeaderLabel, KeyboardNoteLabel, PendingLabel, LegacyBannerLabel, ContextLabel, LayerLabel,
                ActionsHeaderLabel, PopupTitleLabel, PopupMessageLabel })
                label.TextColor = text;
            foreach (Label label in new Label[] { LayoutLabel, SizeLabel, MovementLabel, MovementNoteLabel,
                LayerHintLabel, PopupCaptionLabel, PickerStatusLabel, PickerCountLabel })
                label.TextColor = secondary;
            foreach (GHFlatButton button in new GHFlatButton[] { TemplatesButton, UndoButton, RedoButton, MoveHereButton, ChangeButton, AddKeyButton,
                ClearButton, RestoreButton, ShowInActionsButton, PickerClearButton, PickerCodeButton,
                PopupBackButton })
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
            foreach (GHSegmentedControl segments in new GHSegmentedControl[] { ContextSegments, LayerSegments, FilterSegments, ViewSegments })
                segments.DarkMode = dark;
        }

        /* The category swatches and names under the keyboard */
        private void BuildLegend()
        {
            LegendLayout.Children.Clear();
            bool dark = GHApp.DarkMode;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (!item.IsHeader)
                    continue;
                StackLayout entry = new StackLayout();
                entry.Orientation = StackOrientation.Horizontal;
                entry.Spacing = 6;
                entry.Margin = new Thickness(0, 0, 16, 4);
                View swatch = KeyBindingsStyle.CreateSwatch(ToColor(GHKeyboardView.CategoryColor(item.Category)), 2);
                swatch.WidthRequest = 12;
                swatch.HeightRequest = 12;
                swatch.VerticalOptions = LayoutOptions.Center;
                entry.Children.Add(swatch);
                Label name = new Label();
                name.Text = item.Title;
                name.FontFamily = "LatoRegular";
                name.FontSize = 12;
                name.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
                name.VerticalOptions = LayoutOptions.Center;
                entry.Children.Add(name);
                LegendLayout.Children.Add(entry);
            }
            LegendLayout.IsVisible = LegendLayout.Children.Count > 0;
            RequestLeftColumnLayout();
        }

        private void InitializeLayouts()
        {
            try
            {
                _detectedLayout = GHKeyboardLayout.DetectCurrent();
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: layout detection: " + ex.Message);
                _detectedLayout = null;
            }
            if (_detectedLayout == null)
                _detectedLayout = GHKeyboardLayout.EnglishUs;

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

        /* The chosen layout with the characters learned for it */
        private void ApplyLayoutChoice(int index)
        {
            _layoutChoiceIndex = index >= 0 && index < _layoutChoices.Count ? index : 0;
            GHKeyboardLayout baseLayout = index >= 0 && index < _layoutChoices.Count ? _layoutChoices[index] : _detectedLayout;
            string id = baseLayout.Id ?? "";
            _overrides = null;
            try
            {
                string json = Preferences.Get(LearnedLayoutPreferencePrefix + id, "");
                if (!string.IsNullOrEmpty(json))
                    _overrides = GHKeyboardLayoutOverrides.Deserialize(id, json);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: learned layout: " + ex.Message);
                _overrides = null;
            }
            if (_overrides == null)
                _overrides = new GHKeyboardLayoutOverrides(id);
            _layout = _overrides.Count > 0 ? baseLayout.WithOverrides(_overrides) : baseLayout;
            UpdateGeometry();
        }

        private void UpdateGeometry()
        {
            GHKeyboardSize size = _narrow ? GHKeyboardSize.Compact : _size;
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
            UndoButton.IsEnabled = available;
            RedoButton.IsEnabled = available;
            MovementPicker.IsEnabled = available;
            ResetButton.IsEnabled = available;
            ChangeButton.IsEnabled = available;
            AddKeyButton.IsEnabled = available;
            ClearButton.IsEnabled = available;
            RestoreButton.IsEnabled = available;
            MoveHereButton.IsEnabled = available;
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
            RefreshMovementSelector();
            RefreshContextButtons();
            RefreshLayerButtons();
            RefreshBanner();
            RebuildStates();
            RefreshItems();
            RefreshDetails();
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
            RequestLeftColumnLayout();
        }

        /* The selected segment is the layer shown: the held modifiers' layer, else the latched one */
        private void RefreshLayerButtons()
        {
            int index = Array.IndexOf(LayerOrder, _shownLayer);
            if (LayerSegments.SelectedIndex == index)
                return;
            LayerSegments.SelectedIndex = index;
            RequestLeftColumnLayout();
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
            }
            if (kept > 0)
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(kept == 1 ? "1 binding there is" : kept.ToString(CultureInfo.InvariantCulture) + " bindings there are");
                sb.Append(" kept as they are (menu commands and CHOOSE sections).");
            }
            LegacyBannerLabel.Text = sb.ToString();
            MoveHereButton.IsVisible = options.MigratableLineNumbers.Count > 0;
            LegacyBannerBar.IsVisible = true;
        }

        private void RebuildStates()
        {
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

        /* Ignored while the window is inactive or the app suspended, such as for the Alt of Alt+Tab, and until the
           resync that follows activation */
        private void GHApp_ModifiersChanged()
        {
            if (_editor == null || !IsKeyboardLive || _keyboardResyncPending)
                return;
            if (_keyboardRepaintPending)
                InvalidateKeyboard();
            SyncShownLayer();
        }

        /* Shows the layer of the held modifiers, else the latched one, when it is not shown */
        private void SyncShownLayer()
        {
            if (_editor == null)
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
            ShowInActionsButton.IsVisible = _narrow;
            ShowInActionsButton.IsEnabled = false;
            if (_narrow && _showActions)
                InspectorCard.IsVisible = _selectedItem != null;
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
            ShowInActionsButton.IsEnabled = _narrow && d != null && d.HasAction;

            if (state.Has(GHKeyCapFlags.Modifier))
            {
                List<InspectorPart> modifierParts = new List<InspectorPart>();
                AddInspectorPart(modifierParts, "Click it to show its layer, or hold it.", false);
                SetInspectorLine(keyText, "Modifier key", false, modifierParts);
                SetInspectorButtons(false, false, false, false);
                return;
            }
            if (state.Has(GHKeyCapFlags.Reserved) || state.Has(GHKeyCapFlags.Unavailable))
            {
                /* A key with no identity shows only its base legend, so the layer is named */
                List<InspectorPart> lockedParts = new List<InspectorPart>();
                if (state.Identity.IsEmpty && _shownLayer != GHKeyboardLayer.None)
                    AddInspectorPart(lockedParts, GHKeyboardViewStates.LayerDisplayName(_shownLayer, _isMac) + " layer",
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
                ToolTipProperties.SetText(InspectorLineLabel, text.Length > 0 ? text : null);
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

        /* The buttons show glyphs in the two-column form, which needs more width */
        private bool InspectorOneRow(double width)
        {
            return width >= InspectorOneRowMinWidth + (_narrow ? 0 : InspectorGlyphsWidth);
        }

        private static double InspectorButtonHeight()
        {
            return GHApp.IsDesktop ? GHFlatButton.DesktopHeight : GHFlatButton.TouchHeight;
        }

        /* The line and the buttons share one row, as high as a button, when the card is wide enough; else the buttons
           go under the line, which gets a row of its own. The card's height follows only from those, whatever is
           selected. */
        private void ArrangeInspector(double width)
        {
            bool oneRow = InspectorOneRow(width);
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

        /* "#search: search for traps and secret doors" for a command; null otherwise */
        private string ActionDescription(GHKeyTarget action)
        {
            if (action.Kind != GHKeyTargetKind.Name || _catalog == null)
                return null;
            GHCatalogCommand c = _catalog.GetCommand(action.Name);
            if (c == null || _catalog.IsSpecialKey(action.Name))
                return null;
            return string.IsNullOrEmpty(c.Description) ? "#" + c.Name : "#" + c.Name + ": " + c.Description;
        }

        /* ---------- The action list ---------- */

        /* The zoom commands of the engine, shown with their interface actions */
        private static readonly KeyValuePair<string, GHGuiAction>[] ZoomPairs =
        {
            new KeyValuePair<string, GHGuiAction>("zoomin", GHGuiAction.ZoomIn),
            new KeyValuePair<string, GHGuiAction>("zoomout", GHGuiAction.ZoomOut),
            new KeyValuePair<string, GHGuiAction>("zoomnormal", GHGuiAction.ZoomReset),
            new KeyValuePair<string, GHGuiAction>("zoommini", GHGuiAction.Minimap),
        };

        /* The rows of the action list by category; touches no UI, so it runs on the loading thread */
        private static List<KeyBindingsListItem> CreateActionItems(GHKeyBindingCatalog catalog, bool mac)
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

            Array categories = Enum.GetValues(typeof(GHKeyBindingCategory));
            foreach (GHKeyBindingCategory category in categories)
            {
                List<KeyBindingsListItem> inCategory = actions.FindAll(a => a.Category == category);
                if (inCategory.Count == 0)
                    continue;
                if (category != GHKeyBindingCategory.Movement)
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

            bool same = shown.Count == _items.Count;
            int i;
            for (i = 0; same && i < shown.Count; i++)
                same = ReferenceEquals(shown[i], _items[i]);
            if (!same)
                _items.ReplaceAll(shown);
        }

        private void SearchEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchClearButton.IsVisible = !string.IsNullOrEmpty(SearchEntry.Text);
            if (_editor != null)
                RebuildShownItems();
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

        /* While an action is selected, a dot marks each Layer segment on which a key of the drawn keyboard does the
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

            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(result.Toast))
                parts.Add(result.Toast);
            foreach (string note in result.Notes)
            {
                if (!parts.Contains(note))
                    parts.Add(note);
            }
            if (result.IsPending)
                parts.Add("It takes effect when you next start or load a game.");
            _toastSwapA = result.Key;
            _toastSwapB = swapB;
            _toastSwapContext = result.Context;
            bool canSwap = allowSwap && result.DisplacedAction.Kind != GHKeyTargetKind.None && !swapB.IsEmpty && !result.Key.IsEmpty;
            RefreshAll();
            ShowToast(parts.Count > 0 ? string.Join(" ", parts.ToArray()) : "Done.", true, canSwap);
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
            if (item == null)
                return;
            SearchEntry.Text = "";
            _filter = ActionFilter.All;
            _collapsedCategories.Remove(item.Category);
            RebuildShownItems();
            SetShowActions(true);
            OnItemTapped(item);
            ActionsView.ScrollTo(item, null, ScrollToPosition.Center, false);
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

        private async Task ConfirmResetAsync()
        {
            if (_editor == null)
                return;
            StringBuilder sb = new StringBuilder();
            sb.Append("All key bindings you changed on this screen, including templates, will be restored to the game's defaults.");
            int optionCount = _editor.OptionsFile.Items.Count;
            if (optionCount > 0)
            {
                sb.Append(' ').Append(optionCount == 1 ? "The 1 binding" : "The " + optionCount.ToString(CultureInfo.InvariantCulture) + " bindings");
                sb.Append(" in your options file (").Append(GHKeyBindingFile.OptionsFileName).Append(") ");
                sb.Append(optionCount == 1 ? "is" : "are").Append(" not affected.");
            }
            if (_editor.DefaultViKeys)
                sb.Append(" The Movement keys setting (Vi-keys) is not changed.");
            sb.Append(" You can undo this until you leave this screen.");
            bool reset = await AppUtils.DisplayMessageBox(this, "Reset Key Bindings?", sb.ToString(), "Reset", "Cancel");
            if (reset && !_closing)
                ApplyResult(_editor.ResetAll(), default(GHKeyIdentity), false);
        }

        private async void MoveHereButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                AppUtils.PlayButtonClickedSound();
                await ConfirmMoveHereAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task ConfirmMoveHereAsync()
        {
            if (_editor == null)
                return;
            IReadOnlyList<int> lines = _editor.OptionsFile.MigratableLineNumbers;
            if (lines.Count == 0)
                return;
            List<string> lineTexts = new List<string>();
            foreach (int line in lines)
                lineTexts.Add(line.ToString(CultureInfo.InvariantCulture));
            string message = "The bindings on " + (lines.Count == 1 ? "line " : "lines ") + string.Join(", ", lineTexts.ToArray()) + " of "
                + GHKeyBindingFile.OptionsFileName + " will be moved to this screen. Those lines will be commented out with # and a note, and a copy of the file is kept as "
                + GHKeyBindingFile.OptionsFileName + GHKeyBindingFile.BackupSuffix + ".";
            /* Moving saves at once and clears the undo history */
            if (_editor.NeedsSave || _editor.CanUndo)
                message += " Your other changes are saved too and can no longer be undone.";
            bool move = await AppUtils.DisplayMessageBox(this, "Move Bindings Here?", message, "Move", "Cancel");
            if (_editor == null || _closing)
                return;
            if (!move)
                return;
            GHKeyBindingEditResult result = _editor.MigrateFromOptionsFile();
            if (!result.Succeeded || !result.Changed)
            {
                ApplyResult(result, default(GHKeyIdentity), false);
                return;
            }
            bool saved = Save();
            RefreshAll();
            if (saved)
                ShowToast(result.Toast + " This cannot be undone.", false, false);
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

        /* Shows the popup with what every popup has; the parts only some popups show are hidden, and the popup that
           opens shows them afterwards */
        private void ShowPopup(PopupMode mode, string title, string message, bool entry, string okText, string cancelText)
        {
            ClearPickerState();
            _popupMode = mode;
            PopupTitleLabel.Text = title;
            PopupKeyCapHost.IsVisible = false;
            PopupCaptionLabel.IsVisible = false;
            PopupMessageLabel.Text = message ?? "";
            PopupMessageLabel.IsVisible = !string.IsNullOrEmpty(message);
            PickerCurrentHost.IsVisible = false;
            PickerFilterLayout.IsVisible = false;
            PickerListHost.IsVisible = false;
            PickerStatusGrid.IsVisible = false;
            PickerClearButton.IsVisible = false;
            PickerCodeButton.IsVisible = false;
            PopupBackButton.IsVisible = false;
            PopupEntryBox.IsVisible = entry;
            PopupEntryGlyphHost.IsVisible = mode == PopupMode.ActionPicker;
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
            if (entry && !_openedWithController)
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

        /* The popup's width for its kind and the page's width, the footer's arrangement for that width, and, once this
           opening has filled the action picker, its title, its list's height, the compact form and its rows' width.
           When the rows' width changes while the list has rows, the list is bound again once, a moment later. */
        private void ApplyPopupSize()
        {
            bool wide = _popupMode == PopupMode.ActionPicker || _popupMode == PopupMode.Templates
                || _popupMode == PopupMode.TemplatePreview;
            double maxWidth = wide ? PopupWideWidth : PopupSmallWidth;
            double width = _pageWidth > 0 ? Math.Min(maxWidth, Math.Max(PopupMinWidth, _pageWidth - 20)) : maxWidth;
            if (Math.Abs(PopupContainer.WidthRequest - width) >= 0.5)
                PopupContainer.WidthRequest = width;

            bool picker = _popupMode == PopupMode.ActionPicker;
            bool sideButtons = picker || _popupMode == PopupMode.TemplatePreview;
            bool stacked = sideButtons && width < PopupStackedFooterWidth;
            int row = stacked ? 1 : 0;
            int column = stacked ? 0 : 2;
            int span = stacked ? 3 : 1;
            if (Grid.GetRow(PopupMainButtons) != row || Grid.GetColumn(PopupMainButtons) != column
                || Grid.GetColumnSpan(PopupMainButtons) != span)
            {
                Grid.SetRow(PopupMainButtons, row);
                Grid.SetColumn(PopupMainButtons, column);
                Grid.SetColumnSpan(PopupMainButtons, span);
                PopupFooterGrid.RowSpacing = stacked ? 8 : 0;
            }

            if (!picker || _pickerView == null || !_pickerReady)
                return;
            PopupTitleLabel.Text = width < PickerShortTitleWidth ? "Assign Action" : "Assign Action to Key";
            bool compact = _pageHeight > 0 && _pageHeight < PickerCompactPageHeight;
            double listHeight = PickerListMaxHeight;
            if (_pageHeight > 0)
                listHeight = Math.Max(PickerListMinHeight, Math.Min(PickerListMaxHeight,
                    _pageHeight - (compact ? PickerCompactChromeHeight : PickerChromeHeight)));
            if (Math.Abs(PickerListHost.HeightRequest - listHeight) >= 0.5)
                PickerListHost.HeightRequest = listHeight;
            PickerFilterLayout.IsVisible = !compact && _pickerChips.Count > 2;
            PickerStatusGrid.IsVisible = !compact;
            _pickerCurrentDetail.IsVisible = !compact;

            double rowWidth = width - PickerListChrome;
            if (rowWidth > 0 && Math.Abs(_pickerRowHost.RowWidth - rowWidth) >= 0.5)
            {
                _pickerRowHost.RowWidth = rowWidth;
                if (_pickerItems.Count > 0)
                    RebindPickerListLater();
            }
        }

        private async void RebindPickerListLater()
        {
            try
            {
                int serial = ++_pickerRebindSerial;
                await Task.Delay(ListRebindDelayMilliseconds);
                if (serial != _pickerRebindSerial || _closing || !_pickerReady || _pickerView == null)
                    return;
                _pickerView.ItemsSource = null;
                _pickerView.ItemsSource = _pickerItems;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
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
            _templatePlan = null;
            ClearPickerState();
            PopupListLayout.Children.Clear();
            PopupGrid.IsVisible = false;
        }

        private void PopupClose_Tapped(object sender, EventArgs e)
        {
            try
            {
                ClosePopup(true);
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

        private void PopupBackdrop_Tapped(object sender, EventArgs e)
        {
            if (_popupMode != PopupMode.Capture)
                ClosePopup(false);
        }

        private void PopupCancelButton_Clicked(object sender, EventArgs e)
        {
            ClosePopup(true);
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
            case PopupMode.TemplatePreview:
                ApplyTemplatePlan();
                break;
            case PopupMode.ActionPicker:
                AssignPickerSelection(false);
                break;
            default:
                ClosePopup(false);
                break;
            }
        }

        private void PopupEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            PopupEntryClearButton.IsVisible = !string.IsNullOrEmpty(PopupEntry.Text);
            if (_popupMode == PopupMode.ActionPicker)
                RebuildPickerItems(true);
            else if (_popupMode == PopupMode.KeyCode)
                RefreshKeyCodePopup();
        }

        private void PopupEntry_Completed(object sender, EventArgs e)
        {
            if (_popupMode == PopupMode.ActionPicker)
                AssignPickerSelection(true);
            else if (_popupMode == PopupMode.KeyCode)
                ApplyKeyCode();
        }

        private static Color ToColor(SKColor c)
        {
            return Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, c.Alpha / 255.0);
        }

        /* The action picker of a key: the key's current action in a card, a search box, category chips, and every
           action valid in the context by category in a list whose rows are the actions panel's own; a click selects a
           row, and Assign, Enter or a click on the selected row assigns its action to the key */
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
            PickerCurrentHost.IsVisible = true;
            PickerListHost.IsVisible = true;
            PickerStatusGrid.IsVisible = true;
            PickerClearButton.IsVisible = true;
            PickerCodeButton.IsVisible = true;
            FillPickerCurrent();

            _pickerAllItems.Clear();
            GHKeyBindingCategory? lastCategory = null;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (item.IsHeader || !IsValidInContext(item, context))
                    continue;
                if (lastCategory == null || lastCategory.Value != item.Category)
                {
                    lastCategory = item.Category;
                    _pickerAllItems.Add(KeyBindingsListItem.ForHeader(item.Category));
                }
                _pickerAllItems.Add(item.CopyForPicker());
            }
            BuildPickerChips();

            _pickerCategory = null;
            _pickerSelected = null;
            _pickerReady = true;
            /* The title, the list's height, the rows' width and the compact form are set before the rows are bound */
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

        /* A category chip of the action picker: null for All */
        private sealed class PickerChip
        {
            public View View;
            public Label Label;
            public GHKeyBindingCategory? Category;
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

            /* Set by the page from its own size or the popup's width; UI thread only */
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
                    page.OnPickerRowTapped(item);
                else
                    page.OnItemTapped(item);
            }

            public void OnChipTapped(KeyBindingsListItem item, GHKeyIdentity key)
            {
                KeyBindingsPage page;
                if (!_page.TryGetTarget(out page))
                    return;
                if (_picker)
                    page.OnPickerRowTapped(item);
                else
                    page.OnChipTapped(item, key);
            }

            public void OnHeaderTapped(KeyBindingsListItem header)
            {
                KeyBindingsPage page;
                if (!_picker && _page.TryGetTarget(out page))
                    page.OnHeaderTapped(header);
            }
        }

        /* Ends the action picker's opening: its rows, selection and filter are dropped */
        private void ClearPickerState()
        {
            _pickerReady = false;
            _pickerAllItems.Clear();
            _pickerCandidates.Clear();
            _pickerSelected = null;
            _pickerCategory = null;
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
            _pickerCurrentDetail = new Label();
            _pickerCurrentDetail.FontFamily = "LatoRegular";
            _pickerCurrentDetail.FontSize = 12;
            _pickerCurrentDetail.TextColor = secondary;
            _pickerCurrentDetail.LineBreakMode = LineBreakMode.TailTruncation;
            _pickerCurrentDetail.MaxLines = 1;
            texts.Children.Add(_pickerCurrentDetail);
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
                new Thickness(12, 6, 24, 6)));

            /* The rows' width is set before the list is bound, so that the first rows are bound at the right width */
            _pickerRowHost = new RowHost(this, true, PopupContainer.WidthRequest - PickerListChrome);
            _pickerView = new CollectionView();
            _pickerView.SelectionMode = SelectionMode.None;
            _pickerView.ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems;
            _pickerView.BackgroundColor = GHColors.Transparent;
            _pickerView.VerticalScrollBarVisibility = ScrollBarVisibility.Always;
            _pickerView.HorizontalOptions = LayoutOptions.Fill;
            _pickerView.VerticalOptions = LayoutOptions.Fill;
            _pickerView.ItemTemplate = new KeyBindingsListTemplateSelector(_pickerRowHost);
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

            List<string> parts = new List<string>();
            string description = d != null ? ActionDescription(d.Action) : null;
            if (!string.IsNullOrEmpty(description))
                parts.Add(description);
            if (d != null)
            {
                string def = d.DefaultAction.Kind != GHKeyTargetKind.None
                    && d.DefaultAction.Kind != GHKeyTargetKind.Nothing
                    ? GHKeyBindingCommandText.ActionDisplayName(d.DefaultAction, _isMac) : "none";
                parts.Add("Default: " + def);
            }
            _pickerCurrentDetail.Text = string.Join(InspectorSeparator, parts.ToArray());
            PickerClearButton.IsEnabled = CanClearKey(d);
        }

        /* All, then one chip with a dot in the category's color for each category the picker lists */
        private void BuildPickerChips()
        {
            PickerFilterLayout.Children.Clear();
            _pickerChips.Clear();
            AddPickerChip("All", null);
            foreach (KeyBindingsListItem item in _pickerAllItems)
            {
                if (item.IsHeader)
                    AddPickerChip(GHKeyBindingCommandText.CategoryDisplayName(item.Category), item.Category);
            }
        }

        private void AddPickerChip(string text, GHKeyBindingCategory? category)
        {
            View dot = null;
            if (category.HasValue)
            {
                dot = KeyBindingsStyle.CreateSwatch(ToColor(GHKeyboardView.CategoryColor(category.Value)), 4);
                dot.WidthRequest = 8;
                dot.HeightRequest = 8;
                dot.VerticalOptions = LayoutOptions.Center;
            }
            Label label = new Label();
            label.Text = text;
            View chip = KeyBindingsStyle.CreateFilterChip(label, dot);
            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) =>
            {
                try
                {
                    OnPickerChipTapped(category);
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
            chip.GestureRecognizers.Add(tap);
            UIUtils.SetViewCursorOnHandler(chip, GameCursorType.Info);
            PickerChip pickerChip = new PickerChip();
            pickerChip.View = chip;
            pickerChip.Label = label;
            pickerChip.Category = category;
            _pickerChips.Add(pickerChip);
            PickerFilterLayout.Children.Add(chip);
        }

        private void OnPickerChipTapped(GHKeyBindingCategory? category)
        {
            if (_popupMode != PopupMode.ActionPicker || !_pickerReady)
                return;
            AppUtils.PlayButtonClickedSound();
            _pickerCategory = category;
            RebuildPickerItems(false);
        }

        private void UpdatePickerChipStyles()
        {
            bool dark = GHApp.DarkMode;
            foreach (PickerChip chip in _pickerChips)
                KeyBindingsStyle.SetFilterChipStyle(chip.View, chip.Label, chip.Category == _pickerCategory, dark);
        }

        /* Lists the rows that match the search and, while a category chip is chosen, are in its category; a header
           precedes its first listed row while All is chosen. Every other listed row of a category is banded, starting
           with its second. After a search change the first match is selected, or nothing without a search; otherwise
           the selection stays while its row is listed. */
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
                if (_pickerCategory.HasValue && item.Category != _pickerCategory.Value)
                    continue;
                if (searching && !item.MatchesLowercaseSearch(search))
                    continue;
                if (header != null)
                {
                    if (!_pickerCategory.HasValue)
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
            UpdatePickerChipStyles();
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
            if (item == null || item.IsHeader || _popupMode != PopupMode.ActionPicker || !_pickerReady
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

        /* Assigns the selected row's action to the key and closes the picker, when Assign is enabled */
        private void AssignPickerSelection(bool playSound)
        {
            if (_popupMode != PopupMode.ActionPicker || !_pickerReady || _pickerSelected == null
                || !PopupOkButton.IsEnabled)
                return;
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
            sb.Append("Layer: ").Append(GHKeyboardViewStates.LayerDisplayName(EffectiveLayer(), _isMac));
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
                    if (GHApp.IsWindows && _capturedKey.NamedKey >= GHNamedKey.Kp0 && _capturedKey.NamedKey <= GHNamedKey.KpDecimal)
                        sb.Append("\nShift with the keypad cannot be told apart while Num Lock is on.");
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
            if (_editor == null || _openedWithController)
                return;
            ShowPopup(PopupMode.Templates, "Templates", "Applying a template is an ordinary edit: you see a preview first and can undo it.",
                false, null, "Cancel");
            PopupScrollView.IsVisible = true;
            FillTemplatesList();
        }

        /* A card per template, then, when the screen has learned characters for the selected layout, the learned keys'
           card under its caption */
        private void FillTemplatesList()
        {
            bool dark = GHApp.DarkMode;
            PopupListLayout.Children.Clear();
            foreach (GHKeyBindingTemplate template in GHKeyBindingTemplates.All)
                PopupListLayout.Children.Add(CreateTemplateCard(template));
            if (_overrides != null && _overrides.Count > 0)
            {
                Label caption = new Label();
                caption.Text = "LEARNED KEYS";
                caption.FontFamily = "LatoBold";
                caption.FontSize = 11;
                caption.CharacterSpacing = 1;
                caption.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
                caption.Margin = new Thickness(0, 4, 0, 0);
                PopupListLayout.Children.Add(caption);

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

        /* A template's name and description, the WASD template's Shift moves far option, and its Preview button */
        private View CreateTemplateCard(GHKeyBindingTemplate t)
        {
            bool dark = GHApp.DarkMode;
            StackLayout text = new StackLayout();
            text.Spacing = 2;
            Label name = new Label();
            name.Text = t.DisplayName;
            name.FontFamily = "LatoBold";
            name.FontSize = 15;
            name.TextColor = GHSegmentedControl.BodyTextColor(dark);
            text.Children.Add(name);
            Label description = new Label();
            description.Text = t.Description;
            description.FontFamily = "LatoRegular";
            description.FontSize = 13;
            description.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            description.LineBreakMode = LineBreakMode.WordWrap;
            text.Children.Add(description);
            if (t.HasShiftMovesFarOption)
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
                };
                option.Children.Add(onOff);
                text.Children.Add(option);
            }

            GHFlatButton preview = new GHFlatButton();
            preview.Text = "Preview";
            preview.DarkMode = dark;
            preview.VerticalOptions = LayoutOptions.Center;
            SetButtonDescription(preview, "Preview " + t.DisplayName + "...");
            preview.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                OpenTemplatePreview(t);
            };
            return CreatePopupCard(text, preview, dark);
        }

        /* A card of the Templates popup: the content at the left and the button at the right */
        private static View CreatePopupCard(View content, View button, bool dark)
        {
            Grid grid = new Grid();
            grid.ColumnSpacing = 12;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(content);
            Grid.SetColumn(button, 1);
            grid.Children.Add(button);
            return KeyBindingsStyle.CreateBox(grid, GHSegmentedControl.OutlineColor(dark), KeyBindingsStyle.CardFill(dark),
                8, new Thickness(12, 10, 12, 10));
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
            ShowToast("The keys learned for " + SelectedLayoutName() + " were forgotten.", false, false);
        }

        private void OpenTemplatePreview(GHKeyBindingTemplate template)
        {
            GHKeyBindingTemplateOptions options = new GHKeyBindingTemplateOptions();
            options.ShiftMovesFar = _templateShiftMovesFar;
            options.Mac = _isMac;
            GHTemplatePlan plan;
            try
            {
                plan = GHKeyBindingTemplates.Plan(template, options, _layout, _editor.Resolver);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                return;
            }
            ShowPopup(PopupMode.TemplatePreview, template.DisplayName, string.Join(" ", plan.Notes.ToArray()), false, "Apply", "Cancel");
            _templatePlan = plan;
            SetPopupHeader(null, "Preview");
            PopupBackButton.IsVisible = true;
            PopupScrollView.IsVisible = true;

            /* The table: a caption bar and the rows, every other one on a band, in one card */
            bool dark = GHApp.DarkMode;
            StackLayout layout = new StackLayout();
            layout.Spacing = 0;
            layout.Children.Add(KeyBindingsStyle.CreateHeaderBox(CreatePreviewRow("ACTION", "WAS", "WILL BE", true),
                KeyBindingsStyle.CardHeaderFill(dark), 7, new Thickness(12, 6, 12, 6)));
            int index = 0;
            foreach (GHTemplatePreviewRow r in plan.Rows)
            {
                Grid row = CreatePreviewRow(r.Action, r.Was, r.WillBe, false);
                row.Padding = new Thickness(12, 5, 12, 5);
                if (index % 2 == 1)
                    row.BackgroundColor = KeyBindingsStyle.BandFill(dark);
                layout.Children.Add(row);
                index++;
            }
            PopupListLayout.Children.Add(KeyBindingsStyle.CreateBox(layout, GHSegmentedControl.OutlineColor(dark),
                KeyBindingsStyle.CardFill(dark), 8, new Thickness(0)));
        }

        /* A row of the preview's table, in columns 4 : 3 : 4; the caption row is in small letter-spaced capitals */
        private static Grid CreatePreviewRow(string action, string was, string willBe, bool caption)
        {
            bool dark = GHApp.DarkMode;
            Color text = GHSegmentedControl.BodyTextColor(dark);
            Color secondary = KeyBindingsStyle.SecondaryTextColor(dark);
            Grid row = new Grid();
            row.ColumnSpacing = 12;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star) });
            string[] texts = { action, was, willBe };
            int col;
            for (col = 0; col < 3; col++)
            {
                Label label = new Label();
                label.Text = texts[col] ?? "";
                label.LineBreakMode = LineBreakMode.WordWrap;
                if (caption)
                {
                    label.FontFamily = "LatoBold";
                    label.FontSize = 11;
                    label.CharacterSpacing = 1;
                    label.TextColor = secondary;
                }
                else
                {
                    label.FontFamily = col == 2 ? "LatoBold" : "LatoRegular";
                    label.FontSize = 14;
                    label.TextColor = col == 1 ? secondary : text;
                }
                Grid.SetColumn(label, col);
                row.Children.Add(label);
            }
            return row;
        }

        private void PopupBackButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            _templatePlan = null;
            OpenTemplates();
        }

        private void ApplyTemplatePlan()
        {
            GHTemplatePlan plan = _templatePlan;
            ClosePopup(false);
            if (plan != null && _editor != null)
                ApplyResult(_editor.ApplyTemplate(plan), default(GHKeyIdentity), false);
        }

        /* ---------- Page layout and the one-view form ---------- */

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            QueueLayoutPass(false);
        }

        /* Size events only queue one layout pass on the dispatcher; content changes in the keyboard column also make the
           pass lay out the column again */
        private void QueueLayoutPass(bool column)
        {
            if (column)
                _columnLayoutDirty = true;
            if (_layoutPassQueued)
                return;
            _layoutPassQueued = true;
            MainThread.BeginInvokeOnMainThread(RunLayoutPass);
        }

        private void RequestLeftColumnLayout()
        {
            QueueLayoutPass(true);
        }

        /* Lays out for the settled sizes: the page's size, the frame margins and the keyboard column, each only when
           what it depends on changed, and the title's place in every pass. A page below MinLayoutSide in either
           direction is skipped. */
        private void RunLayoutPass()
        {
            _layoutPassQueued = false;
            try
            {
                double width = Width;
                double height = Height;
                if (width < MinLayoutSide || height < MinLayoutSide || double.IsNaN(width) || double.IsNaN(height))
                    return;
                bool pageChanged = width != _pageWidth || height != _pageHeight;
                if (pageChanged)
                {
                    _pageWidth = width;
                    _pageHeight = height;
                    ApplyFrameMargins();
                    ApplyPageSize(width, height);
                }
                UpdateTitlePlacement();

                double contentWidth = ContentGrid.Width;
                double contentHeight = ContentGrid.Height;
                double leftWidth = LeftColumn.Width;
                if (pageChanged || _columnLayoutDirty || contentWidth != _passContentWidth || contentHeight != _passContentHeight
                    || leftWidth != _passLeftWidth)
                {
                    _passContentWidth = contentWidth;
                    _passContentHeight = contentHeight;
                    _passLeftWidth = leftWidth;
                    _columnLayoutDirty = false;
                    UpdateLeftColumnLayout();
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* The popup's and the toast's widths, the narrow form and the rows' width for a new page size; the view mode is
           applied only when the narrow form changes */
        private void ApplyPageSize(double width, double height)
        {
            ApplyPopupSize();
#if GNH_MAUI
            ToastFrame.MaximumWidthRequest = Math.Max(ToastMinWidth, Math.Min(ToastMaxWidth, width - 2 * Math.Max(10, _contentSide)));
#endif
            double popupListLimit = Math.Max(120, Math.Min(420, height - 240));
#if GNH_MAUI
            PopupScrollView.MaximumHeightRequest = popupListLimit;
#else
            PopupScrollView.HeightRequest = popupListLimit;
#endif

            bool narrow = width > 0 && width < NarrowWidth;
            bool modeChanged = narrow != _narrow || !_viewModeApplied;
            if (narrow != _narrow)
            {
                _narrow = narrow;
                UpdateGeometry();
                RebuildStates();
            }
            if (modeChanged)
            {
                _viewModeApplied = true;
                ApplyViewMode();
            }
            UpdateActionRowWidth();
        }

        /* The rows' width is a page-level value from the page's size, never from the list's own layout: the actions
           panel's fixed width in the two-column form, the content width in the one-view form. When it changes, the list
           is bound again once, a moment later, so every row decides its lines anew. */
        private void UpdateActionRowWidth()
        {
            double width = _narrow ? _pageWidth - 2 * _contentSide - ActionListChrome : ActionPanelWidth - ActionListChrome;
            if (width <= 0 || Math.Abs(_listRowHost.RowWidth - width) < 0.5)
                return;
            _listRowHost.RowWidth = width;
            RebindActionListLater();
        }

        private async void RebindActionListLater()
        {
            try
            {
                int serial = ++_listRebindSerial;
                await Task.Delay(ListRebindDelayMilliseconds);
                if (serial != _listRebindSerial || _closing)
                    return;
                ActionsView.ItemsSource = null;
                ActionsView.ItemsSource = _items;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* The scale BackgroundView draws its frame bitmaps at, in DIPs per bitmap pixel */
        private static double FrameScale(double width, double height)
        {
            double verticalWidth = GHApp.SimpleFrameLeftVerticalBitmap != null ? GHApp.SimpleFrameLeftVerticalBitmap.Width : 44;
            double horizontalHeight = GHApp.SimpleFrameTopHorizontalBitmap != null ? GHApp.SimpleFrameTopHorizontalBitmap.Height : 44;
            double sx = (width / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1.0, verticalWidth);
            double sy = (height / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1.0, horizontalHeight);
            return Math.Max(0.1, Math.Min(10.0, Math.Sqrt(Math.Max(0.0, sx * sy))));
        }

        /* The frame band's inner line plus a content margin on every side */
        private void ApplyFrameMargins()
        {
            double width = _pageWidth;
            double height = _pageHeight;
            if (width <= 0 || height <= 0)
                return;
            double band = FrameBandInnerEdge * FrameScale(width, height);
            double side = band + ContentMargin;
            _contentSide = side;
            Thickness padding = new Thickness(side, band + 8, side, band + 12);
            if (!MainGrid.Padding.Equals(padding))
                MainGrid.Padding = padding;
        }

        /* The keyboard column's layout pass. The keyboard takes the column's full width and the height that width
           gives it; in the two-column form it shrinks, keeping its aspect, only when the selectors above it and the
           legend and the fixed-height inspector under it would not fit. Any height left over goes to the column's empty
           last row. The inputs are the content area's size and the desired heights of the selectors and the legend at
           the column's width, none of which depends on the keyboard's height, so one pass settles it. */
        private void UpdateLeftColumnLayout()
        {
            if (_updatingLeftColumn)
                return;
            _updatingLeftColumn = true;
            try
            {
                double width = _narrow ? ContentGrid.Width : ContentGrid.Width - ActionPanelWidth - ContentGrid.ColumnSpacing;
                if (width <= 0)
                    return;
                bool measured = !_narrow && ContentGrid.Height > 0 && _geometry != null;
                double height = _geometry != null ? GHKeyboardViewLayout.PreferredHeight((float)width, _geometry) : 0;
                double selectors = 0;
                double legend = 0;
                double gaps = 0;
                if (measured)
                {
                    selectors = DesiredHeight(SelectorsLayout, width);
                    legend = LegendLayout.IsVisible ? DesiredHeight(LegendLayout, width) : 0;
                    gaps = (LeftColumn.RowDefinitions.Count - 1) * LeftColumn.RowSpacing;
                }
                ArrangeInspector(width);
                if (_geometry == null)
                    return;
                if (measured)
                {
                    double available = ContentGrid.Height - selectors - legend - InspectorCard.HeightRequest - gaps;
                    height = Math.Min(height, available);
                }
                height = Math.Max(MinCanvasHeight, Math.Floor(height));
                if (Math.Abs(KeyboardCanvas.HeightRequest - height) >= 0.5)
                    KeyboardCanvas.HeightRequest = height;
                if (!_columnSettled && (_narrow || ContentGrid.Height > 0))
                {
                    _columnSettled = true;
                    TryShowContent();
                }
            }
            finally
            {
                _updatingLeftColumn = false;
            }
        }

        /* The height a view asks for at a width with no height limit */
        private static double DesiredHeight(View view, double width)
        {
#if GNH_MAUI
            Size size = view.Measure(width, double.PositiveInfinity);
            return size.Height;
#else
            return view.Measure(width, double.PositiveInfinity).Request.Height;
#endif
        }

        /* The width a view asks for with no limits, with its own margin */
        private static double DesiredWidth(View view)
        {
#if GNH_MAUI
            Size size = view.Measure(double.PositiveInfinity, double.PositiveInfinity);
            return size.Width;
#else
            SizeRequest request = view.Measure(double.PositiveInfinity, double.PositiveInfinity,
                MeasureFlags.IncludeMargins);
            return request.Request.Width;
#endif
        }

        /* The title shares the pickers' row in the two-column form when the row has room for the title, every visible
           picker on one line and the command buttons. A width that cannot be measured yet counts as no room. */
        private bool TitleFitsInCommandRow()
        {
            if (_narrow || _pageWidth <= 0 || _contentSide <= 0)
                return false;
            double title = DesiredWidth(HeaderLabel) - HeaderLabel.Margin.HorizontalThickness;
            double buttons = DesiredWidth(CommandButtonsLayout) - CommandButtonsLayout.Margin.HorizontalThickness;
            if (title <= 0 || buttons <= 0)
                return false;
            double pickers = 0;
            foreach (View group in new View[] { LayoutPickerGroup, SizePickerGroup, MovementPickerGroup })
            {
                if (!group.IsVisible)
                    continue;
                double width = DesiredWidth(group);
                if (width <= 0)
                    return false;
                pickers += width;
            }
            if (pickers <= 0)
                return false;
            double available = _pageWidth - 2 * _contentSide;
            double spacing = CommandBarGrid.ColumnSpacing;
            double needed = title + TitleInRowGap + spacing + pickers + spacing + buttons + TitleFitAllowance;
            return needed <= available;
        }

        private void UpdateTitlePlacement()
        {
            bool inRow = TitleFitsInCommandRow();
            if (inRow == _titleInRow)
                return;
            _titleInRow = inRow;
            ArrangeCommandBar();
        }

        /* The command bar's three forms. Two-column: the title at the left of the pickers' row, level with the picker
           boxes, or centered in a row of its own above it, with the command buttons at the row's right end. One-view:
           the title, the pickers and the command buttons each in a row. */
        private void ArrangeCommandBar()
        {
            bool inRow = _titleInRow && !_narrow;
            Grid.SetRow(HeaderLabel, inRow ? 1 : 0);
            Grid.SetColumnSpan(HeaderLabel, inRow ? 1 : 3);
            HeaderLabel.HorizontalOptions = inRow ? LayoutOptions.Start : LayoutOptions.Center;
            HeaderLabel.VerticalOptions = inRow ? LayoutOptions.End : LayoutOptions.Start;
            HeaderLabel.HeightRequest = inRow ? CommandButtonHeight : -1;
            HeaderLabel.Margin = inRow ? new Thickness(0, 0, TitleInRowGap, 0)
                : new Thickness(0, 0, 0, TitleRowBottomMargin);

            Grid.SetColumn(PickersLayout, inRow ? 1 : 0);
            Grid.SetColumnSpan(PickersLayout, _narrow ? 3 : (inRow ? 1 : 2));

            Grid.SetRow(CommandButtonsLayout, _narrow ? 2 : 1);
            Grid.SetColumn(CommandButtonsLayout, _narrow ? 0 : 2);
            Grid.SetColumnSpan(CommandButtonsLayout, _narrow ? 3 : 1);
            CommandButtonsLayout.HorizontalOptions = _narrow ? LayoutOptions.Start : LayoutOptions.End;
            CommandButtonsLayout.Margin = _narrow ? new Thickness(0, CommandBarRowGap, 0, 0) : new Thickness(0);
        }

        /* The selectors head the keyboard column in both forms, so the actions panel starts level with them. Below
           NarrowWidth one view shows at a time: the keyboard with the selectors and the inspector, scrolling, or the
           action list with the inspector of a selected action under it. */
        private void ApplyViewMode()
        {
            ViewSegments.IsVisible = _narrow;
            ViewSegments.SelectedIndex = _showActions ? 1 : 0;
            double padding = _narrow ? NarrowSegmentTextPadding : WideSegmentTextPadding;
            foreach (GHSegmentedControl segments in new GHSegmentedControl[] { ContextSegments, LayerSegments, FilterSegments, ViewSegments })
                segments.TextPadding = padding;
            foreach (Label caption in new Label[] { LayoutLabel, SizeLabel, MovementLabel })
                caption.IsVisible = !_narrow;
            /* The one-view form always shows the compact keyboard */
            SizePickerGroup.IsVisible = !_narrow;
            _titleInRow = TitleFitsInCommandRow();
            ArrangeCommandBar();
            MoveLeftColumn(_narrow);
            MoveInspector(!_narrow || !_showActions);
            if (!_narrow)
            {
                ContentGrid.ColumnDefinitions[1].Width = new GridLength(ActionPanelWidth);
                ContentGrid.ColumnSpacing = 16;
                Grid.SetRow(ActionPanel, 0);
                Grid.SetRowSpan(ActionPanel, 2);
                Grid.SetColumn(ActionPanel, 1);
                ActionPanel.IsVisible = true;
                LeftScroll.IsVisible = false;
                LeftColumn.IsVisible = true;
                InspectorCard.IsVisible = true;
            }
            else
            {
                ContentGrid.ColumnDefinitions[1].Width = new GridLength(0);
                ContentGrid.ColumnSpacing = 0;
                Grid.SetRow(ActionPanel, 0);
                Grid.SetRowSpan(ActionPanel, 1);
                Grid.SetColumn(ActionPanel, 0);
                ActionPanel.IsVisible = _showActions;
                LeftScroll.IsVisible = !_showActions;
                InspectorCard.IsVisible = !_showActions || _selectedItem != null;
            }
            /* The inspector's buttons show glyphs in the two-column form only */
            ChangeButton.Glyph = _narrow ? null : ChangeGlyph;
            AddKeyButton.Glyph = _narrow ? null : AddGlyph;
            ClearButton.Glyph = _narrow ? null : ClearGlyph;
            RestoreButton.Glyph = _narrow ? null : RestoreGlyph;
            RefreshDetails();
            RequestLeftColumnLayout();
        }

        /* The keyboard column fills the content area's left column in the two-column form; in the one-view form it
           scrolls, and its empty last row takes no height */
        private void MoveLeftColumn(bool intoScrollView)
        {
            if (intoScrollView)
            {
                if (ReferenceEquals(LeftColumn.Parent, ContentGrid))
                {
                    ContentGrid.Children.Remove(LeftColumn);
                    LeftColumn.RowDefinitions[4].Height = new GridLength(0);
                    LeftScroll.Content = LeftColumn;
                }
            }
            else if (ReferenceEquals(LeftColumn.Parent, LeftScroll))
            {
                LeftScroll.Content = null;
                LeftColumn.RowDefinitions[4].Height = GridLength.Star;
                Grid.SetRow(LeftColumn, 0);
                Grid.SetColumn(LeftColumn, 0);
                ContentGrid.Children.Add(LeftColumn);
            }
        }

        /* The inspector sits in the keyboard column, under the legend; under the action list of the one-view form it
           takes the content area's second row */
        private void MoveInspector(bool intoKeyboardColumn)
        {
            if (intoKeyboardColumn)
            {
                if (ReferenceEquals(InspectorCard.Parent, ContentGrid))
                {
                    ContentGrid.Children.Remove(InspectorCard);
                    InspectorCard.Margin = new Thickness(0);
                    Grid.SetRow(InspectorCard, 3);
                    Grid.SetColumn(InspectorCard, 0);
                    LeftColumn.Children.Add(InspectorCard);
                }
            }
            else if (ReferenceEquals(InspectorCard.Parent, LeftColumn))
            {
                LeftColumn.Children.Remove(InspectorCard);
                InspectorCard.Margin = new Thickness(0, 12, 0, 0);
                Grid.SetRow(InspectorCard, 1);
                Grid.SetColumn(InspectorCard, 0);
                ContentGrid.Children.Add(InspectorCard);
            }
        }

        private void SetShowActions(bool show)
        {
            _showActions = show;
            ApplyViewMode();
        }

        private void ViewSegments_SelectedIndexChanged(object sender, EventArgs e)
        {
            int index = ViewSegments.SelectedIndex;
            if (index < 0)
                return;
            AppUtils.PlayButtonClickedSound();
            SetShowActions(index == 1);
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

        /* Writes the changed files and the Default Vi-Keys setting, comments out moved options-file lines and puts the
           frontend key map in use; writes nothing when nothing changed. Each layer is marked saved as soon as its file
           is written, so after a failure only what was not written still needs saving. A failure is logged and its
           reason returned; nothing is shown. */
        private bool TrySave(out string error)
        {
            error = null;
            if (_editor == null || !_editor.NeedsSave)
                return true;
            try
            {
                string newline = Environment.NewLine;
                IReadOnlyList<int> moved = _editor.OptionsFileLinesToComment;
                if (_editor.EngineLayerChanged || moved.Count > 0)
                {
                    GHKeyBindingFile.WriteKeyBindingsFile(GHApp.KeyBindingsFilePath, _editor.EngineBindings, newline);
                    _editor.MarkEngineSaved();
                }
                if (_editor.FrontendLayerChanged)
                {
                    GHKeyBindingFile.WriteKeymapFile(GHApp.KeymapFilePath, _editor.FrontendEntries, newline);
                    _editor.MarkFrontendSaved();
                    GHApp.ApplyKeyMap(GHKeyMapResolver.Create(_editor.FrontendEntries));
                }
                if (moved.Count > 0 && File.Exists(GHApp.OptionsFilePath))
                {
                    string note = "moved to " + GHKeyBindingFile.KeyBindingsFileName + " by the Key Bindings screen on "
                        + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    GHKeyBindingFile.CommentOutOptionsBindings(GHApp.OptionsFilePath, new List<int>(moved), note);
                }
                if (_editor.DefaultViKeysChanged)
                {
                    GHApp.DefaultVIKeys = _editor.DefaultViKeys;
                    Preferences.Set("DefaultVIKeys", _editor.DefaultViKeys);
                }
                _editor.MarkSaved();
                if (moved.Count > 0)
                {
                    /* The options file no longer holds the moved lines, so no earlier step can be undone */
                    _editor.ClearHistory();
                    UndoButton.IsEnabled = false;
                    RedoButton.IsEnabled = false;
                    ToastUndoButton.IsVisible = false;
                    ToastSwapButton.IsVisible = false;
                }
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

        /* Saves and closes; when saving fails, the player chooses between editing on and closing without saving */
        private async void SaveAndClose()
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
                        "Your key bindings could not be saved: " + error, "Close Without Saving", "Keep Editing");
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

        /* Escape outside a capture: the popups first, then the screen. While GHApp closes the pages for the app's exit
           the screen closes at once, saving once and asking nothing. */
        public void ClosePage()
        {
            bool forAppExit = GHApp.ClosingModalPagesForExit;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (forAppExit)
                        CloseForAppExit();
                    else if (MessagePopup.IsPopupOpen)
                        MessagePopup.ClosePopup();
                    else if (IsInPagePopupOpen)
                        ClosePopup(true);
                    else
                        SaveAndClose();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
        }

        private Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
                MessagePopup.ClosePopup();
            else if (IsInPagePopupOpen)
                ClosePopup(false);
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
            get { return SearchEntry.IsFocused || (PopupEntryBox.IsVisible && PopupEntry.IsFocused); }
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
                if ((key == '\r' || key == '\n') && !_capturedKey.IsEmpty && PopupOkButton.IsEnabled)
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
            if (IsInPagePopupOpen)
                return false;
            if (key == 26 || (isCtrl && (key == 'z' || key == 'Z')))
            {
                DoUndo();
                return true;
            }
            if (key == 25 || (isCtrl && (key == 'y' || key == 'Y')))
            {
                DoRedo();
                return true;
            }
            if ((key == '\r' || key == '\n') && _focusKey != GHPhysicalKey.None)
            {
                OpenActionPickerForSelectedKey();
                return true;
            }
            return false;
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
                if (_popupMode == PopupMode.ActionPicker)
                {
                    if (key == GHSpecialKey.Enter && !PopupEntry.IsFocused)
                    {
                        AssignPickerSelection(true);
                        return true;
                    }
                    if ((key == GHSpecialKey.Up || key == GHSpecialKey.Down) && !isCtrl && !isMeta)
                    {
                        MovePickerSelection(key == GHSpecialKey.Up ? -1 : 1);
                        return true;
                    }
                }
                return false;
            }
            if (IsTextBoxFocused)
                return false;
            if (isCtrl && !isMeta && key == GHSpecialKey.Z)
            {
                DoUndo();
                return true;
            }
            if (isCtrl && !isMeta && key == SpecialKeyY)
            {
                DoRedo();
                return true;
            }
            if (!isCtrl && !isMeta && !isShift && (!_narrow || !_showActions))
            {
                switch (key)
                {
                case GHSpecialKey.Left: MoveFocus(-1, 0); return true;
                case GHSpecialKey.Right: MoveFocus(1, 0); return true;
                case GHSpecialKey.Up: MoveFocus(0, -1); return true;
                case GHSpecialKey.Down: MoveFocus(0, 1); return true;
                case GHSpecialKey.Enter:
                    if (_focusKey != GHPhysicalKey.None)
                    {
                        OpenActionPickerForSelectedKey();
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
           types; while capturing, the first non-modifier key is taken here when its identity is known, else from the
           key press that follows */
        public bool HandlePhysicalKey(GHPhysicalKey key, bool isDown, string text)
        {
            if (_editor == null || !isDown)
                return false;
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return false;

            EnableEditingFromKeyboard(key);
            LearnKey(key, text);

            if (_popupMode != PopupMode.Capture)
                return false;
            if (key == GHPhysicalKey.Escape)
                return false;
            if ((key == GHPhysicalKey.Enter || key == GHPhysicalKey.NumpadEnter) && !_capturedKey.IsEmpty && PopupOkButton.IsEnabled)
            {
                AssignCaptured();
                return true;
            }
            bool shift = GHApp.ShiftDown;
            bool ctrl = GHApp.CtrlDown;
            bool alt = GHApp.AltDown;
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
            if (!string.IsNullOrEmpty(text) || !GHPhysicalKeys.IsAlphanumericBlock(key))
            {
                OnCaptured(GHKeyIdentity.From(key, text, shift, ctrl, alt));
                return true;
            }
            _capturePhysicalKey = key;
            return false;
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
           for a layout the player chose. */
        private bool CanLearnLayout()
        {
            if (GHApp.IsiOS)
                return _layoutChoiceIndex > 0;
            GHKeyboardLayout selected = _layoutChoiceIndex >= 0 && _layoutChoiceIndex < _layoutChoices.Count ? _layoutChoices[_layoutChoiceIndex] : null;
            return selected != null && _detectedLayout != null
                && string.Equals(selected.Id ?? "", _detectedLayout.Id ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /* Stores what a character key typed on its level when it differs from the selected layout */
        private void LearnKey(GHPhysicalKey key, string text)
        {
            if (_layout == null || _overrides == null || string.IsNullOrEmpty(text) || !GHPhysicalKeys.IsAlphanumericBlock(key)
                || key == GHPhysicalKey.Space)
                return;
            if (!CanLearnLayout())
                return;
            if (char.IsControl(text[0]) || text.Length > 2)
                return;
            bool ctrl = GHApp.CtrlDown;
            bool alt = GHApp.AltDown;
            bool altGr = (ctrl && alt) || (_isMac && alt && !ctrl);
            if ((ctrl || alt) && !altGr)
                return;
            GHKeyboardLevel level = GHKeyboardLayout.LevelOf(GHApp.ShiftDown, altGr);
            if (string.Equals(_layout.GetText(key, level), text, StringComparison.Ordinal))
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

        /* The main layer holds Close, and B saves and closes; an open popup's Cancel closes it with B */
        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(DoneButton);
            main.SetInitialFocus(DoneButton);
            main.Back = () =>
            {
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
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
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

    /* A category header: the category color as a bar, a chevron pointing down when expanded and right when collapsed,
       the name in letter-spaced capitals and a hairline to the right edge; a tap anywhere on the row collapses or
       expands the category. Where the host's headers do not collapse, the chevron is hidden, its column keeps its
       width, and the row takes no taps. */
    public sealed class KeyBindingsHeaderRowView : ContentView
    {
        private readonly IKeyBindingsRowHost _host;
        private readonly Label _label = new Label();
        private readonly Label _chevron;
        private readonly ContentView _bar = new ContentView();
        private readonly ContentView _rule = new ContentView();
        private KeyBindingsListItem _item;

        public KeyBindingsHeaderRowView(IKeyBindingsRowHost host)
        {
            _host = host;
            bool dark = GHApp.DarkMode;
            Grid grid = new Grid();
            grid.ColumnSpacing = 8;
            grid.Padding = new Thickness(0, 16, 12, 4);
            grid.BackgroundColor = GHColors.Transparent;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(KeyBindingsStyle.ChevronSize) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            grid.Children.Add(_bar);
            _chevron = KeyBindingsStyle.CreateChevronIcon(true, KeyBindingsStyle.SecondaryTextColor(dark));
            _chevron.VerticalOptions = LayoutOptions.Center;
            _chevron.HorizontalOptions = LayoutOptions.Center;
            _chevron.IsVisible = host.HeadersCollapse;
            Grid.SetColumn(_chevron, 1);
            grid.Children.Add(_chevron);
            _label.FontFamily = "LatoBold";
            _label.FontSize = 12;
            _label.CharacterSpacing = 1;
            _label.VerticalOptions = LayoutOptions.Center;
            _label.TextColor = GHSegmentedControl.BodyTextColor(dark);
            Grid.SetColumn(_label, 2);
            grid.Children.Add(_label);
            _rule.HeightRequest = 1;
            _rule.VerticalOptions = LayoutOptions.Center;
            _rule.BackgroundColor = KeyBindingsStyle.DividerColor(dark);
            _rule.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(_rule, 3);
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

        private void Item_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Fill();
        }

        private void Fill()
        {
            KeyBindingsListItem item = _item;
            if (item == null)
                return;
            _label.Text = (item.Title ?? "").ToUpperInvariant();
            KeyBindingsStyle.SetChevronDirection(_chevron, !item.IsCollapsed);
            SKColor c = GHKeyboardView.CategoryColor(item.Category);
            _bar.BackgroundColor = Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, 1.0);
        }
    }

    /* An action row: the name (bold with a dot when changed from the default) and the keys as chips in one
       right-aligned line that never wraps, at most MaxChips and a "+N" chip. The chips share the name's line when both
       fit at their measured widths, else they go to a line of their own under the name; when even that line is too
       narrow, fewer chips show and "+N" counts the rest. The decision is made only when the row is bound or its item
       changes, from the host's RowWidth and the texts' widths measured with Skia; the row never reacts to its own size,
       since a virtualized list must not have its items' structure changed during layout. A tap is reported to the host,
       and a tap on a key chip with its key: in the actions panel it selects the action, and a chip also shows its key
       on the keyboard. The first chip is created with the row; the others are created in order
       when a bound item first needs them, are hidden when unused and never removed, and each chip's gesture is set
       when the chip is created and never changes. On desktop the "+N" chip's tooltip lists the keys it counts. A
       selected row has the accent bar and fill; otherwise every other row in a category is banded. */
    public sealed class KeyBindingsActionRowView : ContentView
    {
        private const int MaxChips = 4;
        private const double SidePadding = 12;
        private const double VerticalPadding = 6;
        private const double LineSpacing = 4;
        private const double NameChipsGap = 12;
        private const double ChipSpacing = 6;
        private const double BarWidth = 3;
        private const double NameFontSize = 14;
        private const double DotFontSize = 9;
        private const double ChipFontSize = 12;
        private const double ChipHorizontalPadding = 6;

        /* Text measuring for the rows; UI thread only */
        private static GHSkiaFontPaint _measurePaint;

        private readonly IKeyBindingsRowHost _host;
        private readonly Grid _grid = new Grid();
        private readonly ContentView _bar = new ContentView();
        private readonly Label _name = new Label();
        private readonly StackLayout _chips = new StackLayout();
        private readonly View[] _chipViews = new View[MaxChips + 1];
        private readonly Label[] _chipLabels = new Label[MaxChips + 1];
#if GNH_MAUI
        private readonly string[] _chipTips = new string[MaxChips + 1];
#endif
        private readonly bool _dark;
        private KeyBindingsListItem _item;
        private bool _oneLine = true;
        /* The number of key chips shown before the "+N" chip */
        private int _shownChips = 0;

        public KeyBindingsActionRowView(IKeyBindingsRowHost host)
        {
            _host = host;
            _dark = GHApp.DarkMode;
            _grid.ColumnSpacing = 0;
            _grid.RowSpacing = 0;
            _grid.Padding = new Thickness(0, VerticalPadding, SidePadding, VerticalPadding);
            if (!GHApp.IsDesktop)
                _grid.MinimumHeightRequest = 44;
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(BarWidth) });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SidePadding - BarWidth) });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0) });
            Grid.SetRowSpan(_bar, 2);
            _grid.Children.Add(_bar);

            _name.FontFamily = "LatoRegular";
            _name.FontSize = NameFontSize;
            _name.VerticalOptions = LayoutOptions.Center;
            _name.LineBreakMode = LineBreakMode.WordWrap;
            _name.MaxLines = 2;
            _name.TextColor = GHSegmentedControl.BodyTextColor(_dark);
            Grid.SetColumn(_name, 2);
            _grid.Children.Add(_name);

            _chips.Orientation = StackOrientation.Horizontal;
            _chips.Spacing = ChipSpacing;
            _chips.HorizontalOptions = LayoutOptions.End;
            _chips.VerticalOptions = LayoutOptions.Center;
            _chips.Margin = new Thickness(NameChipsGap, 0, 0, 0);
            EnsureChip(0);
            Grid.SetColumn(_chips, 3);
            _grid.Children.Add(_chips);

            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += Row_Tapped;
            _grid.GestureRecognizers.Add(tap);
            UIUtils.SetViewCursorOnHandler(_grid, GameCursorType.Info);
            Content = _grid;
        }

        /* Creates the chips up to the slot, in order, each hidden and with its gesture */
        private void EnsureChip(int slot)
        {
            int i;
            for (i = 0; i <= slot && i <= MaxChips; i++)
            {
                if (_chipViews[i] != null)
                    continue;
                Label label = new Label();
                View chip = KeyBindingsStyle.CreateChip(label, false, _dark);
                chip.Margin = new Thickness(0);
                chip.IsVisible = false;
                int chipSlot = i;
                TapGestureRecognizer chipTap = new TapGestureRecognizer();
                chipTap.Tapped += (s, e) => Chip_Tapped(chipSlot);
                chip.GestureRecognizers.Add(chipTap);
                _chipLabels[i] = label;
                _chipViews[i] = chip;
                _chips.Children.Add(chip);
            }
        }

        private void Row_Tapped(object sender, EventArgs e)
        {
            try
            {
                if (_item != null)
                    _host.OnRowTapped(_item);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* A key chip reports its key; "No key", "+N" and "(internal)" are taps on the row */
        private void Chip_Tapped(int slot)
        {
            try
            {
                KeyBindingsListItem item = _item;
                if (item == null)
                    return;
                if (slot < _shownChips && slot < item.ChipKeys.Count)
                    _host.OnChipTapped(item, item.ChipKeys[slot]);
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

        private void Item_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Fill();
        }

        private void Fill()
        {
            KeyBindingsListItem item = _item;
            if (item == null)
                return;
            bool dark = _dark;
            FormattedString name = new FormattedString();
            Span title = new Span();
            title.Text = item.Title;
            title.FontFamily = item.IsChanged ? "LatoBold" : "LatoRegular";
            title.FontSize = NameFontSize;
            title.TextColor = GHSegmentedControl.BodyTextColor(dark);
            name.Spans.Add(title);
            if (item.IsChanged)
            {
                Span dot = new Span();
                dot.Text = " \u25CF";
                dot.FontFamily = "DejaVuSansMono";
                dot.FontSize = DotFontSize;
                dot.TextColor = GHSegmentedControl.AccentColor(dark);
                name.Spans.Add(dot);
            }
            _name.FormattedText = name;

            _bar.BackgroundColor = item.IsSelected ? GHSegmentedControl.AccentColor(dark) : GHColors.Transparent;
            _grid.BackgroundColor = item.IsSelected ? KeyBindingsStyle.SelectedRowFill(dark)
                : item.IsBanded ? KeyBindingsStyle.BandFill(dark) : GHColors.Transparent;
            ArrangeLines();
        }

        /* Chooses how many chips show and whether they share the name's line, from the host's RowWidth and the measured
           text widths; the grid placement changes only when the choice does */
        private void ArrangeLines()
        {
            KeyBindingsListItem item = _item;
            if (item == null)
                return;
            int count = item.Chips.Count;
            int shown = count > MaxChips ? MaxChips : count;
            double rowWidth = _host.RowWidth;
            double available = rowWidth > 0 ? rowWidth - 2 * SidePadding : double.PositiveInfinity;

            double chipsWidth = ChipsWidth(item, shown);
            while (shown > 1 && chipsWidth > available)
            {
                shown--;
                chipsWidth = ChipsWidth(item, shown);
            }
            double nameWidth = MeasureText(item.Title, item.IsChanged ? GHApp.LatoBold : GHApp.LatoRegular, NameFontSize);
            if (item.IsChanged)
                nameWidth += MeasureText(" \u25CF", GHApp.DejaVuSansMonoTypeface, DotFontSize);
            bool oneLine = nameWidth + NameChipsGap + chipsWidth <= available;
            _shownChips = shown;

            int i;
            for (i = 0; i <= MaxChips; i++)
            {
                string text = ChipText(item, i, shown);
                if (text == null)
                {
                    if (_chipViews[i] != null)
                    {
#if GNH_MAUI
                        if (GHApp.IsDesktop)
                            SetChipTip(i, null);
#endif
                        _chipViews[i].IsVisible = false;
                    }
                    continue;
                }
                EnsureChip(i);
#if GNH_MAUI
                if (GHApp.IsDesktop)
                    SetChipTip(i, i == shown && item.Chips.Count > shown ? HiddenChipsText(item, shown) : null);
#endif
                _chipLabels[i].Text = text;
                KeyBindingsStyle.SetChipStyle(_chipViews[i], _chipLabels[i], IsMutedChip(item, i, shown), _dark);
                _chipViews[i].IsVisible = true;
            }

            if (oneLine == _oneLine)
                return;
            _oneLine = oneLine;
            if (oneLine)
            {
                Grid.SetColumnSpan(_name, 1);
                _name.VerticalOptions = LayoutOptions.Center;
                Grid.SetRow(_chips, 0);
                Grid.SetColumn(_chips, 3);
                Grid.SetColumnSpan(_chips, 1);
                _chips.Margin = new Thickness(NameChipsGap, 0, 0, 0);
                _grid.RowSpacing = 0;
                _grid.RowDefinitions[1].Height = new GridLength(0);
            }
            else
            {
                Grid.SetColumnSpan(_name, 2);
                _name.VerticalOptions = LayoutOptions.Start;
                Grid.SetRow(_chips, 1);
                Grid.SetColumn(_chips, 2);
                Grid.SetColumnSpan(_chips, 2);
                _chips.Margin = new Thickness(0);
                _grid.RowSpacing = LineSpacing;
                _grid.RowDefinitions[1].Height = GridLength.Auto;
            }
        }

        /* The text of chip slot i when shown chips are listed: the keys, then "+N" for the rest; "No key" alone */
        private static string ChipText(KeyBindingsListItem item, int i, int shown)
        {
            int count = item.Chips.Count;
            if (count == 0)
                return i == 0 ? "No key" : null;
            if (i < shown)
                return item.Chips[i];
            if (i == shown && count > shown)
                return "+" + (count - shown).ToString(CultureInfo.InvariantCulture);
            return null;
        }

        private static bool IsMutedChip(KeyBindingsListItem item, int i, int shown)
        {
            return item.Chips.Count == 0 || i >= shown;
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
        /* A chip slot's desktop tooltip, null for none; set only when it changes */
        private void SetChipTip(int slot, string tip)
        {
            if (string.Equals(_chipTips[slot], tip, StringComparison.Ordinal))
                return;
            _chipTips[slot] = tip;
            ToolTipProperties.SetText(_chipViews[slot], tip);
        }
#endif

        /* The width of the chip line with shown chips and the "+N" chip, with the spacing between them */
        private static double ChipsWidth(KeyBindingsListItem item, int shown)
        {
            double width = 0;
            int chips = 0;
            int i;
            for (i = 0; i <= MaxChips; i++)
            {
                string text = ChipText(item, i, shown);
                if (text == null)
                    continue;
                width += MeasureText(text, GHApp.LatoRegular, ChipFontSize) + 2 * ChipHorizontalPadding + 2;
                chips++;
            }
            if (chips > 1)
                width += (chips - 1) * ChipSpacing;
            return Math.Ceiling(width);
        }

        private static double MeasureText(string text, SKTypeface typeface, double size)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            try
            {
                if (_measurePaint == null)
                    _measurePaint = new GHSkiaFontPaint();
                _measurePaint.Typeface = typeface ?? GHApp.LatoRegular ?? SKTypeface.Default;
                _measurePaint.TextSize = (float)size;
                return Math.Ceiling(_measurePaint.MeasureText(text)) + 1;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsActionRowView: measuring a text: " + ex.Message);
                return size * 0.6 * text.Length;
            }
        }
    }

    /* Colors and framed boxes of the Key Bindings screen. Text colors meet 4.5:1 and outlines 3:1 against the
       parchment (light mode, average luminance) and the dark marble (dark mode). */
    public static class KeyBindingsStyle
    {
        /* Captions and hints: dark gray on parchment, light gray on dark marble */
        public static Color SecondaryTextColor(bool dark)
        {
            return dark ? GHColors.LightGray : GHColors.DarkerGray;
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

        public static Color CardHeaderFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.10) : Color.FromRgba(0x5A / 255.0, 0x46 / 255.0, 0x30 / 255.0, 0.14);
        }

        /* Picker boxes */
        public static Color FieldFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.08) : Color.FromRgba(1.0, 1.0, 1.0, 0.55);
        }

        /* The search box is inset: darker than the card in light mode */
        public static Color SearchFill(bool dark)
        {
            return dark ? Color.FromRgba(0.0, 0.0, 0.0, 0.35) : Color.FromRgba(0x5A / 255.0, 0x46 / 255.0, 0x30 / 255.0, 0.10);
        }

        public static Color InfoBarFill(bool dark)
        {
            return AccentWithAlpha(dark, 0.12);
        }

        public static Color InfoBarStroke(bool dark)
        {
            return AccentWithAlpha(dark, 0.40);
        }

        /* The band of every other action row: 5.5% darker on parchment, 5.5% lighter on dark marble */
        public static Color BandFill(bool dark)
        {
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.055) : Color.FromRgba(0.0, 0.0, 0.0, 0.055);
        }

        public static Color SelectedRowFill(bool dark)
        {
            return AccentWithAlpha(dark, 0.15);
        }

        private static Color AccentWithAlpha(bool dark, double alpha)
        {
            return dark ? Color.FromRgba(0xC9 / 255.0, 0xCC / 255.0, 0xD1 / 255.0, alpha) : Color.FromRgba(0x8C / 255.0, 0x62 / 255.0, 0x00 / 255.0, alpha);
        }

        private static Color ChipStroke(bool muted, bool dark)
        {
            if (muted)
                return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.25) : Color.FromRgba(0.0, 0.0, 0.0, 0.25);
            return GHSegmentedControl.OutlineColor(dark);
        }

        private static Color ChipFill(bool muted, bool dark)
        {
            if (muted)
                return GHColors.Transparent;
            return dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.10) : Color.FromRgba(1.0, 1.0, 1.0, 0.60);
        }

        /* A rounded box with a 1 DIP outline: a Border under MAUI, a Frame under Xamarin.Forms */
        public static View CreateBox(View content, Color stroke, Color fill, double radius, Thickness padding)
        {
#if GNH_MAUI
            Border box = new Border();
            box.StrokeThickness = 1;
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

        /* A key chip: Lato 12 in a box of radius 4 with padding 6 x 2; a muted chip ("No key", "+N") has caption text
           and a faint outline */
        public static View CreateChip(string text, bool muted, bool dark)
        {
            Label label = new Label();
            label.Text = text;
            View chip = CreateChip(label, muted, dark);
            return chip;
        }

        public static View CreateChip(Label label, bool muted, bool dark)
        {
            label.FontFamily = "LatoRegular";
            label.FontSize = 12;
            label.LineBreakMode = LineBreakMode.NoWrap;
            label.VerticalOptions = LayoutOptions.Center;
            View chip = CreateBox(label, ChipStroke(muted, dark), ChipFill(muted, dark), 4, new Thickness(6, 2, 6, 2));
            chip.Margin = new Thickness(0, 0, 4, 4);
            chip.HorizontalOptions = LayoutOptions.Start;
            chip.VerticalOptions = LayoutOptions.Center;
            label.TextColor = muted ? SecondaryTextColor(dark) : GHSegmentedControl.BodyTextColor(dark);
            return chip;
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

        public static void SetChipStyle(View chip, Label label, bool muted, bool dark)
        {
            SetBoxColors(chip, ChipStroke(muted, dark), ChipFill(muted, dark));
            label.TextColor = muted ? SecondaryTextColor(dark) : GHSegmentedControl.BodyTextColor(dark);
        }

        /* A filter pill: the dot, if any, and the label in Lato 13 with 6 DIP between them, in a box of radius 14 and
           height 28, or 18 and 36 on touch platforms; SetFilterChipStyle gives its colors */
        public static View CreateFilterChip(Label label, View dot)
        {
            bool touch = !GHApp.IsDesktop;
            StackLayout content = new StackLayout();
            content.Orientation = StackOrientation.Horizontal;
            content.Spacing = 6;
            content.VerticalOptions = LayoutOptions.Center;
            if (dot != null)
                content.Children.Add(dot);
            label.FontFamily = "LatoRegular";
            label.FontSize = 13;
            label.LineBreakMode = LineBreakMode.NoWrap;
            label.VerticalOptions = LayoutOptions.Center;
            content.Children.Add(label);
            View chip = CreateBox(content, GHColors.Transparent, GHColors.Transparent, touch ? 18 : 14,
                new Thickness(10, 0, 10, 0));
            chip.HeightRequest = touch ? 36 : 28;
            chip.Margin = new Thickness(0, 0, 6, 6);
            chip.HorizontalOptions = LayoutOptions.Start;
            chip.VerticalOptions = LayoutOptions.Center;
            return chip;
        }

        /* A selected filter pill is filled with the accent color; the others have the field's fill and the outline */
        public static void SetFilterChipStyle(View chip, Label label, bool selected, bool dark)
        {
            if (selected)
            {
                Color accent = GHSegmentedControl.AccentColor(dark);
                SetBoxColors(chip, accent, accent);
                label.TextColor = GHSegmentedControl.AccentTextColor(dark);
                label.FontFamily = "LatoBold";
            }
            else
            {
                SetBoxColors(chip, GHSegmentedControl.OutlineColor(dark), FieldFill(dark));
                label.TextColor = GHSegmentedControl.BodyTextColor(dark);
                label.FontFamily = "LatoRegular";
            }
        }
    }
}
