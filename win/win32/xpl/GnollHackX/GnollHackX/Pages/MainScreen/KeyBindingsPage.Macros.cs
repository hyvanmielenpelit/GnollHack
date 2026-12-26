using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

#if GNH_MAUI
using GnollHackX;
using Entry = Microsoft.Maui.Controls.Entry;

namespace GnollHackM
#else
using Xamarin.Forms;
using GnollHackX.Controls;
using Entry = Xamarin.Forms.Entry;

namespace GnollHackX.Pages.MainScreen
#endif
{
    /* The macros of the Key Bindings screen: their rows in the actions list, the Macros popup, the macro editor and the
       picker of a macro's commands */
    public partial class KeyBindingsPage
    {
        private const string MacrosButtonText = "Macros...";
        private const string MacrosButtonShortText = "Macros";
        private const string MacrosText = "A macro runs several commands with one key. It works only on the map, and "
            + "stops when you are interrupted, lose hit points or press another key.";
        /* The macro editor's message while the macro is valid, and while a new one has no name or no steps yet */
        private const string MacroEditText = "The steps run from top to bottom. The number beside a command is how many "
            + "times it is done.";
        private const string MacroNewText = "Type a name, then add the steps in the order they should run.";
        private const string MacroDirectionText = "Choose the direction for the command before it.";
        /* The count box of a step: its width with the outline, and its font */
        private const double MacroCountBoxWidth = 56.0;
        private const double MacroCountFontSize = 14.0;
        /* In a narrow popup, the buttons under the steps have no icons and this padding, and the directions this font */
        private const double MacroNarrowButtonPadding = 8.0;
        private const double MacroNarrowDirectionFontSize = 13.0;
        private const double MacroDirectionPadding = 6.0;
        /* New steps are laid out this long after they are added */
        private const int MacroScrollDelayMilliseconds = 50;

        /* The directions as the editor shows them, three in a row */
        private static readonly GHMacroDirection[] MacroDirectionOrder =
        {
            GHMacroDirection.NW, GHMacroDirection.N, GHMacroDirection.NE,
            GHMacroDirection.W, GHMacroDirection.Self, GHMacroDirection.E,
            GHMacroDirection.SW, GHMacroDirection.S, GHMacroDirection.SE,
            GHMacroDirection.Up, GHMacroDirection.Down,
        };

        /* The bindings the screen opened with; the editor's ChangedSinceOpened also counts changed macros */
        private GHKeyBindingSnapshot _openedSnapshot;
        /* The macros the rows of _allItems were last built from */
        private GHMacroSet _macroRowsSet;
        /* The edited macro, kept while the picker of its commands is open; the id is null when none is edited */
        private string _macroDraftId;
        private bool _macroDraftIsNew = false;
        private string _macroDraftName = "";
        private readonly List<GHMacroStep> _macroDraftSteps = new List<GHMacroStep>();
        /* The macro editor shows the directions instead of the steps */
        private bool _macroChoosingDirection = false;
        /* The macro editor's name entry holds the edited macro's name, so its changes are the player's */
        private bool _macroEditReady = false;
        /* The count boxes of the shown steps */
        private readonly List<Entry> _macroCountEntries = new List<Entry>();

        private bool IsMacroPopup
        {
            get
            {
                return _popupMode == PopupMode.Macros || _popupMode == PopupMode.MacroEdit
                    || _popupMode == PopupMode.MacroStep;
            }
        }

        /* The action picker is open, for a key or for a macro's step */
        private bool IsPickerPopup
        {
            get { return _popupMode == PopupMode.ActionPicker || _popupMode == PopupMode.MacroStep; }
        }

        private bool IsMacroCountFocused
        {
            get
            {
                foreach (Entry entry in _macroCountEntries)
                {
                    if (entry.IsFocused)
                        return true;
                }
                return false;
            }
        }

        /* ---------- Macro rows ---------- */

        /* The rows of the Macros category: the built-in macros, then the player's by name; touches no UI, so it also
           runs on the loading thread */
        private static List<KeyBindingsListItem> CreateMacroItems(GHMacroSet macros, bool mac)
        {
            List<KeyBindingsListItem> result = new List<KeyBindingsListItem>();
            if (macros == null)
                return result;
            foreach (GHMacro macro in macros.All)
                result.Add(KeyBindingsListItem.ForMacro(macro, mac));
            return result;
        }

        /* Shows macro names from the editor's macros, and rebuilds the rows of the Macros category when the macros
           differ from those the rows were built from. The rows of unchanged macros are kept, and the selection stays on
           its macro while the macro exists. RefreshItems then gives new rows their keys. */
        private void RefreshMacroRows()
        {
            GHMacroSet macros = _editor.Macros;
            GHKeyBindingCommandText.Macros = macros;
            if (ReferenceEquals(macros, _macroRowsSet) || macros.ContentEquals(_macroRowsSet))
                return;
            _macroRowsSet = macros;

            int first = -1;
            int insertAt = 0;
            List<KeyBindingsListItem> oldRows = new List<KeyBindingsListItem>();
            int i;
            for (i = 0; i < _allItems.Count; i++)
            {
                if (_allItems[i].Category == GHKeyBindingCategory.Macros)
                {
                    if (first < 0)
                        first = i;
                    oldRows.Add(_allItems[i]);
                }
                else if (_allItems[i].Category < GHKeyBindingCategory.Macros)
                {
                    insertAt = i + 1;
                }
            }

            List<KeyBindingsListItem> rows = new List<KeyBindingsListItem>();
            KeyBindingsListItem header = oldRows.Find(o => o.IsHeader);
            rows.Add(header ?? KeyBindingsListItem.ForHeader(GHKeyBindingCategory.Macros));
            foreach (KeyBindingsListItem item in CreateMacroItems(macros, _isMac))
                rows.Add(oldRows.Find(o => !o.IsHeader && o.SameAction(item)) ?? item);

            if (first >= 0)
            {
                _allItems.RemoveRange(first, oldRows.Count);
                insertAt = first;
            }
            _allItems.InsertRange(insertAt, rows);

            if (_selectedItem != null && _selectedItem.Category == GHKeyBindingCategory.Macros
                && !_allItems.Contains(_selectedItem))
                SetSelectedItem(FindItem(_selectedItem.Target));
        }

        /* The keys a macro has now, as its row shows them; empty for none */
        private string MacroKeysText(GHMacro macro)
        {
            KeyBindingsListItem item = FindItem(macro.Target);
            return item != null ? item.KeysText : "";
        }

        /* ---------- The Macros popup ---------- */

        private void MacrosButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenMacros();
        }

        private void MacroNewButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            OpenNewMacro(null);
        }

        private void OpenMacros()
        {
            if (_editor == null || _openedWithController)
                return;
            ClearMacroDraft();
            ShowPopup(PopupMode.Macros, "Macros", MacrosText, false, null, "Close");
            MacroNewButton.IsVisible = true;
            FillMacrosList();
        }

        /* The built-in macros' cards and the player's, each group under its caption */
        private void FillMacrosList()
        {
            bool dark = GHApp.DarkMode;
            _templateButtonsBelow = GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(PopupContainer.WidthRequest);
            PopupListLayout.Children.Clear();
            GHMacroSet macros = _editor.Macros;

            PopupListLayout.Children.Add(CreatePopupCaption("BUILT-IN MACROS", dark));
            foreach (GHMacro macro in macros.BuiltIns)
                PopupListLayout.Children.Add(CreateMacroCard(macro, dark, _templateButtonsBelow));

            PopupListLayout.Children.Add(CreatePopupCaption("YOUR MACROS", dark));
            foreach (GHMacro macro in macros.UserMacros)
                PopupListLayout.Children.Add(CreateMacroCard(macro, dark, _templateButtonsBelow));
            if (macros.UserMacros.Count == 0)
                PopupListLayout.Children.Add(CreateMacroNoteCard("You have no macros of your own yet. Choose New... "
                    + "to make one, or Duplicate on a macro to start from it.", dark));
        }

        /* A card with only a text */
        private static View CreateMacroNoteCard(string text, bool dark)
        {
            Label label = new Label();
            label.Text = text;
            label.FontFamily = "LatoRegular";
            label.FontSize = 13;
            label.TextColor = GHSegmentedControl.BodyTextColor(dark);
            label.LineBreakMode = LineBreakMode.WordWrap;
            return CreatePopupCard(label, null, dark);
        }

        /* A macro's card: its name and its steps, and for the player's own its keys. A built-in macro has only
           Duplicate, beside the text; the player's own has Edit, Duplicate and Delete, beside the text or under it in a
           narrow popup, and a tap on its text edits it. */
        private View CreateMacroCard(GHMacro macro, bool dark, bool buttonsBelow)
        {
            StackLayout text = new StackLayout();
            text.Spacing = 2;
            text.VerticalOptions = LayoutOptions.Center;
            text.Children.Add(CreateTemplateTitleRow(macro.Name, false, dark));
            text.Children.Add(CreateMacroDetailLabel(macro.StepsDisplayText(_isMac), dark));

            string quoted = "\"" + macro.Name + "\"";
            GHFlatButton duplicate = CreateTemplateIconButton(GHButtonIcon.Duplicate, "Duplicate " + quoted + "...",
                () => OpenNewMacro(macro));
            if (macro.IsBuiltIn)
                return CreatePopupCard(text, duplicate, dark);

            string keys = MacroKeysText(macro);
            if (keys.Length > 0)
                text.Children.Add(CreateMacroDetailLabel("Keys: " + keys, dark));
            text.BackgroundColor = GHColors.Transparent;
            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) =>
            {
                try
                {
                    AppUtils.PlayButtonClickedSound();
                    OpenEditMacro(macro);
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
            text.GestureRecognizers.Add(tap);
            UIUtils.SetViewCursorOnHandler(text, GameCursorType.Info);

            StackLayout buttons = CreateMacroButtonRow();
            buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Rename, "Edit " + quoted + "...",
                () => OpenEditMacro(macro)));
            buttons.Children.Add(duplicate);
            buttons.Children.Add(CreateTemplateIconButton(GHButtonIcon.Delete, "Delete " + quoted + "...",
                () => RunTemplateConfirmation(() => ConfirmDeleteMacroAsync(macro))));
            return CreatePopupCard(text, buttons, dark, false, buttonsBelow);
        }

        private static Label CreateMacroDetailLabel(string text, bool dark)
        {
            Label label = new Label();
            label.Text = text;
            label.FontFamily = "LatoRegular";
            label.FontSize = 13;
            label.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            label.LineBreakMode = LineBreakMode.WordWrap;
            return label;
        }

        private static StackLayout CreateMacroButtonRow()
        {
            StackLayout row = new StackLayout();
            row.Orientation = StackOrientation.Horizontal;
            row.Spacing = GHKeyBindingsPopupLayout.TemplateCardButtonGap;
            row.VerticalOptions = LayoutOptions.Center;
            return row;
        }

        /* Deletes one of the player's macros and its keys as one edit once the player confirms; Undo brings them back */
        private async Task ConfirmDeleteMacroAsync(GHMacro macro)
        {
            if (_editor == null || macro == null || macro.IsBuiltIn)
                return;
            string keys = MacroKeysText(macro);
            string message = "\"" + macro.Name + "\" will be deleted."
                + (keys.Length > 0 ? " These keys will lose it: " + keys + "." : "") + " Undo brings it back.";
            bool delete = await ShowMessagePopupAsync("Delete Macro?", message, "Delete", "Cancel",
                titleColor: GHColors.Red);
            if (!delete || _closing || _popupMode != PopupMode.Macros || _editor == null)
                return;
            GHKeyBindingEditResult result = _editor.DeleteMacro(macro.Id);
            if (!result.Succeeded)
            {
                SetPopupMessage(result.RefusalReason);
                return;
            }
            ApplyResult(result, default(GHKeyIdentity), false);
            FillMacrosList();
            SetPopupMessage(MacrosText);
        }

        /* ---------- The macro editor ---------- */

        /* Opens the editor for a new macro, empty or a copy of source; at the limit the Macros popup says why not */
        private void OpenNewMacro(GHMacro source)
        {
            if (_editor == null || _openedWithController || _popupMode != PopupMode.Macros)
                return;
            if (_editor.Macros.UserMacros.Count >= GHMacro.MaxUserMacros)
            {
                SetPopupMessage("You can have at most " + GHMacro.MaxUserMacros.ToString(CultureInfo.InvariantCulture)
                    + " macros of your own. Delete one first.");
                return;
            }
            string id = GHMacro.NewId();
            while (_editor.Macros.Find(id) != null)
                id = GHMacro.NewId();
            SetMacroDraft(id, true, source != null ? FirstFreeMacroCopyName(source.Name) : "",
                source != null ? source.Steps : null);
            ShowMacroEdit();
            PopupEntry.Focus();
            SelectPopupEntryText();
        }

        private void OpenEditMacro(GHMacro macro)
        {
            if (_editor == null || _openedWithController || macro == null || macro.IsBuiltIn
                || _popupMode != PopupMode.Macros)
                return;
            SetMacroDraft(macro.Id, false, macro.Name, macro.Steps);
            ShowMacroEdit();
        }

        private void SetMacroDraft(string id, bool isNew, string name, IEnumerable<GHMacroStep> steps)
        {
            _macroDraftId = id;
            _macroDraftIsNew = isNew;
            _macroDraftName = name ?? "";
            _macroDraftSteps.Clear();
            if (steps != null)
                _macroDraftSteps.AddRange(steps);
            _macroChoosingDirection = false;
        }

        /* Ends the editing of a macro; its changes are dropped */
        private void ClearMacroDraft()
        {
            ReleaseMacroEditor();
            SetMacroDraft(null, false, "", null);
        }

        /* The editor's name entry and count boxes are about to be reused or removed */
        private void ReleaseMacroEditor()
        {
            _macroEditReady = false;
            /* Emptied first: a box that loses the focus here must not touch the steps, which may have moved */
            Entry[] entries = _macroCountEntries.ToArray();
            _macroCountEntries.Clear();
            foreach (Entry entry in entries)
            {
                if (entry.IsFocused)
                    entry.Unfocus();
            }
        }

        /* "<name> copy", "<name> copy 2"...: the first that no macro has, the name cut so that it fits the limit */
        private string FirstFreeMacroCopyName(string name)
        {
            int n;
            for (n = 1; ; n++)
            {
                string suffix = n == 1 ? " copy" : " copy " + n.ToString(CultureInfo.InvariantCulture);
                int room = GHMacro.MaxNameLength - suffix.Length;
                string head = name.Length > room ? name.Substring(0, room) : name;
                if (head.Length > 0 && char.IsHighSurrogate(head[head.Length - 1]))
                    head = head.Substring(0, head.Length - 1);
                string candidate = head.TrimEnd() + suffix;
                if (MacroWithName(candidate, null) == null)
                    return candidate;
            }
        }

        /* The macro with the name, apart from the one with exceptId; null for none */
        private GHMacro MacroWithName(string name, string exceptId)
        {
            foreach (GHMacro macro in _editor.Macros.All)
            {
                if (macro.Id != exceptId && GHKeyBindingUserTemplateFile.NamesEqual(macro.Name, name))
                    return macro;
            }
            return null;
        }

        private string MacroEditTitle
        {
            get { return _macroDraftIsNew ? "New Macro" : "Edit Macro"; }
        }

        /* Shows the edited macro: its name in the popup's entry and its steps as cards */
        private void ShowMacroEdit()
        {
            if (_editor == null || _macroDraftId == null)
                return;
            _macroChoosingDirection = false;
            ShowPopup(PopupMode.MacroEdit, MacroEditTitle, MacroEditText, true, "Save", "Cancel");
            PopupEntry.MaxLength = GHMacro.MaxNameLength;
            PopupEntry.Placeholder = "Macro name";
            /* After ShowPopup, which clears the entry */
            PopupEntry.Text = _macroDraftName;
            _macroEditReady = true;
            FillMacroEditList();
            RefreshMacroEdit();
        }

        /* Cancel in the picker of a macro's commands and among the directions returns to the steps, in the editor itself
           to the Macros popup */
        private void CancelMacroPopup()
        {
            if (_popupMode == PopupMode.MacroStep)
            {
                ShowMacroEdit();
                return;
            }
            if (_macroChoosingDirection)
            {
                ShowMacroDirections(false);
                return;
            }
            OpenMacros();
            if (_popupMode != PopupMode.Macros)
                ClosePopup(false);
        }

        private void OnMacroNameChanged()
        {
            if (!_macroEditReady)
                return;
            _macroDraftName = PopupEntry.Text ?? "";
            RefreshMacroEdit();
        }

        /* Enter in the name saves, as in the preset popups; on touch platforms it only closes the on-screen keyboard */
        private void OnMacroNameCompleted()
        {
            if (GHApp.IsDesktop)
                SaveMacroDraft(true);
        }

        private GHMacro DraftMacro()
        {
            return new GHMacro(_macroDraftId, GHKeyBindingUserTemplateFile.CleanName(_macroDraftName), _macroDraftSteps);
        }

        /* Save is enabled while the macro is valid, and the message says what is wrong with it; a new macro without a
           name or steps is not wrong yet */
        private void RefreshMacroEdit()
        {
            if (_popupMode != PopupMode.MacroEdit || !_macroEditReady || _macroChoosingDirection)
                return;
            GHMacro macro = DraftMacro();
            string invalid = macro.Validate(_catalog);
            GHMacro sameName = invalid == null ? MacroWithName(macro.Name, macro.Id) : null;
            if (sameName != null)
                invalid = "A macro named \"" + sameName.Name + "\" already exists.";
            bool unfinished = _macroDraftIsNew && (macro.Name.Length == 0 || macro.Steps.Count == 0);
            PopupOkButton.IsEnabled = invalid == null;
            SetPopupMessage(unfinished ? MacroNewText : invalid ?? MacroEditText);
        }

        /* The steps in order, each in a card, and the buttons that add one; or the directions to choose from */
        private void FillMacroEditList()
        {
            bool dark = GHApp.DarkMode;
            _templateButtonsBelow = GHKeyBindingsPopupLayout.TemplateCardButtonsBelow(PopupContainer.WidthRequest);
            bool ready = _macroEditReady;
            ReleaseMacroEditor();
            _macroEditReady = ready;
            PopupListLayout.Children.Clear();
            if (_macroChoosingDirection)
            {
                PopupListLayout.Children.Add(CreateMacroDirectionGrid(dark, _templateButtonsBelow));
                return;
            }

            PopupListLayout.Children.Add(CreatePopupCaption("STEPS", dark));
            int i;
            for (i = 0; i < _macroDraftSteps.Count; i++)
                PopupListLayout.Children.Add(CreateMacroStepCard(i, dark, _templateButtonsBelow));
            if (_macroDraftSteps.Count == 0)
                PopupListLayout.Children.Add(CreateMacroNoteCard("No steps yet. Add a command, such as Kick, and then a "
                    + "direction if the command asks for one.", dark));
            PopupListLayout.Children.Add(CreateMacroAddRow(dark, _templateButtonsBelow));
        }

        private View CreateMacroAddRow(bool dark, bool narrow)
        {
            StackLayout row = CreateMacroButtonRow();
            row.Spacing = 8;
            row.Children.Add(CreateMacroAddButton("Add Command...", "Add a command to the macro...", dark, narrow,
                OpenMacroStepPicker));
            row.Children.Add(CreateMacroAddButton("Add Direction...", "Add a direction to the macro...", dark, narrow,
                () => ShowMacroDirections(true)));
            return row;
        }

        private GHFlatButton CreateMacroAddButton(string text, string description, bool dark, bool narrow,
            Action onClick)
        {
            GHFlatButton button = new GHFlatButton();
            button.Text = text;
            button.DarkMode = dark;
            if (narrow)
                button.HorizontalTextPadding = MacroNarrowButtonPadding;
            else
                button.Icon = GHButtonIcon.Add;
            button.IsEnabled = _macroDraftSteps.Count < GHMacro.MaxSteps;
            SetButtonDescription(button, description);
            button.Clicked += (s, e) =>
            {
                AppUtils.PlayButtonClickedSound();
                onClick();
            };
            return button;
        }

        /* A step's card: its number and its command or direction, a command's count, and the buttons that move it up and
           down and remove it. In a narrow popup a command's count and its move buttons are under its text. */
        private View CreateMacroStepCard(int index, bool dark, bool narrow)
        {
            GHMacroStep step = _macroDraftSteps[index];
            string name = step.IsDirection ? step.DisplayText(_isMac)
                : GHKeyBindingCommandText.ActionDisplayName(step.Action, _isMac);

            Grid text = new Grid();
            text.ColumnSpacing = 6;
            text.VerticalOptions = LayoutOptions.Center;
            text.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            text.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            Label number = new Label();
            number.Text = (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
            number.FontFamily = "LatoRegular";
            number.FontSize = 15;
            number.TextColor = KeyBindingsStyle.SecondaryTextColor(dark);
            text.Children.Add(number);
            Label title = new Label();
            title.Text = name;
            title.FontFamily = "LatoBold";
            title.FontSize = 15;
            title.TextColor = GHSegmentedControl.BodyTextColor(dark);
            title.LineBreakMode = LineBreakMode.WordWrap;
            Grid.SetColumn(title, 1);
            text.Children.Add(title);

            GHFlatButton up = CreateTemplateIconButton(GHButtonIcon.Up, "Move " + name + " up",
                () => MoveMacroStep(index, -1));
            up.IsEnabled = index > 0;
            GHFlatButton down = CreateTemplateIconButton(GHButtonIcon.Down, "Move " + name + " down",
                () => MoveMacroStep(index, 1));
            down.IsEnabled = index < _macroDraftSteps.Count - 1;
            GHFlatButton remove = CreateTemplateIconButton(GHButtonIcon.Delete, "Remove " + name,
                () => RemoveMacroStep(index));

            StackLayout buttons = CreateMacroButtonRow();
            if (step.IsDirection)
            {
                buttons.Children.Add(up);
                buttons.Children.Add(down);
                buttons.Children.Add(remove);
                return CreatePopupCard(text, buttons, dark);
            }

            double iconWidth = up.ButtonHeight;
            if (narrow)
                iconWidth = GHKeyBindingsPopupLayout.TemplateCardIconWidth(
                    PopupContainer.WidthRequest - GHKeyBindingsPopupLayout.BodySideChrome - TemplateCardSideChrome
                    - MacroCountBoxWidth - 2 * GHKeyBindingsPopupLayout.TemplateCardButtonGap, up.ButtonHeight, 4);
            AddMacroCountControl(buttons, index, name, iconWidth, dark);
            up.WidthRequest = iconWidth;
            down.WidthRequest = iconWidth;
            up.Margin = new Thickness(GHKeyBindingsPopupLayout.TemplateCardButtonGap, 0, 0, 0);
            buttons.Children.Add(up);
            buttons.Children.Add(down);
            if (!narrow)
            {
                buttons.Children.Add(remove);
                return CreatePopupCard(text, buttons, dark);
            }

            Grid top = new Grid();
            top.ColumnSpacing = 12;
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(text);
            Grid.SetColumn(remove, 1);
            top.Children.Add(remove);
            return CreatePopupCard(top, buttons, dark, false, true);
        }

        /* A step's count: minus, a box to type it in, and plus. The edited macro follows the box while the player types;
           a box without a number counts as 1 and shows that once it loses the focus. */
        private void AddMacroCountControl(StackLayout row, int index, string name, double iconWidth, bool dark)
        {
            Entry entry = new Entry();
            entry.Text = _macroDraftSteps[index].Count.ToString(CultureInfo.InvariantCulture);
            entry.Keyboard = Keyboard.Numeric;
            entry.MaxLength = GHMacro.MaxCount.ToString(CultureInfo.InvariantCulture).Length;
            entry.FontFamily = "LatoRegular";
            entry.FontSize = MacroCountFontSize;
            entry.TextColor = GHSegmentedControl.BodyTextColor(dark);
            entry.BackgroundColor = GHColors.Transparent;
            entry.HorizontalTextAlignment = TextAlignment.Center;
            entry.VerticalTextAlignment = TextAlignment.Center;
            entry.IsSpellCheckEnabled = false;
            entry.IsTextPredictionEnabled = false;
            entry.HeightRequest = (GHApp.IsDesktop ? GHFlatButton.DesktopHeight : GHFlatButton.TouchHeight) - 2;
#if GNH_MAUI
            entry.FontAutoScalingEnabled = false;
            SemanticProperties.SetHint(entry, "How many times to do " + name);
            if (GHApp.IsDesktop)
                ToolTipProperties.SetText(entry, "How many times to do " + name);
#else
            AutomationProperties.SetHelpText(entry, "How many times to do " + name);
#endif
            ContentView host = new ContentView();
            host.WidthRequest = MacroCountBoxWidth;
            host.VerticalOptions = LayoutOptions.Center;
            host.Content = KeyBindingsStyle.CreateBox(entry, GHSegmentedControl.OutlineColor(dark),
                KeyBindingsStyle.SearchFill(dark), 6, new Thickness(3, 0, 3, 0));
            FitSearchEntry(entry);
            TrackEntryFocus(entry, host);
            _macroCountEntries.Add(entry);

            GHFlatButton minus = CreateTemplateIconButton(GHButtonIcon.Subtract, name + " fewer times",
                () => StepMacroCount(entry, index, -1));
            GHFlatButton plus = CreateTemplateIconButton(GHButtonIcon.Add, name + " more times",
                () => StepMacroCount(entry, index, 1));
            minus.WidthRequest = iconWidth;
            plus.WidthRequest = iconWidth;
            Action refreshButtons = () =>
            {
                int count = _macroDraftSteps[index].Count;
                minus.IsEnabled = count > 1;
                plus.IsEnabled = count < GHMacro.MaxCount;
            };
            refreshButtons();

            /* A box that is no longer shown may still report changes; the index is then not its own */
            entry.TextChanged += (s, e) =>
            {
                try
                {
                    if (!_macroCountEntries.Contains(entry))
                        return;
                    _macroDraftSteps[index] = GHMacroStep.FromAction(_macroDraftSteps[index].Action,
                        ParseMacroCount(entry.Text));
                    refreshButtons();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
            entry.Completed += (s, e) => ShowMacroCount(entry, index);
            entry.Unfocused += (s, e) => ShowMacroCount(entry, index);

            row.Children.Add(minus);
            row.Children.Add(host);
            row.Children.Add(plus);
        }

        /* 1 for a text that is no number; else the number, at least 1 and at most MaxCount */
        private static int ParseMacroCount(string text)
        {
            int count;
            if (!int.TryParse((text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count))
                return 1;
            return Math.Max(1, Math.Min(GHMacro.MaxCount, count));
        }

        /* The box's text follows the step's count */
        private void ShowMacroCount(Entry entry, int index)
        {
            try
            {
                if (!_macroCountEntries.Contains(entry))
                    return;
                string text = _macroDraftSteps[index].Count.ToString(CultureInfo.InvariantCulture);
                if (entry.Text != text)
                    entry.Text = text;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void StepMacroCount(Entry entry, int index, int delta)
        {
            if (!_macroCountEntries.Contains(entry))
                return;
            int count = Math.Max(1, Math.Min(GHMacro.MaxCount, _macroDraftSteps[index].Count + delta));
            entry.Text = count.ToString(CultureInfo.InvariantCulture);
        }

        private void MoveMacroStep(int index, int delta)
        {
            int other = index + delta;
            if (_popupMode != PopupMode.MacroEdit || index < 0 || index >= _macroDraftSteps.Count || other < 0
                || other >= _macroDraftSteps.Count)
                return;
            GHMacroStep step = _macroDraftSteps[index];
            _macroDraftSteps[index] = _macroDraftSteps[other];
            _macroDraftSteps[other] = step;
            FillMacroEditList();
            RefreshMacroEdit();
        }

        private void RemoveMacroStep(int index)
        {
            if (_popupMode != PopupMode.MacroEdit || index < 0 || index >= _macroDraftSteps.Count)
                return;
            _macroDraftSteps.RemoveAt(index);
            FillMacroEditList();
            RefreshMacroEdit();
        }

        /* Scrolls to the last step and the buttons under it once they are laid out */
        private async void ScrollMacroStepsToEnd()
        {
            try
            {
                await Task.Delay(MacroScrollDelayMilliseconds);
                if (_popupMode != PopupMode.MacroEdit || _macroChoosingDirection)
                    return;
                double y = PopupListLayout.Height - PopupScrollView.Height;
                if (y > 0)
                    _ = PopupScrollView.ScrollToAsync(0, y, false);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Switches the editor between the steps and the directions to add; the name stays in the hidden entry */
        private void ShowMacroDirections(bool choosing)
        {
            if (_popupMode != PopupMode.MacroEdit || (choosing && _macroDraftSteps.Count >= GHMacro.MaxSteps))
                return;
            _macroChoosingDirection = choosing;
            if (choosing && PopupEntry.IsFocused)
                PopupEntry.Unfocus();
            PopupTitleLabel.Text = choosing ? "Add Direction" : MacroEditTitle;
            PopupEntryBox.IsVisible = !choosing;
            PopupOkButton.IsVisible = !choosing;
            FillMacroEditList();
            if (choosing)
                SetPopupMessage(MacroDirectionText);
            else
                RefreshMacroEdit();
            /* The entry's height counts whether or not the message changed */
            ApplyPopupSize();
        }

        /* The directions as on a compass, with Up and Down under them; a click adds one and returns to the steps */
        private View CreateMacroDirectionGrid(bool dark, bool narrow)
        {
            const int columns = 3;
            Grid grid = new Grid();
            grid.ColumnSpacing = 6;
            grid.RowSpacing = 8;
            int i;
            for (i = 0; i < columns; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            for (i = 0; i < (MacroDirectionOrder.Length + columns - 1) / columns; i++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (i = 0; i < MacroDirectionOrder.Length; i++)
            {
                GHMacroStep step = GHMacroStep.FromDirection(MacroDirectionOrder[i]);
                string name = step.DisplayText(_isMac);
                GHFlatButton button = new GHFlatButton();
                button.Text = name;
                button.DarkMode = dark;
                if (narrow)
                {
                    button.HorizontalTextPadding = MacroDirectionPadding;
                    button.FontSize = MacroNarrowDirectionFontSize;
                }
                button.HorizontalOptions = LayoutOptions.Center;
                SetButtonDescription(button, "Add " + name);
                button.Clicked += (s, e) =>
                {
                    AppUtils.PlayButtonClickedSound();
                    if (_popupMode != PopupMode.MacroEdit || !_macroChoosingDirection)
                        return;
                    _macroDraftSteps.Add(step);
                    ShowMacroDirections(false);
                    ScrollMacroStepsToEnd();
                };
                Grid.SetRow(button, i / columns);
                Grid.SetColumn(button, i % columns);
                grid.Children.Add(button);
            }
            return grid;
        }

        /* Saves the edited macro as one edit and returns to the page with the macro's row selected, so that Add gives it
           a key; a refusal is shown in the popup, which stays open */
        private void SaveMacroDraft(bool playSound)
        {
            if (_popupMode != PopupMode.MacroEdit || _editor == null || _macroDraftId == null || _macroChoosingDirection
                || !PopupOkButton.IsEnabled)
                return;
            GHMacro macro = DraftMacro();
            bool isNew = _macroDraftIsNew;
            GHKeyBindingEditResult result = _editor.SaveMacro(macro);
            if (!result.Succeeded)
            {
                SetPopupMessage(result.RefusalReason);
                return;
            }
            ClosePopup(playSound);
            ApplyResult(result, default(GHKeyIdentity), false);
            KeyBindingsListItem item = FindItem(macro.Target);
            if (item != null)
                ShowActionItem(item, false);
            if (isNew && !result.NeedsAttention)
                ShowToast("Macro saved. Choose Add to give it a key.", false, false);
        }

        /* ---------- The picker of a macro's commands ---------- */

        /* The action picker with the actions a macro can have; Add or a click on the selected row adds one with a count
           of 1 and returns to the steps */
        private void OpenMacroStepPicker()
        {
            if (_editor == null || _popupMode != PopupMode.MacroEdit || _macroDraftSteps.Count >= GHMacro.MaxSteps)
                return;
            ShowPopup(PopupMode.MacroStep, "Add Command", null, true, "Add", "Cancel");
            PopupEntry.Placeholder = "Search commands";
            PopupScrollView.IsVisible = false;
            EnsurePickerViews();
            PickerListHost.IsVisible = true;
            FillPickerRows(item => GHMacro.IsAllowedStep(item.Target, _catalog));
        }

        /* The status line says what Add will do; Add is enabled while a row is selected */
        private void RefreshMacroStepStatus()
        {
            int count = _pickerCandidates.Count;
            KeyBindingsListItem item = _pickerSelected;
            string status;
            if (count == 0)
                status = "No commands match \"" + (PopupEntry.Text ?? "").Trim() + "\".";
            else if (item == null)
                status = "Select a command for the macro.";
            else if (GHMacro.NeedsDirection(item.Target))
                status = "Adds " + item.Title + ", which needs a direction after it.";
            else
                status = "Adds " + item.Title + " to the macro.";
            PickerStatusLabel.Text = status;
            PickerCountLabel.Text = count == 0 ? "" : count == 1 ? "1 command"
                : count.ToString(CultureInfo.InvariantCulture) + " commands";
            PopupOkButton.IsEnabled = item != null;
        }

        private void AddMacroCommand(GHKeyTarget action)
        {
            if (_macroDraftSteps.Count < GHMacro.MaxSteps)
                _macroDraftSteps.Add(GHMacroStep.FromAction(action, 1));
            ShowMacroEdit();
            ScrollMacroStepsToEnd();
        }
    }
}
