using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using SkiaSharp;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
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
       and redo outside text boxes; the arrows move the focus on the drawn keyboard and Enter opens its action picker.
       With a controller, B saves and closes; rebinding itself needs a keyboard. */
    public partial class KeyBindingsPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage,
        IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IPhysicalKeyListeningPage
    {
        public const string LayoutPreferenceKey = "KeyBindingsKeyboardLayout";
        public const string SizePreferenceKey = "KeyBindingsKeyboardSize";
        public const string LearnedLayoutPreferencePrefix = "KeyBindingsLearnedLayout_";
        public const string AutoLayoutId = "auto";
        private const double NarrowWidth = 1024.0;
        private const int ToastMilliseconds = 8000;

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
        private readonly GHKeyBindingEditor _editor;
        private readonly bool _isMac;
        private readonly bool _openedWithController;
        private GHKeyboardView _keyboardView = new GHKeyboardView();
        private readonly List<GHKeyboardLayout> _layoutChoices = new List<GHKeyboardLayout>();
        private readonly List<CustomImageButton> _contextButtons = new List<CustomImageButton>();
        private readonly List<KeyValuePair<GHKeyboardLayer, CustomImageButton>> _layerButtons = new List<KeyValuePair<GHKeyboardLayer, CustomImageButton>>();
        private readonly ObservableCollection<KeyBindingsListItem> _items = new ObservableCollection<KeyBindingsListItem>();
        private readonly List<KeyBindingsListItem> _allItems = new List<KeyBindingsListItem>();
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();
        private Label _layerHint;

        private GHKeyboardLayout _detectedLayout;
        private GHKeyboardLayout _layout;
        private GHKeyboardLayoutOverrides _overrides;
        private string _layoutChoiceId = AutoLayoutId;
        private GHKeyboardSize _size = GHKeyboardSize.Full;
        private GHKeyboardGeometry _geometry;
        private GHKeyboardViewLayout _viewLayout;
        private float _viewLayoutWidth = -1f;
        private float _viewLayoutHeight = -1f;
        private Dictionary<GHPhysicalKey, GHKeyCapState> _states = new Dictionary<GHPhysicalKey, GHKeyCapState>();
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
        private ActionFilter _filter = ActionFilter.All;
        private bool _narrow = false;
        private bool _showActions = false;
        private bool _updatingPickers = false;
        private bool _closing = false;
        private double _pageWidth = 0;
        private double _pageHeight = 0;

        private PopupMode _popupMode = PopupMode.None;
        private GHKeyIdentity _popupKey;
        private GHKeyContextKind _popupContext;
        private List<KeyBindingsListItem> _pickerCandidates = new List<KeyBindingsListItem>();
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
            _gamePage = gamePage;
            _isMac = GHApp.IsMacOS || GHApp.IsiOS;
            _openedWithController = GHGamepadService.IsActive;
            _catalog = GHApp.KeyBindingCatalog;

            ApplyDarkMode();
            KeyboardCanvas.MousePointer += KeyboardCanvas_MousePointer;
            ActionsView.ItemTemplate = new KeyBindingsListTemplateSelector(this);
            ActionsView.ItemsSource = _items;

            InitializeLayouts();
            InitializeSelectors();
            InitializeGamepadNavigation();

            if (_catalog != null)
                _editor = CreateEditor(_catalog);

            if (_editor == null)
            {
                SetEditingAvailable(false);
                ShowNote("Key bindings cannot be changed with this version of the game library.");
                return;
            }

            if (_openedWithController)
            {
                SetEditingAvailable(false);
                ShowNote("A keyboard is needed to change key bindings.");
            }
            else
                ShowLayoutNote();

            PendingLabel.IsVisible = _editor.IsRunningGame;
            BuildActionItems();
            RefreshAll();
        }

        /* ---------- Setup ---------- */

        private GHKeyBindingEditor CreateEditor(GHKeyBindingCatalog catalog)
        {
            GHOptionsFileBindings optionsFile = GHOptionsFileBindings.Empty;
            GHEngineBindings engine = new GHEngineBindings();
            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>();
            try
            {
                optionsFile = GHKeyBindingFile.ReadOptionsFileBindings(GHApp.OptionsFilePath, catalog);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.OptionsFileName + ": " + ex.Message);
            }
            try
            {
                engine = GHKeyBindingFile.ReadKeyBindingsFile(GHApp.KeyBindingsFilePath, catalog).Bindings;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.KeyBindingsFileName + ": " + ex.Message);
            }
            try
            {
                entries = GHKeyBindingFile.ReadKeymapFile(GHApp.KeymapFilePath).Entries;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: " + GHKeyBindingFile.KeymapFileName + ": " + ex.Message);
            }

            GHKeyBindingsEngineState state = GHApp.KeyBindingsEngineState;
            bool isRunningGame = state != null;
            if (!isRunningGame && _gamePage != null)
                GHApp.MaybeWriteGHLog("KeyBindingsPage: opened from a game that has published no key input state");
            bool restOnSpace = isRunningGame && string.Equals(GHApp.GetLiveCommandName(' '), "wait", StringComparison.Ordinal);
            bool defaultViKeys = Preferences.Get("DefaultVIKeys", false);
            try
            {
                return new GHKeyBindingEditor(catalog, optionsFile, engine, entries, defaultViKeys, restOnSpace, isRunningGame,
                    isRunningGame ? state.Scheme : null, isRunningGame ? GHApp.RunningEngineBindings : null, CurrentPlatform(),
                    GHGamepadKeyMap.BridgeActive, GHApp.IsSteam);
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

        private void ApplyDarkMode()
        {
            bool dark = GHApp.DarkMode;
            Color text = dark ? GHColors.White : GHColors.Black;
            HeaderLabel.TextColor = text;
            foreach (Label label in new Label[] { LayoutLabel, KeyboardNoteLabel, PendingLabel, MovementLabel, MovementNoteLabel, ContextLabel,
                LayerLabel, DetailsTitleLabel, DetailsTextLabel, DefaultLabel, SourceLabel, LegacyBannerLabel })
                label.TextColor = text;
            foreach (Picker picker in new Picker[] { LayoutPicker, SizePicker, MovementPicker })
            {
                picker.TextColor = text;
                picker.TitleColor = text;
            }
            SearchEntry.TextColor = text;
            PopupFrame.BackgroundColor = dark ? GHColors.MsgBoxDarkModeBkgColor : GHColors.MsgBoxLightModeBkgColor;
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
            LayoutPicker.SelectedIndex = index;
            SizePicker.ItemsSource = new List<string> { "Full", "Tenkeyless", "Compact" };
            SizePicker.SelectedIndex = sizeIndex;
            _updatingPickers = false;
            ApplyLayoutChoice(index);
        }

        /* The chosen layout with the characters learned for it */
        private void ApplyLayoutChoice(int index)
        {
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
        }

        private void InitializeSelectors()
        {
            _updatingPickers = true;
            MovementPicker.ItemsSource = new List<string> { "Number pad (default)", "Vi-keys" };
            _updatingPickers = false;

            string[] contexts = { "While playing", "Choosing a location", "Choosing a direction" };
            int i;
            for (i = 0; i < contexts.Length; i++)
            {
                CustomImageButton button = CreateToggleButton(contexts[i], 150);
                GHKeyContextKind context = GHKeyContextKind.Play + i;
                button.Clicked += (s, e) => SetContext(context);
                _contextButtons.Add(button);
                ContextLayout.Children.Add(button);
            }

            BuildLayerButtons();
        }

        /* None, Shift, Ctrl, Ctrl+Shift, Alt, Alt+Shift, and AltGr when the layout has AltGr characters */
        private void BuildLayerButtons()
        {
            foreach (KeyValuePair<GHKeyboardLayer, CustomImageButton> kv in _layerButtons)
                LayerLayout.Children.Remove(kv.Value);
            if (_layerHint != null)
                LayerLayout.Children.Remove(_layerHint);
            _layerButtons.Clear();

            List<GHKeyboardLayer> layers = new List<GHKeyboardLayer>
            {
                GHKeyboardLayer.None, GHKeyboardLayer.Shift, GHKeyboardLayer.Ctrl, GHKeyboardLayer.CtrlShift, GHKeyboardLayer.Alt, GHKeyboardLayer.AltShift,
            };
            bool altGr = !_isMac && _layout != null && _layout.HasAltGr;
            if (altGr)
                layers.Add(GHKeyboardLayer.AltGr);
            else if (_latchedLayer == GHKeyboardLayer.AltGr)
                _latchedLayer = GHKeyboardLayer.None;
            foreach (GHKeyboardLayer layer in layers)
            {
                GHKeyboardLayer l = layer;
                CustomImageButton button = CreateToggleButton(GHKeyboardViewStates.LayerDisplayName(layer, _isMac), layer == GHKeyboardLayer.None ? 70 : 100);
                button.Clicked += (s, e) => SetLatchedLayer(l);
                _layerButtons.Add(new KeyValuePair<GHKeyboardLayer, CustomImageButton>(layer, button));
                LayerLayout.Children.Add(button);
            }
            if (_layerHint == null)
            {
                _layerHint = new Label();
                _layerHint.Text = "hold a key to peek";
                _layerHint.FontFamily = "Underwood";
                _layerHint.FontSize = 12;
                _layerHint.VerticalOptions = LayoutOptions.Center;
                _layerHint.TextColor = GHApp.DarkMode ? GHColors.LightGray : GHColors.DarkGray;
            }
            LayerLayout.Children.Add(_layerHint);
            RefreshLayerButtons();
        }

        private static CustomImageButton CreateToggleButton(string text, double width)
        {
            CustomImageButton button = new CustomImageButton();
            button.Text = text;
            button.FontFamily = "Diablo";
            button.FontSize = 12;
            button.WidthRequest = width;
            button.HeightRequest = 32;
            button.BackgroundColor = GHColors.Transparent;
            button.TextColor = GHColors.White;
            button.VerticalOptions = LayoutOptions.Center;
            return button;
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
            KeyboardNoteLabel.IsVisible = !string.IsNullOrEmpty(text);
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
        }

        private void RefreshContextButtons()
        {
            int i;
            for (i = 0; i < _contextButtons.Count; i++)
                _contextButtons[i].TextColor = (GHKeyContextKind.Play + i) == _context ? GHColors.TitleGoldColor : GHColors.White;
        }

        private void RefreshLayerButtons()
        {
            foreach (KeyValuePair<GHKeyboardLayer, CustomImageButton> kv in _layerButtons)
            {
                if (kv.Key == _shownLayer)
                    kv.Value.TextColor = GHColors.TitleGoldColor;
                else if (kv.Key == _latchedLayer)
                    kv.Value.TextColor = GHColors.LightYellow;
                else
                    kv.Value.TextColor = GHColors.White;
            }
        }

        private void RefreshBanner()
        {
            GHOptionsFileBindings options = _editor.OptionsFile;
            int count = options.Items.Count;
            int kept = options.Kept.Count;
            if (count == 0 && kept == 0)
            {
                LegacyBannerLayout.IsVisible = false;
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
            LegacyBannerLayout.IsVisible = true;
        }

        private void RebuildStates()
        {
            _shownLayer = EffectiveLayer();
            RefreshLayerButtons();
            _states = GHKeyboardViewStates.BuildAll(_geometry, _shownLayer, _context, _layout, _editor != null ? _editor.Resolver : null, _isMac);
            InvalidateLayout();
        }

        private void InvalidateLayout()
        {
            _viewLayout = null;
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

        private GHKeyboardViewLayout EnsureViewLayout(float width, float height)
        {
            if (_viewLayout != null && Math.Abs(_viewLayoutWidth - width) < 0.5f && Math.Abs(_viewLayoutHeight - height) < 0.5f)
                return _viewLayout;
            Dictionary<GHPhysicalKey, GHKeyCapState> states = _states;
            GHKeyboardView view = _keyboardView;
            if (view == null)
                return null;
            _viewLayout = GHKeyboardViewLayout.Build(width, height, _geometry, view.MeasureText,
                k =>
                {
                    GHKeyCapState s;
                    return states.TryGetValue(k, out s) ? s.Label : null;
                },
                k =>
                {
                    GHKeyCapState s;
                    return states.TryGetValue(k, out s) ? s.Corner : GHKeyboardViewLayout.DefaultCornerText(k, _isMac);
                });
            _viewLayoutWidth = width;
            _viewLayoutHeight = height;
            return _viewLayout;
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
            HashSet<GHPhysicalKey> result = new HashSet<GHPhysicalKey>();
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
            HashSet<GHPhysicalKey> result = new HashSet<GHPhysicalKey>();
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

        private GHPhysicalKey HitTest(SKPoint pixelLocation)
        {
            GHKeyboardViewLayout layout = _viewLayout;
            if (layout == null)
                return GHPhysicalKey.None;
            float scale = CanvasScale((int)KeyboardCanvas.CanvasSize.Width);
            return layout.HitTest(pixelLocation.X / scale, pixelLocation.Y / scale);
        }

        /* A tap or left click selects a key and opens its action picker; on a modifier key it latches that layer.
           A right click only selects. */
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
                        SelectKey(key);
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
            KeyboardCanvas.InvalidateSurface();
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

        private void GHApp_ModifiersChanged()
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

        private void SelectKey(GHPhysicalKey key)
        {
            _selectedKey = key;
            _focusKey = key;
            SetSelectedItem(null);
            RefreshDetails();
            KeyboardCanvas.InvalidateSurface();
        }

        /* The arrows move the focus to the nearest key in their direction */
        private void MoveFocus(int dx, int dy)
        {
            GHKeyboardViewLayout layout = _viewLayout;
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
            KeyboardCanvas.InvalidateSurface();
        }

        /* ---------- Details bar ---------- */

        private void RefreshDetails()
        {
            ShowInActionsButton.IsVisible = false;
            if (_editor == null)
                return;
            bool editable = !_openedWithController;
            KeyBindingsListItem item = _selectedItem;
            if (item != null && !item.IsHeader)
            {
                DetailsTitleLabel.Text = "Selected: " + item.Title + (string.IsNullOrEmpty(item.Description) ? "" : "  (" + item.Description + ")");
                DetailsTextLabel.Text = item.KeysText.Length > 0 ? "Keys: " + item.KeysText : "No key";
                ChangeButton.IsVisible = false;
                ClearButton.IsVisible = false;
                RestoreButton.IsVisible = false;
                AddKeyButton.IsVisible = true;
                AddKeyButton.IsEnabled = editable;
                DefaultLabel.Text = item.DefaultKeysText.Length > 0 ? "Default: " + item.DefaultKeysText : "Default: (none)";
                SourceLabel.Text = "";
                return;
            }

            AddKeyButton.IsVisible = false;
            GHKeyCapState state;
            if (_selectedKey == GHPhysicalKey.None || !_states.TryGetValue(_selectedKey, out state))
            {
                DetailsTitleLabel.Text = "Select a key or an action.";
                DetailsTextLabel.Text = "";
                ChangeButton.IsVisible = false;
                ClearButton.IsVisible = false;
                RestoreButton.IsVisible = false;
                DefaultLabel.Text = "";
                SourceLabel.Text = "";
                return;
            }

            string keyText = state.Identity.IsEmpty ? GHKeyboardViewLayout.DefaultCornerText(_selectedKey, _isMac)
                : GHKeyBindingCommandText.KeyDisplayText(state.Identity, _isMac);
            GHKeyBindingDisplay d = state.Display;
            ChangeButton.IsVisible = true;
            ClearButton.IsVisible = true;
            RestoreButton.IsVisible = true;
            ShowInActionsButton.IsVisible = _narrow && d != null && d.HasAction;

            if (state.Has(GHKeyCapFlags.Modifier))
            {
                DetailsTitleLabel.Text = "Selected: " + keyText;
                DetailsTextLabel.Text = "A modifier key: click it to show its layer, or hold it.";
                SetKeyButtons(false, false, false);
                DefaultLabel.Text = "";
                SourceLabel.Text = "";
                return;
            }
            if (state.Has(GHKeyCapFlags.Reserved) || state.Has(GHKeyCapFlags.Unavailable))
            {
                DetailsTitleLabel.Text = "Selected: " + keyText + (state.Has(GHKeyCapFlags.Reserved) ? "  (reserved)" : "  (not available)");
                DetailsTextLabel.Text = state.LockReason ?? "";
                SetKeyButtons(false, false, false);
                DefaultLabel.Text = "";
                SourceLabel.Text = "";
                return;
            }

            string action = d != null && d.HasAction ? GHKeyBindingCommandText.ActionDisplayName(d.Action, _isMac) : "(nothing)";
            string description = d != null ? ActionDescription(d.Action) : null;
            DetailsTitleLabel.Text = "Selected: " + keyText + "  ->  " + action + (string.IsNullOrEmpty(description) ? "" : "  (" + description + ")");

            List<string> lines = new List<string>();
            if (state.LockReason != null)
                lines.Add(state.LockReason + ".");
            if (state.Has(GHKeyCapFlags.DefaultBehavior))
                lines.Add(action + " is this key's default behavior.");
            if (state.Has(GHKeyCapFlags.Positional) && d != null)
                lines.Add("Acts as the US letter " + char.ToUpperInvariant((char)d.PositionalLetter) + " on this key.");
            if (d != null && (d.Flags & GHKeyBindingFlags.HiddenByFrontendEntry) != 0 && d.HiddenEngineAction.Kind != GHKeyTargetKind.None)
                lines.Add(keyText + ": " + action + " here; " + GHKeyBindingCommandText.ActionDisplayName(d.HiddenEngineAction, _isMac)
                    + " in prompts and from its button.");
            if (state.Has(GHKeyCapFlags.Overridden))
                lines.Add("This context's own binding overrides the key's movement.");
            if (state.Has(GHKeyCapFlags.Internal))
                lines.Add("An internal key of the game.");
            if (state.Has(GHKeyCapFlags.Pending))
                lines.Add("Takes effect when you next start or load a game.");
            DetailsTextLabel.Text = string.Join(" ", lines.ToArray());

            bool locked = state.Has(GHKeyCapFlags.SchemeKey) || state.Has(GHKeyCapFlags.CountDigit);
            bool isSpecial = d != null && d.Action.Kind == GHKeyTargetKind.Name && _catalog != null && _catalog.IsSpecialKey(d.Action.Name)
                && d.Layer != GHKeyBindingLayer.Frontend;
            SetKeyButtons(editable && !locked, editable && !locked && d != null && d.HasAction && !isSpecial,
                editable && state.Has(GHKeyCapFlags.Changed));

            if (d != null)
            {
                string def = d.DefaultAction.Kind != GHKeyTargetKind.None && d.DefaultAction.Kind != GHKeyTargetKind.Nothing
                    ? GHKeyBindingCommandText.ActionDisplayName(d.DefaultAction, _isMac) : "(none)";
                DefaultLabel.Text = "Default: " + def;
                SourceLabel.Text = "Source: " + SourceText(d);
            }
        }

        private void SetKeyButtons(bool change, bool clear, bool restore)
        {
            ChangeButton.IsEnabled = change;
            ClearButton.IsEnabled = clear;
            RestoreButton.IsEnabled = restore;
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

        private void BuildActionItems()
        {
            _allItems.Clear();
            List<KeyBindingsListItem> actions = new List<KeyBindingsListItem>();

            GHMoveDir[] dirs = { GHMoveDir.N, GHMoveDir.NE, GHMoveDir.E, GHMoveDir.SE, GHMoveDir.S, GHMoveDir.SW, GHMoveDir.W, GHMoveDir.NW };
            GHMoveMode[] modes = { GHMoveMode.Step, GHMoveMode.Far, GHMoveMode.Run };
            foreach (GHMoveMode mode in modes)
            {
                foreach (GHMoveDir dir in dirs)
                    actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(dir, mode), _catalog, _isMac, null));
            }
            actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(GHMoveDir.Up, GHMoveMode.Step), _catalog, _isMac, null));
            actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromMove(GHMoveDir.Down, GHMoveMode.Step), _catalog, _isMac, null));

            HashSet<string> zoomCommands = new HashSet<string>(StringComparer.Ordinal);
            foreach (GHGuiAction gui in GHGuiKeyBindings.AllActions)
            {
                List<GHKeyTarget> also = new List<GHKeyTarget>();
                foreach (KeyValuePair<string, GHGuiAction> z in ZoomPairs)
                {
                    if (z.Value == gui && _catalog.IsCommand(z.Key))
                    {
                        also.Add(GHKeyTarget.FromName(z.Key));
                        zoomCommands.Add(z.Key);
                    }
                }
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromGui(gui), _catalog, _isMac, also));
            }

            foreach (GHCatalogCommand c in _catalog.Commands)
            {
                if (!GHKeyBindingCommandText.IsOffered(c) || zoomCommands.Contains(c.Name) || _catalog.IsSpecialKey(c.Name))
                    continue;
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromName(c.Name), _catalog, _isMac, null, c.Description));
            }
            foreach (GHCatalogSpecialKey s in _catalog.SpecialKeys)
            {
                if (!s.IsNamed)
                    continue;
                actions.Add(KeyBindingsListItem.ForAction(GHKeyTarget.FromName(s.Name), _catalog, _isMac, null));
            }

            Array categories = Enum.GetValues(typeof(GHKeyBindingCategory));
            foreach (GHKeyBindingCategory category in categories)
            {
                List<KeyBindingsListItem> inCategory = actions.FindAll(a => a.Category == category);
                if (inCategory.Count == 0)
                    continue;
                if (category != GHKeyBindingCategory.Movement)
                    inCategory.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
                _allItems.Add(KeyBindingsListItem.ForHeader(category));
                _allItems.AddRange(inCategory);
            }
        }

        private GHKeyBindingResolver DefaultResolver()
        {
            if (_defaultResolver != null && _defaultResolverViKeys == _editor.DefaultViKeys)
                return _defaultResolver;
            GHKeyBindingResolverInput input = _editor.Resolver.Input;
            input.OptionsFile = GHOptionsFileBindings.Empty;
            input.EngineBindings = null;
            input.RunningEngineBindings = null;
            input.RunningScheme = null;
            input.FrontendEntries = new List<GHKeyMapEntry>();
            _defaultResolver = new GHKeyBindingResolver(input);
            _defaultResolverViKeys = _editor.DefaultViKeys;
            return _defaultResolver;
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

        private void RebuildShownItems()
        {
            string search = (SearchEntry.Text ?? "").Trim();
            List<KeyBindingsListItem> shown = new List<KeyBindingsListItem>();
            KeyBindingsListItem header = null;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (item.IsHeader)
                {
                    header = item;
                    continue;
                }
                if (search.Length > 0 && !item.MatchesSearch(search))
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
                shown.Add(item);
            }

            bool same = shown.Count == _items.Count;
            int i;
            for (i = 0; same && i < shown.Count; i++)
                same = ReferenceEquals(shown[i], _items[i]);
            if (!same)
            {
                _items.Clear();
                foreach (KeyBindingsListItem item in shown)
                    _items.Add(item);
            }
            FilterAllButton.TextColor = _filter == ActionFilter.All ? GHColors.TitleGoldColor : GHColors.White;
            FilterChangedButton.TextColor = _filter == ActionFilter.Changed ? GHColors.TitleGoldColor : GHColors.White;
            FilterNoKeyButton.TextColor = _filter == ActionFilter.NoKey ? GHColors.TitleGoldColor : GHColors.White;
        }

        private void SearchEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_editor != null)
                RebuildShownItems();
        }

        private void FilterButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            if (sender == FilterChangedButton)
                _filter = ActionFilter.Changed;
            else if (sender == FilterNoKeyButton)
                _filter = ActionFilter.NoKey;
            else
                _filter = ActionFilter.All;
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
            KeyboardCanvas.InvalidateSurface();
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

        private void ApplyResult(GHKeyBindingEditResult result, GHKeyIdentity swapB, bool allowSwap)
        {
            if (result == null)
                return;
            if (!result.Succeeded)
            {
                ShowToast(result.RefusalReason, false, false);
                return;
            }
            if (!result.Changed)
                return;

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
            ApplyResult(_editor.SetScheme(viKeys), default(GHKeyIdentity), false);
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
            if (reset)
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
            bool move = await AppUtils.DisplayMessageBox(this, "Move Bindings Here?", message, "Move", "Cancel");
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
            ApplyResult(_editor.Swap(_toastSwapA, _toastSwapB, _toastSwapContext), default(GHKeyIdentity), false);
            RefreshAll();
        }

        /* ---------- Popups ---------- */

        private bool IsInPagePopupOpen
        {
            get { return _popupMode != PopupMode.None; }
        }

        private void ShowPopup(PopupMode mode, string title, string message, bool entry, string okText, string cancelText)
        {
            _popupMode = mode;
            PopupTitleLabel.Text = title;
            PopupMessageLabel.Text = message ?? "";
            PopupMessageLabel.IsVisible = !string.IsNullOrEmpty(message);
            PopupEntry.IsVisible = entry;
            PopupEntry.Text = "";
            PopupListLayout.Children.Clear();
            PopupOkButton.Text = okText ?? "OK";
            PopupOkButton.IsVisible = okText != null;
            PopupOkButton.IsEnabled = true;
            PopupCancelButton.Text = cancelText ?? "Cancel";
            PopupScrollView.IsVisible = true;
            PopupGrid.IsVisible = true;
            if (entry && !_openedWithController)
                PopupEntry.Focus();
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
            PopupListLayout.Children.Clear();
            PopupGrid.IsVisible = false;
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
                PickFirstCandidate();
                break;
            default:
                ClosePopup(false);
                break;
            }
        }

        private void PopupEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_popupMode == PopupMode.ActionPicker)
                FillActionPickerList();
            else if (_popupMode == PopupMode.KeyCode)
                RefreshKeyCodePopup();
        }

        private void PopupEntry_Completed(object sender, EventArgs e)
        {
            if (_popupMode == PopupMode.ActionPicker)
                PickFirstCandidate();
            else if (_popupMode == PopupMode.KeyCode)
                ApplyKeyCode();
        }

        private View CreatePopupRow(string text, Color barColor, bool bold, Action tapped)
        {
            Grid row = new Grid();
            row.ColumnSpacing = 6;
            row.Padding = new Thickness(2, 3, 2, 3);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            BoxView bar = new BoxView();
            bar.Color = barColor;
            row.Children.Add(bar);
            Label label = new Label();
            label.Text = text;
            label.FontFamily = bold ? "LatoBold" : "LatoRegular";
            label.FontSize = 15;
            label.TextColor = GHColors.White;
            label.VerticalOptions = LayoutOptions.Center;
            Grid.SetColumn(label, 1);
            row.Children.Add(label);
            if (tapped != null)
            {
                TapGestureRecognizer tap = new TapGestureRecognizer();
                tap.Tapped += (s, e) =>
                {
                    try
                    {
                        tapped();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                };
                row.GestureRecognizers.Add(tap);
                UIUtils.SetViewCursorOnHandler(row, GameCursorType.Info);
            }
            return row;
        }

        private static Color ToColor(SKColor c)
        {
            return Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, c.Alpha / 255.0);
        }

        /* The action picker of a key: its current action first, then every action valid in the context by category,
           and Send a key code... last */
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
            _popupKey = id;
            _popupContext = context;
            _pickerCandidates.Clear();
            ShowPopup(PopupMode.ActionPicker, "Action for " + GHKeyBindingCommandText.KeyDisplayText(id, _isMac),
                ContextDisplayName(context), true, null, "Cancel");
            PopupEntry.Placeholder = "Search actions";
            FillActionPickerList();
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

        private void FillActionPickerList()
        {
            PopupListLayout.Children.Clear();
            _pickerCandidates.Clear();
            string search = (PopupEntry.Text ?? "").Trim();
            GHKeyBindingDisplay current = _editor.Resolver.Resolve(_popupKey, _popupContext);
            if (current.HasAction && search.Length == 0)
            {
                string text = "Current: " + GHKeyBindingCommandText.ActionDisplayName(current.Action, _isMac);
                PopupListLayout.Children.Add(CreatePopupRow(text, ToColor(GHKeyboardView.CategoryColor(
                    GHKeyBindingCommandText.ActionCategory(current.Action, _catalog))), true, null));
            }

            GHKeyBindingCategory? lastCategory = null;
            foreach (KeyBindingsListItem item in _allItems)
            {
                if (item.IsHeader || !IsValidInContext(item, _popupContext))
                    continue;
                if (search.Length > 0 && !item.MatchesSearch(search))
                    continue;
                if (lastCategory == null || lastCategory.Value != item.Category)
                {
                    lastCategory = item.Category;
                    Label header = new Label();
                    header.Text = GHKeyBindingCommandText.CategoryDisplayName(item.Category);
                    header.FontFamily = "Immortal";
                    header.FontSize = 15;
                    header.TextColor = GHColors.TitleGoldColor;
                    header.Margin = new Thickness(0, 6, 0, 0);
                    PopupListLayout.Children.Add(header);
                }
                KeyBindingsListItem it = item;
                _pickerCandidates.Add(it);
                string text = it.Title + (it.KeysText.Length > 0 ? "   " + it.KeysText : "");
                PopupListLayout.Children.Add(CreatePopupRow(text, ToColor(GHKeyboardView.CategoryColor(it.Category)), false, () =>
                {
                    GHKeyIdentity key = _popupKey;
                    GHKeyContextKind ctx = _popupContext;
                    ClosePopup(true);
                    AssignAction(key, ctx, it.Target);
                }));
            }

            PopupListLayout.Children.Add(CreatePopupRow("Send a key code...", GHColors.Gray, true, () =>
            {
                GHKeyIdentity key = _popupKey;
                ClosePopup(true);
                OpenKeyCodePopup(key);
            }));
        }

        private void PickFirstCandidate()
        {
            if (_pickerCandidates.Count == 0)
                return;
            KeyBindingsListItem item = _pickerCandidates[0];
            GHKeyIdentity key = _popupKey;
            GHKeyContextKind ctx = _popupContext;
            ClosePopup(true);
            AssignAction(key, ctx, item.Target);
        }

        /* A key code: any classic key as the options file writes it (M-x, ^x, a character) or a byte value */
        private void OpenKeyCodePopup(GHKeyIdentity id)
        {
            _popupKey = id;
            ShowPopup(PopupMode.KeyCode, "Send a Key Code with " + GHKeyBindingCommandText.KeyDisplayText(id, _isMac),
                "Type a key such as M-x, ^x or ? , or a code from 1 to 255.", true, "OK", "Cancel");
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
                PopupMessageLabel.Text = "Sends " + GHKeyBindingCommandText.ActionDisplayName(GHKeyTarget.FromKey(code), _isMac).Substring(5)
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
            ShowPopup(PopupMode.Capture, "Press the key for " + item.Title + "... (Esc to cancel)", "", false, "Assign", "Cancel");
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

        private void FillTemplatesList()
        {
            PopupListLayout.Children.Clear();
            foreach (GHKeyBindingTemplate template in GHKeyBindingTemplates.All)
            {
                GHKeyBindingTemplate t = template;
                PopupListLayout.Children.Add(CreatePopupRow(t.DisplayName, GHColors.TitleGoldColor, true, () => OpenTemplatePreview(t)));
                Label description = new Label();
                description.Text = t.Description;
                description.FontFamily = "Underwood";
                description.FontSize = 13;
                description.TextColor = GHColors.LightGray;
                description.Margin = new Thickness(12, 0, 0, 4);
                PopupListLayout.Children.Add(description);
                if (t.HasShiftMovesFarOption)
                {
                    PopupListLayout.Children.Add(CreatePopupRow("Shift moves far: " + (_templateShiftMovesFar ? "On" : "Off"), GHColors.Gray, false, () =>
                    {
                        _templateShiftMovesFar = !_templateShiftMovesFar;
                        FillTemplatesList();
                    }));
                }
            }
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
            PopupScrollView.IsVisible = true;

            Grid table = new Grid();
            table.ColumnSpacing = 8;
            table.RowSpacing = 2;
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            AddTableRow(table, 0, "Action", "was", "will be", true);
            int row = 1;
            foreach (GHTemplatePreviewRow r in plan.Rows)
                AddTableRow(table, row++, r.Action, r.Was, r.WillBe, false);
            PopupListLayout.Children.Add(table);
        }

        private static void AddTableRow(Grid table, int row, string a, string b, string c, bool header)
        {
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            string[] texts = { a, b, c };
            int col;
            for (col = 0; col < 3; col++)
            {
                Label label = new Label();
                label.Text = texts[col] ?? "";
                label.FontFamily = header ? "LatoBold" : "LatoRegular";
                label.FontSize = 14;
                label.TextColor = header ? GHColors.TitleGoldColor : GHColors.White;
                Grid.SetRow(label, row);
                Grid.SetColumn(label, col);
                table.Children.Add(label);
            }
        }

        private void ApplyTemplatePlan()
        {
            GHTemplatePlan plan = _templatePlan;
            ClosePopup(false);
            if (plan != null && _editor != null)
                ApplyResult(_editor.ApplyTemplate(plan), default(GHKeyIdentity), false);
        }

        /* ---------- Narrow layout ---------- */

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width == _pageWidth && height == _pageHeight)
                return;
            _pageWidth = width;
            _pageHeight = height;

            HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
            FooterGrid.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
            double border = UIUtils.GetBorderWidth(bkgView.BorderStyle, width, height);
            MainGrid.Padding = new Thickness(border, 0, border, 0);
            PopupContainer.WidthRequest = Math.Min(560, Math.Max(280, width - 20));
            PopupScrollView.HeightRequest = Math.Max(120, Math.Min(420, height - 240));

            bool narrow = width > 0 && width < NarrowWidth;
            if (narrow != _narrow)
            {
                _narrow = narrow;
                UpdateGeometry();
                RebuildStates();
            }
            ApplyViewMode();
        }

        private void ApplyViewMode()
        {
            KeyboardViewButton.IsVisible = _narrow;
            ActionsViewButton.IsVisible = _narrow;
            if (!_narrow)
            {
                Grid.SetColumn(ActionPanel, 1);
                ActionPanel.WidthRequest = 380;
#if GNH_MAUI
                ActionPanel.MaximumWidthRequest = 380;
#endif
                ActionPanel.IsVisible = true;
                KeyboardCanvas.IsVisible = true;
                SelectorsLayout.IsVisible = true;
                DetailsLayout.IsVisible = true;
                return;
            }
            Grid.SetColumn(ActionPanel, 0);
            ActionPanel.WidthRequest = -1;
#if GNH_MAUI
            ActionPanel.MaximumWidthRequest = double.PositiveInfinity;
#endif
            ActionPanel.IsVisible = _showActions;
            KeyboardCanvas.IsVisible = !_showActions;
            SelectorsLayout.IsVisible = !_showActions;
            DetailsLayout.IsVisible = !_showActions || _selectedItem != null;
            KeyboardViewButton.TextColor = _showActions ? GHColors.White : GHColors.TitleGoldColor;
            ActionsViewButton.TextColor = _showActions ? GHColors.TitleGoldColor : GHColors.White;
            RefreshDetails();
        }

        private void SetShowActions(bool show)
        {
            _showActions = show;
            ApplyViewMode();
        }

        private void KeyboardViewButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            SetShowActions(false);
        }

        private void ActionsViewButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            SetShowActions(true);
        }

        /* ---------- Saving and closing ---------- */

        /* Writes the changed files and the Default Vi-Keys setting, comments out moved options-file lines and puts the
           frontend key map in use; writes nothing when nothing changed */
        private bool Save()
        {
            if (_editor == null || !_editor.NeedsSave)
                return true;
            try
            {
                string newline = Environment.NewLine;
                IReadOnlyList<int> moved = _editor.OptionsFileLinesToComment;
                bool frontendChanged = _editor.FrontendLayerChanged;
                if (_editor.EngineLayerChanged || moved.Count > 0)
                    GHKeyBindingFile.WriteKeyBindingsFile(GHApp.KeyBindingsFilePath, _editor.EngineBindings, newline);
                if (frontendChanged)
                    GHKeyBindingFile.WriteKeymapFile(GHApp.KeymapFilePath, _editor.FrontendEntries, newline);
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
                if (frontendChanged)
                    GHApp.ApplyKeyMap(GHKeyMapResolver.Create(_editor.FrontendEntries));
                return true;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: saving failed: " + ex.Message);
                ShowToast("The key bindings could not be saved: " + ex.Message, false, false);
                return false;
            }
        }

        private void DoneButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            SaveAndClose();
        }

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
                if (!Save())
                {
                    _closing = false;
                    DoneButton.IsEnabled = true;
                    return;
                }
                await GHApp.PopModalPageAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                _closing = false;
                DoneButton.IsEnabled = true;
            }
        }

        /* Escape outside a capture: the popups first, then the screen */
        public void ClosePage()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (MessagePopup.IsPopupOpen)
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
#if GNH_MAUI
            Window window = Window;
            if (window != null)
            {
                window.Stopped += Window_Stopped;
            }
