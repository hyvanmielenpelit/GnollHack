using System;
using Xunit;
using PopupLayout = GnollHackX.GHKeyBindingsPopupLayout;

namespace GnollHackX.UnitTests
{
    /* Covers the Key Bindings page's popup height budget with a fixed-width fake measure: across a sweep of page
       heights and popup widths the action picker and the scrolled list fit the page; the action picker's forms are
       taken in order; the reported cases give their list heights; the message's lines are counted at line breaks and
       by words; the image buttons fit the body; a template card's icon buttons fit its row; an unknown page height
       shows everything. */
    public class GHKeyBindingsPopupLayoutTests
    {
        /* 0.55 x the font size per character, 0.6 in bold */
        private static double Measure(string text, double size, bool bold)
        {
            return string.IsNullOrEmpty(text) ? 0 : text.Length * size * (bold ? 0.6 : 0.55);
        }

        /* The image buttons go under the flat buttons in a popup narrower than this */
        private const double StackedFooterWidth = 500;

        /* 150 characters: 24 words of five letters and a word of six, five lines at a body 270 wide */
        private static readonly string LongMessage = Repeat("abcde ", 24) + "abcdef";

        private static string Repeat(string text, int count)
        {
            string result = "";
            int i;
            for (i = 0; i < count; i++)
                result += text;
            return result;
        }

        private static GHKeyBindingsPopupLayoutInput Input(double pageHeight, double popupWidth, bool touch,
            bool stacked, string message)
        {
            GHKeyBindingsPopupLayoutInput input = new GHKeyBindingsPopupLayoutInput();
            input.PageHeight = pageHeight;
            input.PopupWidth = popupWidth;
            input.Touch = touch;
            input.StackedFooter = stacked;
            input.Message = message;
            input.Measure = Measure;
            return input;
        }

        /* The margin, the outline, the header with its caption and the body's padding */
        private static double Frame()
        {
            return PopupLayout.PageMargin + PopupLayout.PanelOutline + PopupLayout.HeaderPadding
                + PopupLayout.KeyCapRowHeight + PopupLayout.CaptionHeight + PopupLayout.BodyPadding;
        }

        private static double Footer(bool touch, bool stacked)
        {
            if (!stacked)
                return PopupLayout.ImageButtonHeight;
            return (touch ? PopupLayout.TouchFlatButtonHeight : PopupLayout.FlatButtonHeight)
                + PopupLayout.FooterRowGap + PopupLayout.ImageButtonHeight;
        }

        /* The action picker without its list and without a message, in form 1 to 4 */
        private static double PickerChrome(int form, bool touch, bool stacked)
        {
            int parts = 3;
            double sum = Frame() + (touch ? PopupLayout.TouchSearchBoxHeight : PopupLayout.SearchBoxHeight)
                + Footer(touch, stacked);
            if (form <= 3)
            {
                parts++;
                sum += form == 1 ? PopupLayout.CurrentCardHeight : PopupLayout.CurrentCardShortHeight;
            }
            if (form <= 2)
            {
                parts++;
                sum += PopupLayout.StatusLineHeight;
            }
            return sum + (parts - 1) * PopupLayout.BodyGap;
        }

        /* 1: everything; 2: without the description line; 3: without the status line too; 4: without the card too */
        private static int Form(PopupLayout layout)
        {
            if (!layout.ShowCurrent)
            {
                Assert.False(layout.ShowStatus || layout.ShowDetail, "the status or the detail without the card");
                return 4;
            }
            if (!layout.ShowStatus)
            {
                Assert.False(layout.ShowDetail, "the detail without the status line");
                return 3;
            }
            return layout.ShowDetail ? 1 : 2;
        }

