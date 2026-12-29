using System;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
using Xamarin.Essentials;
using Xamarin.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* GetLine: the text prompt the game opens, with its entry, initial selection, autocomplete, caption menu and
       buttons. */
    public partial class GamePage
    {
        /* The Cancel button's label at a wish, where it answers "?" and the engine opens its suggestion menu */
        internal const string GetLineSuggestText = "Suggest";

        /* The label of the keyboard button names the keyboard that it opens */
        private const string GetLineTextKeyboardText = "abc";
        private const string GetLineNumberKeyboardText = "123";

        private int _getLineStyle = 0;
        private Regex _getLineRegex = null;
        private string _getLineInitialText = null;
        /* The starting caret or selection is applied again after the entry's first focus on this prompt */
        private bool _getLineInitialSelectionPending = false;
        /* The prompt is going to focus its entry and the entry has not had focus yet */
        private bool _getLineFocusPending = false;
        /* The player has typed into the entry on this prompt before its first focus */
        private bool _getLineTypedBeforeFocus = false;
        private void GetLine(string query, string placeholder, string linesuffix, string introline, string initialText, int style, int attr, int color)
        {
            SetGetLineError(null);
            GetLineOkButton.IsEnabled = true;
            GetLineCancelButton.IsEnabled = true;
            GetLineQuestionMarkButton.IsEnabled = true;
            GetLineMenuButton.IsEnabled = true;
            GetLineCloseButton.IsEnabled = true;

            Color clr = UIUtils.NHColor2XColor(color, attr, false, false); /* Non-title / white coloring works better here */
            string PlaceHolderText = null;
            if (!string.IsNullOrWhiteSpace(placeholder) && placeholder.Length > 0)
            {
                PlaceHolderText = char.ToUpper(placeholder[0]) + placeholder.Substring(1);
            }

            if (!string.IsNullOrWhiteSpace(introline))
                GetLineCaption.Text = introline + " ";
            else
                GetLineCaption.Text = "";

            if (!string.IsNullOrEmpty(query))
                GetLineCaption.Text += query;

            if (!string.IsNullOrWhiteSpace(linesuffix) && linesuffix != " -")
                GetLineCaption.Text += " " + linesuffix;

            GetLineCaption.TextColor = clr;

            GetLineEntryText.Text = "";
            GetLineEntryText.MaxLength = GHConstants.BUFSZ - 1;
            _getLineFocusPending = false;
            _getLineTypedBeforeFocus = false;
            _getLineInitialText = initialText;
            _getLineInitialSelectionPending = !string.IsNullOrEmpty(initialText);
            if (_getLineInitialSelectionPending)
                GetLineEntryText.Text = initialText;
            GetLineQuestionMarkButton.IsVisible = false;
            GetLineKeyboardButton.IsVisible = false;
            GetLineMenuButton.IsVisible = false;
            GetLineCloseButton.IsVisible = false;
            GetLineEntryText.IsEnabled = true;
            GetLineEntryText.IsVisible = true;
            GetLineEntryText.Keyboard = Keyboard.Default;
            _getLineEntryWidth = 320;
            GetLineAutoComplete.Text = "";
            GetLineAutoComplete.IsVisible = false;

            _getLineStyle = style;
            if (_getLineInitialSelectionPending)
                SetGetLineInitialSelection();
            _getLineRegex = null;
            GetLineCancelButton.Text = "Cancel";

            switch (style)
            {
                case (int)getline_types.GETLINE_EXTENDED_COMMAND:
                    _getLineEntryWidth = 230;
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineAutoComplete.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the command";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_]{0,64}$");
                    break;
                case (int)getline_types.GETLINE_LEVELPORT:
                    GetLineEntryText.Placeholder = "Type the level here";
                    OpenGetLineWithNumbers();
                    _getLineRegex = new Regex(GHPromptText.GeneralPattern);
                    break;
                case (int)getline_types.GETLINE_WIZ_LEVELPORT:
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the level";
                    _getLineEntryWidth = 230;
                    OpenGetLineWithNumbers();
                    _getLineRegex = new Regex(GHPromptText.GeneralPattern);
                    break;
                case (int)getline_types.GETLINE_LEVEL_CHANGE:
                case (int)getline_types.GETLINE_NUMBERS_ONLY:
                    _getLineEntryWidth = 240;
                    GetLineEntryText.Keyboard = Keyboard.Numeric;
                    if (style == (int)getline_types.GETLINE_LEVEL_CHANGE)
                        GetLineEntryText.Placeholder = "Type the level here";
                    else
                        GetLineEntryText.Placeholder = "Type the number here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_? ]{0,32}$");
                    break;
                case (int)getline_types.GETLINE_WISHING:
                    GetLineEntryText.Placeholder = "Type your wish here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \(\:\)\+\-\'\?]{0,128}$");
                    GetLineCancelButton.Text = GetLineSuggestText;
                    GetLineMenuButton.IsVisible = true;
                    GetLineCloseButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_GENESIS:
                    GetLineEntryText.Placeholder = "Type the monster here";
                    _getLineRegex = new Regex(GHPromptText.PrintableAsciiPattern);
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_POLYMORPH:
                case (int)getline_types.GETLINE_GENOCIDE:
                case (int)getline_types.GETLINE_MONSTER:
                    GetLineEntryText.Placeholder = "Type the monster here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \-]{0,64}$");
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_MONSTER_CLASS:
                    _getLineEntryWidth = 230;
                    GetLineEntryText.MaxLength = 1;
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the monster class";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \'\&\#\:\;]{0,64}$");
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_TUNE:
                    _getLineEntryWidth = 240;
                    GetLineEntryText.Placeholder = "Type the tune here";
                    _getLineRegex = new Regex(@"^[A-Za-z]{0,10}$");
                    break;
                case (int)getline_types.GETLINE_QUESTION:
                    GetLineEntryText.Placeholder = "Type the answer here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-\']{0,128}$");
                    break;
                case (int)getline_types.GETLINE_MENU_SEARCH:
                    GetLineEntryText.Placeholder = "Type the search here";
                    _getLineRegex = new Regex(GHPromptText.PrintableAsciiPattern);
                    break;
                case (int)getline_types.GETLINE_PACKORDER:
                    GetLineEntryText.Placeholder = "Type the item symbols";
                    GetLineEntryText.Keyboard = Keyboard.Plain; /* No automatic corrections */
                    _getLineRegex = new Regex(GHPromptText.PrintableAsciiPattern);
                    break;
                case (int)getline_types.GETLINE_PLAIN:
                    GetLineEntryText.Placeholder = PlaceHolderText ?? "Type the text here";
                    GetLineEntryText.Keyboard = Keyboard.Plain; /* No automatic corrections */
                    _getLineRegex = new Regex(GHPromptText.PrintableAsciiPattern);
                    break;
                case (int)getline_types.GETLINE_THRESHOLD:
                    GetLineEntryText.Placeholder = "Type the value here";
                    GetLineEntryText.Keyboard = Keyboard.Plain; /* The numeric keyboard has no comparison signs */
                    _getLineRegex = new Regex(GHPromptText.ThresholdPattern);
                    break;
                case (int)getline_types.GETLINE_LABEL_NAME:
                case (int)getline_types.GETLINE_LABEL_NAME_PREFILLED_SELECTED:
                    GetLineEntryText.Placeholder = PlaceHolderText ?? "Type the text here";
                    GetLineEntryText.MaxLength = GHConstants.PL_PSIZ - 1;
                    _getLineRegex = new Regex(GHPromptText.GeneralPattern);
                    break;
                default:
                    GetLineEntryText.Placeholder = PlaceHolderText ?? "Type the text here";
                    //_getLineRegex = new Regex(@"^[A-Za-z0-9_ åäöÅÄÖ\$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-]{0,128}$");
                    _getLineRegex = new Regex(GHPromptText.GeneralPattern);
                    break;
            }
            UpdateGetLineEntryWidth();

            //if(PlayingReplay)
            //{
            //    GetLineOkButton.IsEnabled = false;
            //    GetLineCancelButton.IsEnabled = false;
            //    GetLineQuestionMarkButton.IsEnabled = false;
            //    GetLineMenuButton.IsEnabled = false;
            //    //GetLineEntryText.IsEnabled = false;
            //}

            BumpGamepadDialogSerial();
            GetLineGrid.IsVisible = true;
            _getLinePromptSerial++;

            if(!PlayingReplay)
            {
                /* With the controller in use, the on-screen keyboard opens once the entry has been focused, except at a
                   wish, where Suggest is the controller's way to wish and Y opens the keyboard */
                bool openScreenKeyboard = GHScreenKeyboard.IsAvailable && style != (int)getline_types.GETLINE_WISHING;
                if(GHApp.AutoFocusOnEntry || openScreenKeyboard)
                {
                    _getLineFocusPending = true;
#if GNH_MAUI
                    int promptSerial = _getLinePromptSerial;
                    var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                    timer.Interval = TimeSpan.FromSeconds(GHConstants.KeyboardFocusDelay);
                    timer.IsRepeating = false;
                    timer.Tick += (s, e) => { FocusToGetLineEntry(promptSerial, openScreenKeyboard); };
                    timer.Start();
#else
                    GetLineEntryText.Focus();
                    if (openScreenKeyboard)
                        ShowGetLineScreenKeyboard();
#endif
                }
            }
        }

        /* The prompt's entry width at a Screen Scale of 100% */
        private double _getLineEntryWidth = 320;

        /* Sets the entry's width at the current Screen Scale, narrower if the frame has no room for it beside the buttons */
        private void UpdateGetLineEntryWidth()
        {
            double scale = GHApp.CustomScreenScale;
            double frameWidth = Math.Min(_currentPageWidth - GetLineGrid.Padding.HorizontalThickness, 440 * scale);
            double buttonWidth = 50 * scale + 6; /* With the spacing of the row */
            double roomForEntry = frameWidth - GetLineFrame.Padding.HorizontalThickness
                - (GetLineQuestionMarkButton.IsVisible ? buttonWidth : 0)
                - (GetLineKeyboardButton.IsVisible ? buttonWidth : 0);
            GetLineEntryText.WidthRequest = Math.Max(100, Math.Min(_getLineEntryWidth * scale, roomForEntry));
        }

        /* Whether a number type opens an on-screen keyboard that has only numbers */
        private static bool HasNumberScreenKeyboard { get { return (GHApp.IsAndroid || GHApp.IsiOS) && !GHApp.IsKeyboardConnected; } }

        /* On iPad, another tap on the entry replaces the number pad with the full keyboard */
        private static bool IsNumberScreenKeyboardReplacedByTap { get { return GHApp.IsiOS && DeviceInfo.Idiom == DeviceIdiom.Tablet; } }

        /* For a prompt that takes a number or a name: opens with numbers where they have a keyboard of their own, and shows
           the keyboard button if nothing else leads to letters */
        private void OpenGetLineWithNumbers()
        {
            bool isNumber = HasNumberScreenKeyboard;
            GetLineKeyboardButton.IsVisible = isNumber && !IsNumberScreenKeyboardReplacedByTap;
            SetGetLineNumberKeyboard(isNumber);
        }

        private void SetGetLineNumberKeyboard(bool isNumber)
        {
            GetLineEntryText.Keyboard = isNumber ? Keyboard.Numeric : Keyboard.Plain;
            GetLineKeyboardButton.Text = isNumber ? GetLineTextKeyboardText : GetLineNumberKeyboardText;
        }

        /* Shows why OK was refused, with a red frame; an empty reason clears both */
        private void SetGetLineError(string reason)
        {
            bool isError = !string.IsNullOrEmpty(reason);
#if GNH_MAUI
            GetLineFrame.Stroke = isError ? SolidColorBrush.Red : SolidColorBrush.Black;
#else
            GetLineFrame.BorderColor = isError ? GHColors.Red : GHColors.Black;
#endif
            GetLineErrorLabel.Text = isError ? reason : "";
            GetLineErrorLabel.IsVisible = isError;
        }

        /* Counts getline prompts, so that a focus timer acts only on the prompt that started it */
        private int _getLinePromptSerial = 0;

        private void FocusToGetLineEntry(int promptSerial, bool openScreenKeyboard)
        {
            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            bool isCurrentPrompt = promptSerial == _getLinePromptSerial && GetLineGrid.IsVisible;
            if (GHApp.AutoFocusOnEntry || isCurrentPrompt)
                GetLineEntryText.Focus();
            if (openScreenKeyboard && isCurrentPrompt)
                ShowGetLineScreenKeyboard();
        }

        /* Whether typed characters go through TypeIntoUnfocusedGetLine, as the entry does not get them yet */
        private bool IsGetLineFocusPending { get { return _getLineFocusPending && GetLineGrid.IsVisible && !GetLineEntryText.IsFocused; } }

        /* Types a character at the end of the entry while it has no focus; returns whether the key press is used up */
        private bool TypeIntoUnfocusedGetLine(int character)
        {
            if (character <= 0 || character > char.MaxValue || char.IsControl((char)character) || char.IsSurrogate((char)character))
                return false;

            string text = GetLineEntryText.Text ?? "";
            /* The first character replaces a selected starting text */
            if (IsGetLineStartingTextSelected && !_getLineTypedBeforeFocus)
                text = "";
            if (text.Length >= GetLineEntryText.MaxLength)
                return true;

            _getLineTypedBeforeFocus = true;
            _getLineInitialSelectionPending = true;
            GetLineEntryText.Text = text + (char)character;
            SetGetLineInitialSelection();
            return true;
        }

        /* The character typed by a key that arrives as a special key; 0 for a key that types none. A keypad digit goes
           on to HandleKeyPress as its digit. */
        private static int GetLineCharacterOfSpecialKey(GHSpecialKey key)
        {
            switch (key)
            {
            case GHSpecialKey.Space:
                return ' ';
            case GHSpecialKey.Add:
                return '+';
            case GHSpecialKey.Subtract:
                return '-';
            case GHSpecialKey.Multiply:
                return '*';
            case GHSpecialKey.Divide:
                return '/';
            default:
                return 0;
            }
        }

        /* Whether the prompt opens with its starting text selected */
        private bool IsGetLineStartingTextSelected
        {
            get
            {
                return _getLineStyle == (int)getline_types.GETLINE_GENERAL_PREFILLED_SELECTED
                    || _getLineStyle == (int)getline_types.GETLINE_LABEL_NAME_PREFILLED_SELECTED;
            }
        }

        /* Puts the caret after the text, or selects all of it if IsGetLineStartingTextSelected until the player has
           typed over it */
        private void SetGetLineInitialSelection()
        {
            string text = GetLineEntryText.Text;
            int length = text == null ? 0 : text.Length;
            // WORKAROUND(WA-AVALONIA-0028): ACM's entry does not report caret moves back to the Entry
            GetLineEntryText.SelectionLength = 0;
            GetLineEntryText.CursorPosition = 0;
            if (IsGetLineStartingTextSelected && !_getLineTypedBeforeFocus)
                GetLineEntryText.SelectionLength = length;
            else
                GetLineEntryText.CursorPosition = length;
        }

        private void GetLineEntryText_Focused(object sender, FocusEventArgs e)
        {
            _getLineFocusPending = false;
            if (!_getLineInitialSelectionPending)
                return;
            _getLineInitialSelectionPending = false;
            /* The next key may reach the entry before the dispatched call below */
            if (_getLineTypedBeforeFocus)
                SetGetLineInitialSelection();
            int promptSerial = _getLinePromptSerial;
            /* Runs after the platform has placed the caret for the tap that focused the entry */
            Action apply = () =>
            {
                if (promptSerial == _getLinePromptSerial && GetLineGrid.IsVisible)
                    SetGetLineInitialSelection();
            };
#if GNH_MAUI
            if (Dispatcher == null || !Dispatcher.Dispatch(apply))
                apply();
#else
            Device.BeginInvokeOnMainThread(apply);
#endif
        }

        /* Focuses the entry and opens the on-screen keyboard for it; false when the keyboard is not available */
        private bool ShowGetLineScreenKeyboard()
        {
            if (PlayingReplay || !GetLineGrid.IsVisible || !GetLineEntryText.IsEnabled || !GHScreenKeyboard.IsAvailable)
                return false;
            if (!GetLineEntryText.IsFocused)
                GetLineEntryText.Focus();
            return GHScreenKeyboard.Show(GetLineEntryText, GHScreenKeyboardMode.SingleLine);
        }

        private void HideGetLine()
        {
            GHScreenKeyboard.Hide();
            _getLineFocusPending = false;
            GetLineGrid.IsVisible = false;
            GetLineEntryText.Text = "";
            GetLineCaption.Text = "";
            GetLineEntryText.IsEnabled = false;
            GetLineEntryText.Unfocus();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.GetLineAnswer);
        }

        private void EnterGetLineText(string enteredLine)
        {
            if(enteredLine != null)
            {
                GetLineEntryText.Text = enteredLine;
            }
        }

        private void GetLineOkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            GetLineCloseButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = GetLineEntryText.Text;
            if (string.IsNullOrEmpty(GetLineEntryText.Text))
            {
                res = "";
            }
            else if (string.IsNullOrWhiteSpace(GetLineEntryText.Text))
            {
                res = " ";
            }
            else
            {
                res.Trim();
            }

            res = GHPromptText.NormalizePunctuation(res);

            if(_getLineRegex != null && !_getLineRegex.IsMatch(res))
            {
                SetGetLineError(GHPromptText.GetRejectionReason(_getLineRegex, res));
                GetLineEntryText.Focus();
                GetLineOkButton.IsEnabled = true;
                GetLineCancelButton.IsEnabled = true;
                GetLineQuestionMarkButton.IsEnabled = true;
                GetLineCloseButton.IsEnabled = true;
                return;
            }
            SetGetLineError(null);

            /* Style-dependent behavior */
            switch (_getLineStyle)
            {
                case (int)getline_types.GETLINE_EXTENDED_COMMAND:
                    res = res.ToLower();
                    break;
                case (int)getline_types.GETLINE_WISHING:
                    if (res == "" || res == " ")
                    {
                        ConfirmEmptyWish(res);
                        return;
                    }
                    break;
                case (int)getline_types.GETLINE_GENERAL_PREFILLED:
                case (int)getline_types.GETLINE_GENERAL_PREFILLED_SELECTED:
                case (int)getline_types.GETLINE_LABEL_NAME_PREFILLED_SELECTED:
                    /* A cleared pre-filled answer removes the old text */
                    if (res == "" && !string.IsNullOrEmpty(_getLineInitialText))
                        res = " ";
                    break;
                default:
                    break;
            }

            SendGetLineOkResponse(res);
        }

        private void SendGetLineOkResponse(string res)
        {
            GHApp.AddSentryBreadcrumb("GetLineOkButton (" + GetLineCaption.Text + "): " + res, GHConstants.SentryGnollHackButtonClickCategoryName);
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, res));
            HideGetLine();
        }

        private void EnableGetLineButtons()
        {
            GetLineOkButton.IsEnabled = true;
            GetLineCancelButton.IsEnabled = true;
            GetLineQuestionMarkButton.IsEnabled = true;
            GetLineCloseButton.IsEnabled = true;
        }

        /* An empty wish spends the wish: on no item with Empty Wish is Nothing, otherwise on a random item */
        private async void ConfirmEmptyWish(string res)
        {
            try
            {
                await ConfirmEmptyWishAsync(res);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                EnableGetLineButtons();
            }
        }

        private async Task ConfirmEmptyWishAsync(string res)
        {
            int promptSerial = _getLinePromptSerial;
            bool isNothing = GHApp.EmptyWishIsNothing;
            bool accepted = isNothing
                ? await ShowMessagePopupAsync("Forgo Wish", "Forgo this wish and receive no item?", "Yes", "No")
                : await ShowMessagePopupAsync("Cancel Wish", "Cancel the wish and receive a random item instead?", "Yes", "No");
            /* The popup times out after five minutes, and the prompt may have closed meanwhile */
            if (promptSerial != _getLinePromptSerial || !GetLineGrid.IsVisible)
                return;
            if (accepted)
                SendGetLineOkResponse(isNothing ? "nothing" : res);
            else
                EnableGetLineButtons();
        }

        private void GetLineQuestionMarkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            GetLineCloseButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = "?";
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, res));
            HideGetLine();
        }

        private void GetLineKeyboardButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay || !GetLineGrid.IsVisible)
                return;
            AppUtils.PlayButtonClickedSound();
            SetGetLineNumberKeyboard(GetLineKeyboardButton.Text == GetLineNumberKeyboardText);
            GetLineEntryText.Focus();
        }

        private void GetLineCancelButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            GetLineCloseButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = _getLineStyle == (int)getline_types.GETLINE_WISHING ? "?" : '\x1B'.ToString();
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, res));

            HideGetLine();
        }

        /* Answers Escape; at a wish the engine grants a random item */
        private void SendGetLineEscape()
        {
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            GetLineCloseButton.IsEnabled = false;
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, '\x1B'.ToString()));
            HideGetLine();
        }

        /* The red X and Android's Back at a wish: Escape once the player confirms, since both are easy to hit by
           accident */
        private async Task ConfirmGetLineCloseAsync()
        {
            if (PlayingReplay || !GetLineGrid.IsVisible || !GetLineCloseButton.IsVisible || !GetLineCloseButton.IsEnabled)
                return;
            int promptSerial = _getLinePromptSerial;
            GetLineCloseButton.IsEnabled = false;
            bool accepted = await ShowMessagePopupAsync("Cancel Wish", "Cancel the wish and receive a random item instead?",
                "Yes", "No");
            /* The popup times out after five minutes, and the prompt may have closed meanwhile */
            if (promptSerial != _getLinePromptSerial || !GetLineGrid.IsVisible)
                return;
            if (accepted)
                SendGetLineEscape();
            else
                GetLineCloseButton.IsEnabled = true;
        }

        private async void GetLineCloseButton_BtnClicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                AppUtils.PlayButtonClickedSound();
                await ConfirmGetLineCloseAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GetLineCloseButton.IsEnabled = true;
            }
        }

        /* Escape on a keyboard, B on a controller: at a wish a random item without a confirmation, otherwise
           Cancel */
        private void PressGetLineEscape()
        {
            if (PlayingReplay)
                return;
            if (GetLineCloseButton.IsVisible)
            {
                if (GetLineCloseButton.IsEnabled)
                {
                    AppUtils.PlayButtonClickedSound();
                    SendGetLineEscape();
                }
            }
            else if (GetLineCancelButton.IsEnabled)
            {
                GetLineCancelButton_Clicked(null, null);
            }
        }

        /* F1 on a keyboard, X on a controller: "?" where it is shown, Suggest at a wish */
        private void PressGetLineHelp()
        {
            if (GetLineQuestionMarkButton.IsVisible && GetLineQuestionMarkButton.IsEnabled)
                GetLineQuestionMarkButton_Clicked(null, null);
            else if (_getLineStyle == (int)getline_types.GETLINE_WISHING && GetLineCancelButton.IsEnabled)
                GetLineCancelButton_Clicked(null, null);
        }

        private void GetLineEntryText_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (PlayingReplay)
                return;
            if (GetLineErrorLabel.IsVisible)
                SetGetLineError(null);
            if (GetLineAutoComplete.IsVisible)
                UpdateGetLineAutoComplete();
        }

        private void GetLineEntryText_Completed(object sender, EventArgs e)
        {
            /* The on-screen keyboard's Enter closes the keyboard itself */
            GHScreenKeyboard.MarkClosed();
            if (PlayingReplay)
                return;
            if (GetLineGrid.IsVisible && GetLineOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                GetLineOkButton_Clicked(sender, e);
            }
        }