#endif
            _gamepadNavigator.Attach();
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
            }
#endif
            _gamepadNavigator.Detach();
            GHKeyboardView view = _keyboardView;
            _keyboardView = null;
            _viewLayout = null;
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
            get { return SearchEntry.IsFocused || (PopupEntry.IsVisible && PopupEntry.IsFocused); }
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
                if (key == GHSpecialKey.Enter && _popupMode == PopupMode.ActionPicker && !PopupEntry.IsFocused)
                {
                    PickFirstCandidate();
                    return true;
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
            if (isCtrl && !isMeta && key == GHSpecialKey.A + 24)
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

        /* Every physical key: modifiers update the shown layer through GHApp.ModifiersChanged; a character teaches the
           layout what the key types; while capturing, the first non-modifier key is taken here when its identity is
           known, else from the key press that follows */
        public bool HandlePhysicalKey(GHPhysicalKey key, bool isDown, string text)
        {
            if (_editor == null || !isDown)
                return false;
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return false;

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

        /* Stores what a character key typed on its level when it differs from the selected layout */
        private void LearnKey(GHPhysicalKey key, string text)
        {
            if (_layout == null || _overrides == null || string.IsNullOrEmpty(text) || !GHPhysicalKeys.IsAlphanumericBlock(key)
                || key == GHPhysicalKey.Space)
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

        /* The main layer holds Done, and B saves and closes; an open popup's Cancel closes it with B */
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

    /* A row of the action list: a category header or an action with its keys */
    public sealed class KeyBindingsListItem : INotifyPropertyChanged
    {
        private bool _isSelected;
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

        private string _searchText;

        private KeyBindingsListItem()
        {
            KeysText = "";
            DefaultKeysText = "";
            Chips = new List<string>();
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
            return _searchText != null && _searchText.IndexOf(search.ToLowerInvariant(), StringComparison.Ordinal) >= 0;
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

    /* Header rows and action rows of the action list */
    public sealed class KeyBindingsListTemplateSelector : DataTemplateSelector
    {
        private readonly DataTemplate _header;
        private readonly DataTemplate _action;

        public KeyBindingsListTemplateSelector(KeyBindingsPage page)
        {
            WeakReference<KeyBindingsPage> pageRef = new WeakReference<KeyBindingsPage>(page);
            _header = new DataTemplate(() => new KeyBindingsHeaderRowView());
            _action = new DataTemplate(() => new KeyBindingsActionRowView(pageRef));
        }

        protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
        {
            KeyBindingsListItem row = item as KeyBindingsListItem;
            return row != null && row.IsHeader ? _header : _action;
        }
    }

    public sealed class KeyBindingsHeaderRowView : ContentView
    {
        private readonly Label _label = new Label();
        private readonly BoxView _bar = new BoxView();

        public KeyBindingsHeaderRowView()
        {
            Grid grid = new Grid();
            grid.ColumnSpacing = 6;
            grid.Padding = new Thickness(0, 8, 0, 2);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            grid.Children.Add(_bar);
            _label.FontFamily = "Immortal";
            _label.FontSize = 16;
            _label.VerticalOptions = LayoutOptions.Center;
            Grid.SetColumn(_label, 1);
            grid.Children.Add(_label);
            Content = grid;
        }

        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            KeyBindingsListItem item = BindingContext as KeyBindingsListItem;
            if (item == null)
                return;
            _label.Text = item.Title;
            _label.TextColor = GHApp.DarkMode ? GHColors.TitleGoldColor : GHColors.Black;
            SKColor c = GHKeyboardView.CategoryColor(item.Category);
            _bar.Color = Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, 1.0);
        }
    }

    /* An action row: the category bar, the name and the keys as keycap chips; a tap selects the action */
    public sealed class KeyBindingsActionRowView : ContentView
    {
        private readonly WeakReference<KeyBindingsPage> _page;
        private readonly Grid _grid = new Grid();
        private readonly BoxView _bar = new BoxView();
        private readonly Label _name = new Label();
        private readonly Label _keys = new Label();
        private KeyBindingsListItem _item;

        public KeyBindingsActionRowView(WeakReference<KeyBindingsPage> page)
        {
            _page = page;
            _grid.ColumnSpacing = 6;
            _grid.Padding = new Thickness(0, 2, 4, 2);
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.Children.Add(_bar);
            _name.FontFamily = "LatoRegular";
            _name.FontSize = 14;
            _name.VerticalOptions = LayoutOptions.Center;
            _name.LineBreakMode = LineBreakMode.TailTruncation;
            Grid.SetColumn(_name, 1);
            _grid.Children.Add(_name);
            _keys.FontFamily = "LatoRegular";
            _keys.FontSize = 13;
            _keys.VerticalOptions = LayoutOptions.Center;
            _keys.HorizontalTextAlignment = TextAlignment.End;
            Grid.SetColumn(_keys, 2);
            _grid.Children.Add(_keys);
            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += Row_Tapped;
            _grid.GestureRecognizers.Add(tap);
            Content = _grid;
        }

        private void Row_Tapped(object sender, EventArgs e)
        {
            try
            {
                KeyBindingsPage page;
                if (_item != null && _page.TryGetTarget(out page))
                    page.OnItemTapped(_item);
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
            bool dark = GHApp.DarkMode;
            Color text = dark ? GHColors.White : GHColors.Black;
            SKColor c = GHKeyboardView.CategoryColor(item.Category);
            _bar.Color = Color.FromRgba(c.Red / 255.0, c.Green / 255.0, c.Blue / 255.0, 1.0);
            _name.Text = item.Title;
            _name.TextColor = text;

            FormattedString chips = new FormattedString();
            Color chipBack = dark ? Color.FromRgba(1.0, 1.0, 1.0, 0.16) : Color.FromRgba(0.0, 0.0, 0.0, 0.10);
            if (item.Chips.Count == 0)
            {
                Span none = new Span();
                none.Text = "No key";
                none.TextColor = dark ? GHColors.LightGray : GHColors.DarkGray;
                chips.Spans.Add(none);
            }
            int i;
            for (i = 0; i < item.Chips.Count; i++)
            {
                if (i > 0)
                {
                    Span gap = new Span();
                    gap.Text = " ";
                    chips.Spans.Add(gap);
                }
                Span chip = new Span();
                chip.Text = " " + item.Chips[i] + " ";
                chip.TextColor = text;
                chip.BackgroundColor = chipBack;
                chips.Spans.Add(chip);
            }
            _keys.FormattedText = chips;
            _grid.BackgroundColor = item.IsSelected
                ? (dark ? Color.FromRgba(1.0, 0.82, 0.25, 0.22) : Color.FromRgba(0.75, 0.5, 0.0, 0.18))
                : GHColors.Transparent;
        }
    }
}