        [Fact]
        public void PickerFitsEveryPage()
        {
            double h;
            double w;
            for (h = 360; h <= 1200; h += 20)
            {
                for (w = 300; w <= 640; w += 20)
                {
                    foreach (bool touch in new bool[] { false, true })
                    {
                        bool stacked = w < StackedFooterWidth;
                        PopupLayout layout = PopupLayout.FitPicker(Input(h, w, touch, stacked, null));
                        string at = w + " x " + h + (touch ? " touch" : " desktop");
                        Assert.True(layout.UsedHeight <= h + 1e-6, at + ": the popup takes " + layout.UsedHeight);
                        Assert.True(layout.ListHeight >= PopupLayout.MinimumListHeight - 1e-6,
                            at + ": the list is " + layout.ListHeight);
                        Assert.True(layout.ListHeight <= PopupLayout.MaximumListHeight + 1e-6,
                            at + ": the list is " + layout.ListHeight);
                        int form = Form(layout);
                        Assert.True(Math.Abs(layout.UsedHeight - layout.ListHeight
                            - PickerChrome(form, touch, stacked)) < 1e-6, at + ": the rest of the popup");
                    }
                }
            }
        }

        [Fact]
        public void PickerTakesTheFirstFormWithAComfortableList()
        {
            double h;
            double w;
            for (h = 360; h <= 1200; h += 5)
            {
                for (w = 300; w <= 640; w += 20)
                {
                    foreach (bool touch in new bool[] { false, true })
                    {
                        bool stacked = w < StackedFooterWidth;
                        PopupLayout layout = PopupLayout.FitPicker(Input(h, w, touch, stacked, null));
                        string at = w + " x " + h + (touch ? " touch" : " desktop");
                        int form = Form(layout);
                        if (form > 1)
                            Assert.True(h - PickerChrome(form - 1, touch, stacked) < PopupLayout.ComfortableListHeight,
                                at + ": form " + (form - 1) + " would have left enough");
                        if (form < 4)
                            Assert.True(h - PickerChrome(form, touch, stacked)
                                >= PopupLayout.ComfortableListHeight - 1e-6,
                                at + ": form " + form + " leaves too little");
                    }
                }
            }
        }

        [Fact]
        public void ReportedCases()
        {
            /* 640 wide, page 800 high, desktop: 324 besides the list, which gets its maximum */
            PopupLayout wide = PopupLayout.FitPicker(Input(800, 640, false, false, null));
            Assert.Equal(1, Form(wide));
            Assert.Equal(324.0, wide.UsedHeight - wide.ListHeight, 6);
            Assert.Equal(460.0, wide.ListHeight, 6);

            /* 357 wide, page 780 high, desktop, stacked: 368 besides the list */
            PopupLayout narrow = PopupLayout.FitPicker(Input(780, 357, false, true, null));
            Assert.Equal(1, Form(narrow));
            Assert.Equal(368.0, narrow.UsedHeight - narrow.ListHeight, 6);
            Assert.Equal(412.0, narrow.ListHeight, 6);
            Assert.Equal(780.0, narrow.UsedHeight, 6);

            /* Page 360 high, desktop, stacked: the last form, 264 besides the list */
            PopupLayout low = PopupLayout.FitPicker(Input(360, 357, false, true, null));
            Assert.Equal(4, Form(low));
            Assert.Equal(264.0, low.UsedHeight - low.ListHeight, 6);
            Assert.Equal(96.0, low.ListHeight, 6);

            /* Page 360 high, touch, stacked: the last form, 282 besides the list */
            PopupLayout lowTouch = PopupLayout.FitPicker(Input(360, 357, true, true, null));
            Assert.Equal(4, Form(lowTouch));
            Assert.Equal(282.0, lowTouch.UsedHeight - lowTouch.ListHeight, 6);
            Assert.Equal(78.0, lowTouch.ListHeight, 6);
        }