#if GNH_MAUI
        private void GetLineAutoCompleteTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void GetLineAutoCompleteTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;
            if(GetLineAutoComplete.Text != "")
            {
                GetLineEntryText.Text = GetLineAutoComplete.Text;
            }
        }

        private void UpdateGetLineAutoComplete()
        {
            if(_getLineStyle == (int)getline_types.GETLINE_EXTENDED_COMMAND)
            {
                if (string.IsNullOrEmpty(GetLineEntryText.Text))
                {
                    GetLineAutoComplete.Text = "";
                    return;
                }

                if (ExtendedCommands == null)
                    return;

                string searchstring = GetLineEntryText.Text.ToLower();
                for (int i = 0; i < ExtendedCommands.Count; i++)
                {
                    string command = ExtendedCommands[i];
                    if (command == null)
                        break;
                    if (command.ToLower().StartsWith(searchstring))
                    {
                        GetLineAutoComplete.Text = command;
                        break;
                    }
                }
            }
        }

#if GNH_MAUI
        private async void GetLineCaptionTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private async void GetLineCaptionTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            try
            {
                await GetLineCaptionTapGestureRecognizer_TappedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GetLineCaption.IsEnabled = true;
            }
        }

#if GNH_MAUI
        private async Task GetLineCaptionTapGestureRecognizer_TappedAsync(object sender, TappedEventArgs e)
#else
        private async Task GetLineCaptionTapGestureRecognizer_TappedAsync(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;
            switch (_getLineStyle)
            {
                case (int)getline_types.GETLINE_WISHING:
                case (int)getline_types.GETLINE_GENESIS:
                case (int)getline_types.GETLINE_POLYMORPH:
                case (int)getline_types.GETLINE_GENOCIDE:
                case (int)getline_types.GETLINE_MONSTER:
                case (int)getline_types.GETLINE_MONSTER_CLASS:
                    GetLineCaption.IsEnabled = false;
                    AppUtils.PlayButtonClickedSound();
                    var menuPage = new GameMenuPage(this, true);
                    await GHApp.PushModalPageAsync(menuPage);
                    GetLineCaption.IsEnabled = true;
                    break;
                default:
                    break;

            }
        }

        private async void GetLineMenuButton_BtnClicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                GetLineMenuButton.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                var menuPage = new GameMenuPage(this, true);
                await GHApp.PushModalPageAsync(menuPage);
                GetLineMenuButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GetLineMenuButton.IsEnabled = true;
            }
        }
    }
}
