using System;

namespace GnollHackX
{
    /* What the Key Bindings page's popups are sized from: the page's height, the popup's width, the platform, the
       footer's arrangement, the popup's message and a text measure */
    public sealed class GHKeyBindingsPopupLayoutInput
    {
        /* 0 or less when the page's height is not known yet */
        public double PageHeight { get; set; }
        public double PopupWidth { get; set; }
        /* A touch platform: the search box and the flat buttons are higher */
        public bool Touch { get; set; }
        /* The image buttons are on a row of their own under the flat buttons */
        public bool StackedFooter { get; set; }
        /* The message above the popup's other parts; null or empty for none */
        public string Message { get; set; }
        /* The name entry's height above the scrolled list; 0 for none */
        public double EntryHeight { get; set; }

        /* The width of a text in DIPs at a font size, bold or regular */
        public Func<string, double, bool, double> Measure { get; set; }
    }

    /* The height budget of the Key Bindings page's popups. FitPicker decides which parts of the action picker show
       and its list's height, ScrollHeightLimit the height limit of the preset popups' scrolled list, and
       ImageButtonWidth the width of the image buttons at the popup's foot. */
    public sealed class GHKeyBindingsPopupLayout
    {
        /* PopupContainer's margin of 10 above and below the popup */
        public const double PageMargin = 20;
        /* The panel's 1 DIP outline above and below */
        public const double PanelOutline = 2;
        /* The header bar: its padding of 10 above and below, the row of the title and the key cap, which is 28 high,
           and the caption under them with the stack's spacing */
        public const double HeaderPadding = 20;
        public const double KeyCapRowHeight = 28;
        public const double CaptionHeight = 18;
        /* PopupBodyLayout's padding, 12 above and 14 below, and its spacing between two shown parts */
        public const double BodyPadding = 26;
        public const double BodyGap = 10;
        /* Between the popup's width and the body's: the panel's outline and the body's padding of 14 at each side */
        public const double BodySideChrome = 30;

        /* The action picker's current card with its description line and without it */
        public const double CurrentCardHeight = 68;
        public const double CurrentCardShortHeight = 52;
        /* The search box: the entry grid's height and the box's outline, on desktop and on touch platforms */
        public const double SearchBoxHeight = 36;
        public const double TouchSearchBoxHeight = 46;
        /* PickerStatusGrid's line of Lato 12 */
        public const double StatusLineHeight = 16;

        /* The image buttons' height; the flat buttons' height on desktop and on touch platforms; the footer's row
           spacing when the image buttons are stacked under the flat buttons */
        public const double ImageButtonHeight = 50;
        public const double FlatButtonHeight = 36;
        public const double TouchFlatButtonHeight = 44;
        public const double FooterRowGap = 8;
        /* The image buttons' width, and the spacing between them */
        public const double ImageButtonMaxWidth = 150;
        public const double ImageButtonGap = 8;

        /* PopupMessageLabel: Lato 14, a line of 18 DIP */
        public const double MessageFontSize = 14;
        public const double MessageLineHeight = 18;

        /* The action picker's list: the first form whose list gets ComfortableListHeight is taken; the list is at most
           MaximumListHeight and at least MinimumListHeight, one row */
        public const double ComfortableListHeight = 200;
        public const double MaximumListHeight = 460;
        public const double MinimumListHeight = 40;
        /* The scrolled list of the Presets, Save Preset and Unsaved Changes popups */
        public const double MaximumScrollHeight = 420;
        public const double MinimumScrollHeight = 40;
        /* A preset card's buttons go under its text in a popup narrower than this */
        public const double TemplateCardButtonsBelowWidth = 482.0;
        /* Between two of a template card's buttons, and the narrowest an icon button under the text gets */
        public const double TemplateCardButtonGap = 6.0;
        public const double TemplateCardIconMinWidth = 24.0;

        /* The action picker's forms, tried in order: everything; without the current card's description line;
           without the status line too; without the current card too */
        private const int FullForm = 1;
        private const int NoDetailForm = 2;
        private const int NoStatusForm = 3;
        private const int LastForm = 4;

        /* The action picker's current card shows, and its description line */
        public bool ShowCurrent { get; internal set; }
        public bool ShowDetail { get; internal set; }
        /* The action picker's status line shows */
        public bool ShowStatus { get; internal set; }
        public double ListHeight { get; internal set; }
        /* The height the popup takes with the list, the page margin included */
        public double UsedHeight { get; internal set; }

        private GHKeyBindingsPopupLayout()
        {
        }

        /* The action picker: the first form whose list gets ComfortableListHeight, else the last form. The list takes
           what the page's height leaves, within its limits; with an unknown page height, everything shows and the list
           is MaximumListHeight. */
        public static GHKeyBindingsPopupLayout FitPicker(GHKeyBindingsPopupLayoutInput input)
        {
            CheckInput(input);
            double message = MessageHeight(input);
            int form = FullForm;
            double others = PickerFixedHeight(input, message, form);
            if (input.PageHeight > 0)
            {
                while (form < LastForm && input.PageHeight - others < ComfortableListHeight)
                {
                    form++;
                    others = PickerFixedHeight(input, message, form);
                }
            }

            GHKeyBindingsPopupLayout layout = new GHKeyBindingsPopupLayout();
            layout.ShowDetail = form < NoDetailForm;
            layout.ShowStatus = form < NoStatusForm;
            layout.ShowCurrent = form < LastForm;
            layout.ListHeight = input.PageHeight > 0
                ? Math.Max(MinimumListHeight, Math.Min(MaximumListHeight, input.PageHeight - others))
                : MaximumListHeight;
            layout.UsedHeight = others + layout.ListHeight;
            return layout;
        }