        [Fact]
        public void ScrolledListFitsEveryPage()
        {
            double message = PopupLayout.MessageHeight(Input(800, 300, false, true, LongMessage));
            Assert.Equal(150, LongMessage.Length);
            Assert.Equal(5 * PopupLayout.MessageLineHeight, message, 6);

            double h;
            double w;
            for (h = 380; h <= 1200; h += 20)
            {
                for (w = 300; w <= 640; w += 20)
                {
                    foreach (bool touch in new bool[] { false, true })
                    {
                        bool stacked = w < StackedFooterWidth;
                        GHKeyBindingsPopupLayoutInput input = Input(h, w, touch, stacked, LongMessage);
                        double limit = PopupLayout.ScrollHeightLimit(input);
                        double others = Frame() + PopupLayout.MessageHeight(input) + 2 * PopupLayout.BodyGap
                            + Footer(touch, stacked);
                        string at = w + " x " + h + (touch ? " touch" : " desktop");
                        Assert.True(others + limit <= h + 1e-6, at + ": the popup takes " + (others + limit));
                        Assert.True(limit >= PopupLayout.MinimumScrollHeight - 1e-6, at + ": the limit is " + limit);
                        Assert.True(limit <= PopupLayout.MaximumScrollHeight + 1e-6, at + ": the limit is " + limit);
                    }
                }
            }
        }

        [Fact]
        public void ScrollHeightLimitOfTheLowestPage()
        {
            /* 380 less 114 for the frame, 90 and 10 for five message lines, 10 and 102 for the stacked touch footer */
            Assert.Equal(54.0, PopupLayout.ScrollHeightLimit(Input(380, 300, true, true, LongMessage)), 6);
            /* Without a message: 380 less 114, 10 and 50 */
            Assert.Equal(206.0, PopupLayout.ScrollHeightLimit(Input(380, 640, false, false, null)), 6);
            /* At most the maximum */
            Assert.Equal(PopupLayout.MaximumScrollHeight,
                PopupLayout.ScrollHeightLimit(Input(1200, 640, false, false, null)), 6);
        }

        [Fact]
        public void ScrollHeightLimitLeavesRoomForTheEntry()
        {
            /* 560 less 114, 10 and 50; the entry of 34 and its gap take 44 more */
            GHKeyBindingsPopupLayoutInput input = Input(560, 640, false, false, null);
            Assert.Equal(386.0, PopupLayout.ScrollHeightLimit(input), 6);
            input.EntryHeight = 34;
            Assert.Equal(342.0, PopupLayout.ScrollHeightLimit(input), 6);

            /* 480 less 114, 90 and 10 for five message lines, 10 and 102 for the stacked touch footer */
            GHKeyBindingsPopupLayoutInput message = Input(480, 300, true, true, LongMessage);
            Assert.Equal(154.0, PopupLayout.ScrollHeightLimit(message), 6);
            message.EntryHeight = 34;
            Assert.Equal(110.0, PopupLayout.ScrollHeightLimit(message), 6);

            /* At least the minimum; the maximum with an unknown page height */
            GHKeyBindingsPopupLayoutInput low = Input(380, 300, true, true, LongMessage);
            low.EntryHeight = 34;
            Assert.Equal(PopupLayout.MinimumScrollHeight, PopupLayout.ScrollHeightLimit(low), 6);
            GHKeyBindingsPopupLayoutInput unknown = Input(0, 640, false, false, null);
            unknown.EntryHeight = 34;
            Assert.Equal(PopupLayout.MaximumScrollHeight, PopupLayout.ScrollHeightLimit(unknown), 6);
        }

        [Fact]
        public void TemplateCardButtonsGoBelowInANarrowPopup()
        {
            Assert.Equal(482.0, PopupLayout.TemplateCardButtonsBelowWidth, 6);
            Assert.True(PopupLayout.TemplateCardButtonsBelow(481.9));
            Assert.True(PopupLayout.TemplateCardButtonsBelow(440));
            Assert.True(PopupLayout.TemplateCardButtonsBelow(300));
            Assert.False(PopupLayout.TemplateCardButtonsBelow(482));
            Assert.False(PopupLayout.TemplateCardButtonsBelow(640));
        }

        [Fact]
        public void TemplateCardIconsKeepTheirHeightInAWidePopup()
        {
            /* A 470 DIP popup less the body's chrome and the card's padding and outline */
            double available = 470 - PopupLayout.BodySideChrome - 26;
            Assert.Equal(44.0, PopupLayout.TemplateCardIconWidth(available, 44, 5), 6);
            Assert.Equal(36.0, PopupLayout.TemplateCardIconWidth(available, 36, 5), 6);
        }

        [Fact]
        public void TemplateCardIconsShrinkToFitA280Popup()
        {
            double available = 280 - PopupLayout.BodySideChrome - 26;
            double width = PopupLayout.TemplateCardIconWidth(available, 44, 5);
            Assert.True(width < 44);
            Assert.True(width >= PopupLayout.TemplateCardIconMinWidth);
            Assert.True(5 * width + 4 * PopupLayout.TemplateCardButtonGap <= available + 1e-9);
            Assert.Equal(40.0, width, 6);
        }

        [Fact]
        public void TemplateCardIconsNeverGoBelowTheMinimum()
        {
            Assert.Equal(PopupLayout.TemplateCardIconMinWidth, PopupLayout.TemplateCardIconWidth(50, 44, 5), 6);
            Assert.Equal(44.0, PopupLayout.TemplateCardIconWidth(500, 44, 0), 6);
        }

        [Fact]
        public void MessageLines()
        {
            /* Body 610 wide; a line break gives a second line */
            Assert.Equal(2 * PopupLayout.MessageLineHeight,
                PopupLayout.MessageHeight(Input(800, 640, false, false, "First line\nSecond line")), 6);
            Assert.Equal(2 * PopupLayout.MessageLineHeight,
                PopupLayout.MessageHeight(Input(800, 640, false, false, "First line\r\nSecond line")), 6);
            /* Body 270 wide: "ab", then a word of 40 letters, 308 wide, on two lines of its own, with "cd" after it */
            string longWord = Repeat("x", 40);
            Assert.Equal(3 * PopupLayout.MessageLineHeight,
                PopupLayout.MessageHeight(Input(800, 300, false, true, "ab " + longWord + " cd")), 6);
            /* An empty message has no lines */
            Assert.Equal(0.0, PopupLayout.MessageHeight(Input(800, 640, false, false, "")), 6);
            Assert.Equal(0.0, PopupLayout.MessageHeight(Input(800, 640, false, false, null)), 6);
            /* An empty message leaves the most to the list */
            Assert.Equal(PopupLayout.ScrollHeightLimit(Input(600, 640, false, false, null)),
                PopupLayout.ScrollHeightLimit(Input(600, 640, false, false, "")), 6);
        }

        [Fact]
        public void ImageButtonsFitTheBody()
        {
            double w;
            for (w = 300; w <= 640; w += 1)
            {
                double button = PopupLayout.ImageButtonWidth(w);
                Assert.True(2 * button + PopupLayout.ImageButtonGap <= w - PopupLayout.BodySideChrome + 1e-6,
                    w + ": two buttons of " + button);
                if (w >= 338)
                    Assert.Equal(PopupLayout.ImageButtonMaxWidth, button, 6);
                else
                    Assert.True(button < PopupLayout.ImageButtonMaxWidth, w + ": " + button);
            }
        }

        [Fact]
        public void UnknownPageHeight()
        {
            foreach (double h in new double[] { 0, -1 })
            {
                PopupLayout layout = PopupLayout.FitPicker(Input(h, 357, true, true, null));
                Assert.True(layout.ShowCurrent && layout.ShowDetail && layout.ShowStatus, "everything shows");
                Assert.Equal(PopupLayout.MaximumListHeight, layout.ListHeight, 6);
                Assert.Equal(PickerChrome(1, true, true) + PopupLayout.MaximumListHeight, layout.UsedHeight, 6);
                Assert.Equal(PopupLayout.MaximumScrollHeight,
                    PopupLayout.ScrollHeightLimit(Input(h, 640, false, false, LongMessage)), 6);
            }
        }
    }
}