        /* The height limit of the scrolled list of the popups that have one: what the page's height leaves after the
           margin, the outline, the header with its caption, the body's padding, the message's lines with their gap,
           the entry with its gap, and the footer with its gap; MaximumScrollHeight with an unknown page height */
        public static double ScrollHeightLimit(GHKeyBindingsPopupLayoutInput input)
        {
            CheckInput(input);
            if (input.PageHeight <= 0)
                return MaximumScrollHeight;
            double message = MessageHeight(input);
            double entry = input.EntryHeight > 0 ? input.EntryHeight + BodyGap : 0;
            double others = FrameHeight() + (message > 0 ? message + BodyGap : 0) + entry + BodyGap
                + FooterHeight(input);
            return Math.Max(MinimumScrollHeight, Math.Min(MaximumScrollHeight, input.PageHeight - others));
        }

        /* Whether a template card's buttons go under its text rather than beside it */
        public static bool TemplateCardButtonsBelow(double popupWidth)
        {
            return popupWidth < TemplateCardButtonsBelowWidth;
        }

        /* The width of each of count icon buttons in a row under a template card's text: the button's height, or what
           availableWidth leaves for each after the spacing between them where that is less, never below
           TemplateCardIconMinWidth */
        public static double TemplateCardIconWidth(double availableWidth, double buttonHeight, int count)
        {
            if (count < 1)
                return Math.Max(TemplateCardIconMinWidth, buttonHeight);
            double share = (availableWidth - (count - 1) * TemplateCardButtonGap) / count;
            return Math.Max(TemplateCardIconMinWidth, Math.Min(buttonHeight, share));
        }

        /* ImageButtonMaxWidth, or half of the body's width less the spacing between the buttons where that is less */
        public static double ImageButtonWidth(double popupWidth)
        {
            double body = Math.Max(0, popupWidth - BodySideChrome);
            return Math.Max(0, Math.Min(ImageButtonMaxWidth, (body - ImageButtonGap) / 2));
        }

        /* The message's height: its lines at the body's width, each part between line breaks wrapped greedily by
           words, a word wider than a line taking as many lines as it needs; 0 for no message */
        public static double MessageHeight(GHKeyBindingsPopupLayoutInput input)
        {
            CheckInput(input);
            return CountMessageLines(input) * MessageLineHeight;
        }

        private static void CheckInput(GHKeyBindingsPopupLayoutInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (input.Measure == null)
                throw new ArgumentException("The input has no Measure", nameof(input));
        }

        /* The margin, the outline, the header with its caption and the body's padding */
        private static double FrameHeight()
        {
            return PageMargin + PanelOutline + HeaderPadding + KeyCapRowHeight + CaptionHeight + BodyPadding;
        }

        /* The footer: the image buttons, under the flat buttons when stacked */
        private static double FooterHeight(GHKeyBindingsPopupLayoutInput input)
        {
            if (!input.StackedFooter)
                return ImageButtonHeight;
            return (input.Touch ? TouchFlatButtonHeight : FlatButtonHeight) + FooterRowGap + ImageButtonHeight;
        }

        /* Everything of the action picker but its list in a form: the frame, then the body's shown parts, the list
           counted as one, with a gap between two of them */
        private static double PickerFixedHeight(GHKeyBindingsPopupLayoutInput input, double message, int form)
        {
            int parts = 3;
            double sum = (input.Touch ? TouchSearchBoxHeight : SearchBoxHeight) + FooterHeight(input);
            if (message > 0)
            {
                parts++;
                sum += message;
            }
            if (form < LastForm)
            {
                parts++;
                sum += form < NoDetailForm ? CurrentCardHeight : CurrentCardShortHeight;
            }
            if (form < NoStatusForm)
            {
                parts++;
                sum += StatusLineHeight;
            }
            return FrameHeight() + sum + (parts - 1) * BodyGap;
        }

        private static int CountMessageLines(GHKeyBindingsPopupLayoutInput input)
        {
            string message = input.Message;
            if (string.IsNullOrEmpty(message))
                return 0;
            double width = Math.Max(1, input.PopupWidth - BodySideChrome);
            double space = input.Measure(" ", MessageFontSize, false);
            string[] paragraphs = message.Replace("\r\n", "\n").Split('\n');
            char[] separators = { ' ' };
            int lines = 0;
            foreach (string paragraph in paragraphs)
            {
                string[] words = paragraph.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                lines++;
                double lineWidth = 0;
                bool lineEmpty = true;
                foreach (string word in words)
                {
                    double w = input.Measure(word, MessageFontSize, false);
                    if (!lineEmpty && lineWidth + space + w <= width)
                    {
                        lineWidth += space + w;
                        continue;
                    }
                    if (!lineEmpty)
                        lines++;
                    if (w > width)
                    {
                        int extra = (int)Math.Ceiling(w / width) - 1;
                        lines += extra;
                        lineWidth = w - extra * width;
                    }
                    else
                    {
                        lineWidth = w;
                    }
                    lineEmpty = false;
                }
            }
            return lines;
        }
    }
}
