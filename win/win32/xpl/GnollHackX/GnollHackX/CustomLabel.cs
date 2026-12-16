using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Collections.Concurrent;
using System.Threading;


#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using SkiaSharp.Views.Maui.Handlers;

namespace GnollHackM
#else
using SkiaSharp.Views.Forms;
using Xamarin.Essentials;
using Xamarin.Forms;

namespace GnollHackX
#endif
{
    public enum CustomLabelFonts
    {
        Diablo,
        Immortal,
        Endor,
        Xizor,
        Underwood,
        DejaVuSansMono,
        DejaVuSansMonoBold,
        LatoRegular,
        LatoBold,
        ARChristy
    }

    public struct TextAreaSize
    {
        public float Width;
        public float Height;
        private List<float> _rowWidths;
        public TextAreaSize(float width, float height, List<float> rowWidths)
        {
            Width = width;
            Height = height;
            _rowWidths = rowWidths;
        }

        public float GetRowWidth(int rowidx)
        {
            if (_rowWidths == null || rowidx < 0 || rowidx >= _rowWidths.Count)
                return Width;
            return _rowWidths[rowidx];
        }
    }
    public class CustomLabel : SKCanvasView
    {
#pragma warning disable 67
        public event EventHandler<GHMouseWheelEventArgs> MouseWheel;
#pragma warning restore 67

        public CustomLabel() : base()
        {
            PaintSurface += Base_PaintSurface;
            Touch += Base_Touch;
            MouseWheel += Base_MouseWheel;
            //SizeChanged += Base_SizeChanged;
        }

        public static readonly BindableProperty TextProperty = BindableProperty.Create(
            "Text", typeof(string), typeof(CustomLabel), "");

        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); SplitRows(); UpdateLabel(); UpdateRolledDown(); IsFirst = true; }
        }

        public static readonly BindableProperty FontFamilyProperty = BindableProperty.Create(
            "FontFamily", typeof(string), typeof(CustomLabel), "Diablo");

        public string FontFamily
        {
            get { return (string)GetValue(FontFamilyProperty); }
            set { SetValue(FontFamilyProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty FontAttributesProperty = BindableProperty.Create(
            "FontAttributes", typeof(FontAttributes), typeof(CustomLabel), FontAttributes.None);

        public FontAttributes FontAttributes
        {
            get { return (FontAttributes)GetValue(FontAttributesProperty); }
            set { SetValue(FontAttributesProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty FontSizeProperty = BindableProperty.Create(
            "FontSize", typeof(double), typeof(CustomLabel), 12.0);

        public double FontSize
        {
            get { return (double)GetValue(FontSizeProperty); }
            set { SetValue(FontSizeProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty OutlineWidthProperty = BindableProperty.Create(
            "OutlineWidth", typeof(double), typeof(CustomLabel), 0.0);

        public double OutlineWidth
        {
            get { return (double)GetValue(OutlineWidthProperty); }
            set { SetValue(OutlineWidthProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty TextColorProperty = BindableProperty.Create(
            "TextColor", typeof(Color), typeof(CustomLabel), GHColors.White);

        public Color TextColor
        {
            get { return (Color)GetValue(TextColorProperty); }
            set { SetValue(TextColorProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty OutlineColorProperty = BindableProperty.Create(
            "OutlineColor", typeof(Color), typeof(CustomLabel), GHColors.Black);

        public Color OutlineColor
        {
            get { return (Color)GetValue(OutlineColorProperty); }
            set { SetValue(OutlineColorProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty HorizontalTextAlignmentProperty = BindableProperty.Create(
            "HorizontalTextAlignment", typeof(TextAlignment), typeof(CustomLabel), TextAlignment.Start);

        public TextAlignment HorizontalTextAlignment
        {
            get { return (TextAlignment)GetValue(HorizontalTextAlignmentProperty); }
            set { SetValue(HorizontalTextAlignmentProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty VerticalTextAlignmentProperty = BindableProperty.Create(
            "VerticalTextAlignment", typeof(TextAlignment), typeof(CustomLabel), TextAlignment.Center);

        public TextAlignment VerticalTextAlignment
        {
            get { return (TextAlignment)GetValue(VerticalTextAlignmentProperty); }
            set { SetValue(VerticalTextAlignmentProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty UseSpecialSymbolsProperty = BindableProperty.Create(
            "UseSpecialSymbols", typeof(bool), typeof(CustomLabel), false);

        public bool UseSpecialSymbols
        {
            get { return (bool)GetValue(UseSpecialSymbolsProperty); }
            set { SetValue(UseSpecialSymbolsProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty IsScrollableProperty = BindableProperty.Create(
            "IsScrollable", typeof(bool), typeof(CustomLabel), false);

        public bool IsScrollable
        {
            get { return (bool)GetValue(IsScrollableProperty); }
            set { UpdateScrollable(value, value && !IsScrollable); SetValue(IsScrollableProperty, value); UpdateRolledDown(); }
        }

        public static readonly BindableProperty InitiallyRolledDownProperty = BindableProperty.Create(
            "InitiallyRolledDown", typeof(bool), typeof(CustomLabel), false);

        public bool InitiallyRolledDown
        {
            get { return (bool)GetValue(InitiallyRolledDownProperty); }
            set { SetValue(InitiallyRolledDownProperty, value); UpdateRolledDown(); }
        }

        public static readonly BindableProperty WordWrapSeparatorProperty = BindableProperty.Create(
            "WordWrapSeparator", typeof(char), typeof(CustomLabel), ' ');

        public char WordWrapSeparator
        {
            get { return (char)GetValue(WordWrapSeparatorProperty); }
            set { SetValue(WordWrapSeparatorProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty DisplayWrapSeparatorProperty = BindableProperty.Create(
            "DisplayWrapSeparatorSymbols", typeof(bool), typeof(CustomLabel), true);

        public bool DisplayWrapSeparator
        {
            get { return (bool)GetValue(DisplayWrapSeparatorProperty); }
            set { SetValue(DisplayWrapSeparatorProperty, value); UpdateLabel(); }
        }

        public static readonly BindableProperty GeneralAnimationCounterProperty = BindableProperty.Create(
            "GeneralAnimationCounter", typeof(long), typeof(CustomLabel), 0L);

        public long GeneralAnimationCounter
        {
            get { return (long)GetValue(GeneralAnimationCounterProperty); }
            set { SetValue(GeneralAnimationCounterProperty, value); UpdateLabelScroll(); }
        }


        private List<string> _textRows = null;
        private List<string> TextRows
        {
            get 
            { 
                var res = Interlocked.CompareExchange(ref _textRows, null, null);
                return res == null ? new List<string> { "" } : res; 
            }
            set
            {
                Interlocked.Exchange(ref _textRows, value);
            }
        }

        private void SplitRows()
        {
            using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
            {
                float scale = GHApp.DisplayDensity;
                textPaint.TextSize = (float)FontSize * scale;
                textPaint.Typeface = GetFontTypeface();
                //lock (_textRowLock)
                {
                    string text = Text;
                    if (text != null)
                        TextRows = SplitTextWithConstraint(text.Replace("\r", ""), (float)Width * scale, textPaint);
                    else
                        TextRows = null;
                }
            }
        }

        private void UpdateLabel()
        {
            InvalidateSurface();
            InvalidateMeasure();
        }

        //private readonly object _initialYPosLock = new object();
        private int _calculateInitialYPos = 0;
        public bool CalculateInitialYPos { get { return Interlocked.CompareExchange(ref _calculateInitialYPos, 0, 0) != 0; } set { Interlocked.Exchange(ref _calculateInitialYPos, value ? 1 : 0); } }

        private void UpdateRolledDown(bool invalidateSurface = true)
        {
            lock (_textScrollLock)
            {
                _textScrollSpeed = 0;
                _textScrollSpeedRecordOn = false;
                _textScrollSpeedRecords.Clear();
                _textScrollOffset = 0;
                InterlockedTextScrollOffset = _textScrollOffset;
            }
            if (InitiallyRolledDown)
                CalculateInitialYPos = true;
            if (invalidateSurface)
                InvalidateSurface();
        }

        private void UpdateScrollable(bool newval, bool updaterows)
        {
            EnableTouchEvents = newval;
            if (updaterows)
            {
                IsFirst = true;
                if(IsVisible)
                    InvalidateSurface();
            }
        }

        float CalculateTextPartWidth(ReadOnlySpan<char> textPart, GHSkiaFontPaint textPaint)
        {
            if(textPart.IsEmpty)
                return 0;

            SKImage symbolbitmap;
            SKRect source_rect = new SKRect();
            if (UseSpecialSymbols && (symbolbitmap = GHApp.GetSpecialSymbol(textPart, out source_rect)) != null)
            {
                float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                float bmpmargin = bmpheight / 8;
                return bmpwidth + bmpmargin;
            }
            else
            {
                float width = textPaint.MeasureText(textPart);
                return width;
            }
        }

        private StringBuilder _currentRowBuilder = new StringBuilder(24);
        //private StringBuilder _rowBuilder = new StringBuilder(24);
        public List<string> SplitTextWithConstraint(string text, float widthConstraint, GHSkiaFontPaint textPaint)
        {
            if (text == null)
                return null;

            char separator = WordWrapSeparator;
            bool displayseparator = DisplayWrapSeparator;
            List<string> result = new List<string>();
            int wordstartidx = 0;
            float totalWidth = 0;
            string separatorstr = separator.ToString();
            float separatorwidth = textPaint.MeasureText(separatorstr);
            float width = 0;
            ReadOnlySpan<char> word;
            string ending = displayseparator && separator != ' ' ? separator.ToString() : "";
            float ending_width = ending != "" ? textPaint.MeasureText(ending) : 0;
            //string currentrowstr = "";
            _currentRowBuilder.Clear();

            for (int i = 0; i < text.Length; i++)
            {
                if (i  < wordstartidx)
                    continue;

                char c = text[i];
                if(c == separator || c == '\n')
                {
                    word = text.AsSpan(wordstartidx, i - wordstartidx);
                    width = CalculateTextPartWidth(word, textPaint);
                    if (width + (c == '\n' ? 0 : ending_width) + totalWidth > widthConstraint && _currentRowBuilder.Length > 0)
                    {
                        //string row = currentrowstr;
                        result.Add(_currentRowBuilder.ToString());
                        totalWidth = 0;
                        _currentRowBuilder.Clear();
                        //currentrowstr = "";
                    }

                    //Clear out separators and spaces from the start of the row with automatic word wrap
                    if (_currentRowBuilder.Length == 0)
                    {
                        int startIdx = 0;
                        while (startIdx < word.Length && (word[startIdx] == ' ' || word[startIdx] == separator))
                            startIdx++;

                        word = word.Slice(startIdx);
                        width = CalculateTextPartWidth(word, textPaint);
                    }

                    //currentrowstr += word;
#if GNH_MAUI
                    _currentRowBuilder.Append(word);
#else
                    for (int charIdx = 0; charIdx < word.Length; charIdx++)
                        _currentRowBuilder.Append(word[charIdx]);
#endif
                    totalWidth += width;
                    if(displayseparator && c == separator)
                    {
                        //currentrowstr += separator.ToString();
                        _currentRowBuilder.Append(separator);
                        totalWidth += separatorwidth;
                    }
                    if (c == '\n' || i == text.Length - 1)
                    {
                        //string row = currentrowstr;
                        result.Add(_currentRowBuilder.ToString());
                        totalWidth = 0;
                        //currentrowstr = "";
                        _currentRowBuilder.Clear();
                    }
                    wordstartidx = i + 1;
                }
                else
                {
                    if (i == text.Length - 1)
                    {
                        //string row;
                        word = text.AsSpan(wordstartidx, i - wordstartidx + 1);
                        width = CalculateTextPartWidth(word, textPaint);
                        if (width + totalWidth > widthConstraint && _currentRowBuilder.Length > 0)
                        {
                            //_rowBuilder.Clear();
                            //_rowBuilder.Append(_currentRowBuilder);
                            //row = currentrowstr;
                            //result.Add(_rowBuilder.ToString());
                            result.Add(_currentRowBuilder.ToString());
                            totalWidth = 0;
                            //currentrowstr = "";
                            _currentRowBuilder.Clear();
                        }
                        //Clear out separators and spaces from the start of the row with automatic word wrap
                        if (_currentRowBuilder.Length == 0)
                        {
                            int startIdx = 0;
                            while (startIdx < word.Length && (word[startIdx] == ' ' || word[startIdx] == separator))
                                startIdx++;

                            word = word.Slice(startIdx);
                            //width = CalculateTextPartWidth(word, textPaint);
                        }
                        //row = currentrowstr + word;
                        //_rowBuilder.Clear();
                        //_rowBuilder.Append(_currentRowBuilder);
                        //_rowBuilder.Append(word);
                        //result.Add(_rowBuilder.ToString());
#if GNH_MAUI
                        _currentRowBuilder.Append(word);
#else
                        for(int charIdx = 0; charIdx < word.Length; charIdx++)
                            _currentRowBuilder.Append(word[charIdx]);
#endif
                        result.Add(_currentRowBuilder.ToString());
                        totalWidth = 0;
                        //currentrowstr = "";
                        _currentRowBuilder.Clear();
                    }
                }
            }
            return result;
        }

        private TextAreaSize CalculateTextAreaSize(float widthConstraint)
        {
            if (Text == null)
                return new TextAreaSize(0, 0, new List<float>());

            float longestwidth = 0;
            float totalheight = 0;
            List<float> rowWidths = new List<float>();
            using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
            {
                float scale = GHApp.DisplayDensity;
                textPaint.TextSize = (float)FontSize * scale;
                textPaint.Typeface = GetFontTypeface();
                if (OutlineWidth > 0)
                {
                    textPaint.Style = SKPaintStyle.Stroke;
                    textPaint.StrokeWidth = (float)OutlineWidth * scale;
                }
                List<string> textRows = SplitTextWithConstraint(Text, widthConstraint, textPaint);
                for (int i = 0, n = textRows.Count; i < n; i++)
                {
                    string textRow = textRows[i];
                    totalheight += textPaint.FontSpacing;
                    string[] textParts;
                    if (UseSpecialSymbols)
                    {
                        textParts = textRow.Split(' ');
                    }
                    else
                    {
                        textParts = new string[1] { textRow };
                    }
                    int cnt = 0;
                    float totalwidth = 0;
                    for (int j = 0, m = textParts.Length; j < m; j++)
                    {
                        string textPart = textParts[j];
                        SKImage symbolbitmap;
                        SKRect source_rect = new SKRect();
                        if (UseSpecialSymbols && (symbolbitmap = GHApp.GetSpecialSymbol(textPart, out source_rect)) != null)
                        {
                            float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                            float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                            float bmpmargin = bmpheight / 8;
                            totalwidth += bmpwidth + bmpmargin;
                        }
                        else
                        {
                            string measuredString = cnt == textParts.Length - 1 ? textPart : textPart + " ";
                            float width = textPaint.MeasureText(measuredString);
                            totalwidth += width;
                        }
                        cnt++;
                    }
                    rowWidths.Add(totalwidth);
                    if (totalwidth > longestwidth)
                        longestwidth = totalwidth;
                }
                return new TextAreaSize(longestwidth, totalheight, rowWidths);
            }
        }

        private Size CalculateLabelSize(double widthConstraint, double heightConstraint)
        {
            double usedMaximumValue = 1000000.0;
            double adjWidthConstraint = double.IsInfinity(widthConstraint) ?
               usedMaximumValue : widthConstraint;
            double adjHeightConstraint = double.IsInfinity(heightConstraint) ?
               usedMaximumValue : heightConstraint;

            double wr = 0, hr = 0;
            if (WidthRequest > 0 && HeightRequest > 0)
            {
                wr = Math.Min(adjWidthConstraint, WidthRequest);
                hr = Math.Min(adjHeightConstraint, HeightRequest);
            }
            else
            {
                float scale = GHApp.DisplayDensity;
                float scaledwidthconstraint = scale * (float)(WidthRequest > 0 ? Math.Min(adjWidthConstraint, WidthRequest) : adjWidthConstraint);

                TextAreaSize textAreaSize = CalculateTextAreaSize(scaledwidthconstraint);
                if (WidthRequest > 0)
                    wr = Math.Min(adjWidthConstraint, WidthRequest);
                else
                    wr = Math.Min(adjWidthConstraint, (double)(textAreaSize.Width / scale));

                if (HeightRequest > 0)
                    hr = HeightRequest; // Math.Min(adjHeightConstraint, HeightRequest);
                else
                    hr = (double)(textAreaSize.Height / scale); // Math.Min(adjHeightConstraint, (double)(textAreaSize.Height / scale));
            }
            return new Size(wr, hr);
        }

        Dictionary<string, CustomLabelFonts> _fontDictionary = new Dictionary<string, CustomLabelFonts>
        {
            {"Diablo", CustomLabelFonts.Diablo },
            {"Immortal", CustomLabelFonts.Immortal },
            {"Endor", CustomLabelFonts.Endor },
            {"Xizor", CustomLabelFonts.Xizor },
            {"Underwood", CustomLabelFonts.Underwood },
            {"DejaVuSansMono", CustomLabelFonts.DejaVuSansMono },
            {"DejaVuSansMonoBold", CustomLabelFonts.DejaVuSansMonoBold },
            {"LatoRegular", CustomLabelFonts.LatoRegular },
            {"LatoBold", CustomLabelFonts.LatoBold },
            {"ARChristy", CustomLabelFonts.ARChristy },
        };

        private SKTypeface GetFontTypeface()
        {
            SKTypeface tf = GHApp.DiabloTypeface;
            CustomLabelFonts clf;
            bool success = _fontDictionary.TryGetValue(FontFamily, out clf);
            if (!success)
                clf = CustomLabelFonts.Diablo;

            switch (clf)
            {
                default:
                case CustomLabelFonts.Diablo:
                    tf = GHApp.DiabloTypeface;
                    break;
                case CustomLabelFonts.Immortal:
                    tf = GHApp.ImmortalTypeface;
                    break;
                case CustomLabelFonts.Endor:
                    tf = GHApp.EndorTypeface;
                    break;
                case CustomLabelFonts.Xizor:
                    tf = GHApp.XizorTypeface;
                    break;
                case CustomLabelFonts.Underwood:
                    tf = GHApp.UnderwoodTypeface;
                    break;
                case CustomLabelFonts.DejaVuSansMono:
                    tf = FontAttributes == FontAttributes.Bold ? GHApp.DejaVuSansMonoBoldTypeface : GHApp.DejaVuSansMonoTypeface;
                    break;
                case CustomLabelFonts.DejaVuSansMonoBold:
                    tf = GHApp.DejaVuSansMonoBoldTypeface;
                    break;
                case CustomLabelFonts.LatoRegular:
                    tf = FontAttributes == FontAttributes.Bold ? GHApp.LatoBold : GHApp.LatoRegular;
                    break;
                case CustomLabelFonts.LatoBold:
                    tf = GHApp.LatoBold;
                    break;
                case CustomLabelFonts.ARChristy:
                    tf = GHApp.ARChristyTypeface;
                    break;
            }
            return tf;
        }

        private float _savedCanvasWidth = 0.0f;
        private float _interlockedCanvasHeight = 0.0f;
        private float InterlockedCanvasHeight { get { return Interlocked.CompareExchange(ref _interlockedCanvasHeight, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedCanvasHeight, value); } }

        private readonly object _textAreaSizeLock = new object();
        private TextAreaSize _textAreaSize;
        private TextAreaSize TextAreaSize { get { lock (_textAreaSizeLock) { return _textAreaSize; } } set { lock (_textAreaSizeLock) { _textAreaSize = value; } } }

        private void Base_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = info.Width; // this.CanvasSize.Width;
            float canvasheight = info.Height; // this.CanvasSize.Height;
            float scale = GHApp.DisplayDensity;
            float scale2 = this.Width == 0 || canvaswidth == 0f ? 1.0f : canvaswidth / (float)this.Width;
            if (canvaswidth == 0f)
                canvaswidth = 1f;
            if (canvasheight == 0f)
                canvasheight = 1f;

            if (Interlocked.Exchange(ref _interlockedCanvasHeight, canvasheight) != canvasheight)
            {
                IsFirst = true;
                UpdateRolledDown(false);
            }
            else if (_savedCanvasWidth != canvaswidth)
            {
                IsFirst = true;
                _savedCanvasWidth = canvaswidth;
            }

            canvas.Clear();
            bool isFirst = IsFirst;
            //bool touchMoved = TouchMoved;
            //lock (_isFirstLock)
            {
                TextAreaSize textAreaSize;
                if (isFirst)
                    TextAreaSize = CalculateTextAreaSize((float)Width * scale);

                textAreaSize = TextAreaSize;

                using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
                {
#if !GNH_MAUI
                    SKFilterQuality oldFilterQuality = textPaint.Paint.FilterQuality;
#endif
                    float x = 0, y = 0;
                    textPaint.Typeface = GetFontTypeface();
                    textPaint.TextSize = (float)FontSize * scale;
                    if (isFirst)
                        SplitRows();
                    
                    List<string> textRows = TextRows;
                    float fontSpacing = textPaint.FontSpacing;
                    int noOfRows = textRows.Count;

                    switch (VerticalTextAlignment)
                    {
                        case TextAlignment.Start:
                            y = 0;
                            break;
                        default:
                        case TextAlignment.Center:
                            y = (canvasheight - fontSpacing * noOfRows) / 2;
                            break;
                        case TextAlignment.End:
                            y = canvasheight - fontSpacing * noOfRows;
                            break;
                    }

                    float usedTextOffset = 0;
                    if (Interlocked.CompareExchange(ref _calculateInitialYPos, 0, 1) == 1) /* Changes the value to 0 if it is originally 1 */
                    {
                        //CalculateInitialYPos = false;
                        float textHeight = noOfRows * fontSpacing;
                        float bottomScrollLimit = Math.Min(0, canvasheight - textHeight);
                        InterlockedTextScrollOffset = bottomScrollLimit;
                        usedTextOffset = bottomScrollLimit;
                        lock (_textScrollLock)
                        {
                            _textScrollOffset = bottomScrollLimit;
                        }
                    }
                    else
                    {
                        usedTextOffset = InterlockedTextScrollOffset;
                    }

                    y += usedTextOffset;

                    float generalpadding = (fontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                    int linesOutOfSightAboove = y < 0 && fontSpacing > 0 ? (int)(-y / fontSpacing) : 0;
                    y += linesOutOfSightAboove * fontSpacing;

                    //textPaint.TextAlign = SKTextAlign.Left;
                    for (int i = linesOutOfSightAboove; i < noOfRows; i++)
                    {
                        string textRow = textRows[i];
                        y += generalpadding;
                        y += -textPaint.FontMetrics.Ascent;

                        if (y + textPaint.FontMetrics.Descent < 0)
                        {
                            /* Nothing, just calculate the height; should not happen if linesOutOfSightAboove is calculated correctly */
                        }
                        else if (y + textPaint.FontMetrics.Ascent >= canvasheight)
                        {
                            break; /* No more to draw; and text total height is here just noOfRows * fontSpacing, since all rows are the same height */
                        }
                        else
                        {
                            //string[] textParts = textRow.Split(' ');
                            float textWidth = textAreaSize.GetRowWidth(i);
                            switch (HorizontalTextAlignment)
                            {
                                default:
                                case TextAlignment.Start:
                                    x = 0;
                                    break;
                                case TextAlignment.Center:
                                    x = canvaswidth / 2 - textWidth / 2;
                                    break;
                                case TextAlignment.End:
                                    x = canvaswidth - textWidth;
                                    break;
                            }

                            int cnt = 0;
                            //for (int j = 0, m = textParts.Length; j < m; j++)
                            int idx, startIdx = 0, len = textRow.Length;
                            do
                            {
                                idx = textRow.IndexOf(' ', startIdx);
                                ReadOnlySpan<char> textPart = idx < 0 ? textRow.AsSpan(startIdx) : textRow.AsSpan(startIdx, idx + 1 - startIdx);

                                startIdx = idx < 0 || idx == len - 1 ? -1 : idx + 1;

                                SKImage symbolbitmap;
                                SKRect source_rect = new SKRect();
                                if (UseSpecialSymbols && (symbolbitmap = GHApp.GetSpecialSymbol(textPart, out source_rect)) != null)
                                {
                                    float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                                    float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                                    float bmpmargin = bmpheight / 8;

                                    float bmpx = x;
                                    float bmpy = y + textPaint.FontMetrics.Ascent;
                                    SKRect bmptargetrect = new SKRect(bmpx, bmpy, bmpx + bmpwidth, bmpy + bmpheight);
#if !GNH_MAUI
                                    textPaint.Paint.FilterQuality = SKFilterQuality.High;
#endif
                                    canvas.DrawImage(symbolbitmap, source_rect, bmptargetrect,
#if GNH_MAUI
                                        new SKSamplingOptions(SKFilterMode.Linear));
#else
                                        textPaint.Paint);
                                    textPaint.Paint.FilterQuality = oldFilterQuality;
#endif
                                    x += bmpwidth + bmpmargin;
                                }
                                else
                                {
                                    //string printedString = cnt == textParts.Length - 1 ? textPart : textPart + " ";
                                    //ReadOnlySpan<char> printedString = textPart;
                                    if (OutlineWidth > 0)
                                    {
                                        textPaint.Style = SKPaintStyle.Stroke;
                                        textPaint.StrokeWidth = (float)OutlineWidth * scale;
#if GNH_MAUI
                                        SKColor outlinecolor = new SKColor((byte)(255 * OutlineColor.Red), (byte)(255 * OutlineColor.Green), (byte)(255 * OutlineColor.Blue), (byte)(255 * OutlineColor.Alpha));
#else
                                        SKColor outlinecolor = new SKColor((byte)(255 * OutlineColor.R), (byte)(255 * OutlineColor.G), (byte)(255 * OutlineColor.B), (byte)(255 * OutlineColor.A));
#endif
                                        textPaint.Color = outlinecolor;
                                        //canvas.DrawText(printedString, x, y, textPaint);
                                        //textPaint.DrawTextOnCanvas(canvas, printedString, x, y, SKTextAlign.Left);
                                        textPaint.DrawTextOnCanvas(canvas, textPart, x, y, SKTextAlign.Left);
                                    }

                                    textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI
                                    SKColor fillcolor = new SKColor((byte)(255 * TextColor.Red), (byte)(255 * TextColor.Green), (byte)(255 * TextColor.Blue), (byte)(255 * TextColor.Alpha));
#else
                                    SKColor fillcolor = new SKColor((byte)(255 * TextColor.R), (byte)(255 * TextColor.G), (byte)(255 * TextColor.B), (byte)(255 * TextColor.A));
#endif
                                    textPaint.Color = fillcolor;
                                    //canvas.DrawText(printedString, x, y, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, textPart, x, y, SKTextAlign.Left);
                                    x += textPaint.MeasureText(textPart);
                                }
                                cnt++;
                            } while (startIdx >= 0);
                        }
                        y += textPaint.FontMetrics.Descent;
                        y += generalpadding;
                    }
                    TextHeight = noOfRows * fontSpacing; // y - usedTextOffset;
                }
                IsFirst = false;
            }
        }


        public double MeasureWidth(string str)
        {
            float scale = GHApp.DisplayDensity;
            if (scale == 0)
                return 0;
            float skwidth = 0;
            using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
            {
                textPaint.Typeface = GetFontTypeface();
                textPaint.TextSize = (float)FontSize * scale;
                if(OutlineWidth > 0)
                {
                    textPaint.StrokeWidth = (float)OutlineWidth * scale;
                    textPaint.Style = SKPaintStyle.Stroke;
                }
                skwidth = textPaint.MeasureText(str);
            }
            return (double)skwidth / scale;
        }

        /* Requests the size of Text wrapped at maxWidth, with room for the outline and for layout rounding, which
           could otherwise wrap the text once more at the arranged width */
        public void SizeToText(double maxWidth)
        {
            float scale = GHApp.DisplayDensity;
            if (scale <= 0)
                return;
            TextAreaSize textAreaSize = CalculateTextAreaSize((float)maxWidth * scale);
            double slack = OutlineWidth + 2.0;
            WidthRequest = Math.Min(maxWidth, Math.Ceiling(textAreaSize.Width / scale) + slack);
            HeightRequest = Math.Ceiling(textAreaSize.Height / scale) + slack;
        }

        private ConcurrentDictionary<long, TouchEntry> TouchDictionary = new ConcurrentDictionary<long, TouchEntry>();

        private float _interlockedTextScrollOffset = 0;
        private float InterlockedTextScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedTextScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedTextScrollOffset, value); } }
        private readonly object _textScrollLock = new object();
        private float _textScrollOffset = 0;
        private float _textScrollSpeed = 0; /* pixels per second */
        private bool _textScrollSpeedRecordOn = false;
        private DateTime _textScrollSpeedStamp;
        List<TouchSpeedRecord> _textScrollSpeedRecords = new List<TouchSpeedRecord>();
        private uint _auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetGeneralAnimationInterval();

        private int _reduceAnimationsSet = 0;
        private int _reduceAnimationsOn = 0;
        private bool ReduceAnimationsSet { get { return Interlocked.CompareExchange(ref _reduceAnimationsSet, 0, 0) != 0; } set { Interlocked.Exchange(ref _reduceAnimationsSet, value ? 1 : 0); } }
        private bool ReduceAnimationsOn { get { return Interlocked.CompareExchange(ref _reduceAnimationsOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _reduceAnimationsOn, value ? 1 : 0); } }
#if GNH_MAUI
        IDispatcherTimer _timer = null;
#else
        private int _stopTimer = 0;
        private bool StopTimer { get { return Interlocked.CompareExchange(ref _stopTimer, 0, 0) != 0; } set { Interlocked.Exchange(ref _stopTimer, value ? 1 : 0); } }
#endif
        private int _textScrollSpeedOn = 0;
        private bool TextScrollSpeedOn 
        { 
            get 
            { 
                return Interlocked.CompareExchange(ref _textScrollSpeedOn, 0, 0) != 0; 
            } 
            set
            {
                Interlocked.Exchange(ref _textScrollSpeedOn, value ? 1 : 0);
                if(value)
                {
                    if (GHApp.IsAndroid && Interlocked.Exchange(ref _reduceAnimationsSet, 1) == 0)
                        ReduceAnimationsOn = GHApp.PlatformService?.IsRemoveAnimationsOn() ?? false;
                    if (GHApp.UsePlatformRenderLoop && ReduceAnimationsOn)
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
#if GNH_MAUI
                            if (_timer == null)
                            {
                                _timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                                if (_timer != null)
                                {
                                    _timer.Interval = TimeSpan.FromSeconds(1.0 / UIUtils.GetGeneralAnimationFrequency());
                                    _timer.IsRepeating = true;
                                    _timer.Tick += (s, e) => { UpdateLabelScroll(); };
                                    _timer.Start();
                                }
                            }
                            else
                            {
                                _timer.Start();
                            }
#else
                            StopTimer = false;
                            Device.StartTimer(TimeSpan.FromSeconds(1.0 / UIUtils.GetGeneralAnimationFrequency()), () =>
                            {
                                UpdateLabelScroll();
                                return !StopTimer;
                            });
#endif
                        });
                    }
                    else
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
                            Animation commandAnimation = new Animation(v => GeneralAnimationCounter = (long)v, 1, _auxAnimationLength);
                            commandAnimation.Commit(this, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime,
                                rate: UIUtils.GetGeneralAnimationInterval(), repeat: () => true);
                        });
                    }
                }
                else
                {
                    if (GHApp.IsAndroid && Interlocked.Exchange(ref _reduceAnimationsSet, 1) == 0)
                        ReduceAnimationsOn = GHApp.PlatformService?.IsRemoveAnimationsOn() ?? false;
                    if (GHApp.UsePlatformRenderLoop && ReduceAnimationsOn)
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
#if GNH_MAUI
                            if (_timer != null)
                                _timer.Stop();
#else
                            StopTimer = true;
#endif
                        });
                    }
                    else
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
                            if (this.AnimationIsRunning("GeneralAnimationCounter"))
                                this.AbortAnimation("GeneralAnimationCounter");
                        });
                    }
                }
            }
        }

        protected override void OnPropertyChanged(string propertyName = null)
        {
            base.OnPropertyChanged(propertyName);
            if (!IsVisible)
                return;
            if (propertyName == nameof(GeneralAnimationCounter))
                UpdateLabelScroll();
            else if (propertyName == nameof(IsVisible))
                UpdateRolledDown();
        }

        private DateTime _textScrollSpeedReleaseStamp;

        //private readonly object _textHeightLock = new object();
        private float _textHeight = 0;
        private float TextHeight { get { return Interlocked.CompareExchange(ref _textHeight, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _textHeight, value); } }
        //private readonly object _touchMovedLock = new object();
        private int _touchMoved = 0;
        private bool TouchMoved { get { return Interlocked.CompareExchange(ref _touchMoved, 0, 0) != 0; } set { Interlocked.Exchange(ref _touchMoved, value ? 1 : 0); } }
        private DateTime _savedTimeStamp;

        //private readonly object _isFirstLock = new object();
        private int _isFirst = 1;
        private bool IsFirst { get { return Interlocked.CompareExchange(ref _isFirst, 0, 0) != 0; } set { Interlocked.Exchange(ref _isFirst, value ? 1 : 0); } }

        private void Base_Touch(object sender, SKTouchEventArgs e)
        {
#if GNH_AVALONIA
            /* ACM delivers the mouse wheel as a touch action, in WinUI's MouseWheelDelta units */
            if (e != null && e.ActionType == SKTouchAction.WheelChanged)
            {
                MouseWheel?.Invoke(this, new GHMouseWheelEventArgs(e.WheelDelta));
                e.Handled = true;
                return;
            }
#endif
            float textHeight = TextHeight;
            float canvasheight = InterlockedCanvasHeight;
            if (canvasheight == 0f)
                canvasheight = 1f;
            float bottomScrollLimit = Math.Min(0, canvasheight - textHeight);
            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    break;
                case SKTouchAction.Pressed:
                    if (TouchDictionary.ContainsKey(e.Id))
                        TouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                    else
                        TouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                    if (TouchDictionary.Count > 1)
                        TouchMoved = true;

                    TextScrollSpeedOn = false;
                    _textScrollSpeed = 0;

                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    {
                        TouchEntry entry;
                        bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            SKPoint anchor = entry.Location;

                            float diffX = e.Location.X - anchor.X;
                            float diffY = e.Location.Y - anchor.Y;
                            float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                            if (TouchDictionary.Count == 1)
                            {
                                if ((dist > GHConstants.MoveDistanceThreshold ||
                                    (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond > GHConstants.MoveOrPressTimeThreshold
                                       ))
                                {
                                    if (diffX != 0 || diffY != 0)
                                    {
                                        lock (_textScrollLock)
                                        {
                                            float oldoffset = _textScrollOffset;
                                            //_textScrollOffset += diffY;
                                            //if (_textScrollOffset < -(textHeight - canvasheight))
                                            //{
                                            //    _textScrollOffset = -(textHeight - canvasheight);
                                            //}
                                            //if (_textScrollOffset > 0)
                                            //{
                                            //    _textScrollOffset = 0;
                                            //}

                                            DateTime now = DateTime.Now;
                                            /* Do not scroll within button press time threshold, unless large move */
                                            long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;

                                            //lock (_textScrollLock)
                                            {
                                                float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                                float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                                float adj_factor = 1.0f;
                                                if (_textScrollOffset > 0)
                                                    adj_factor = _textScrollOffset >= stretchLimit ? 0 : (1 - ((_textScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                                else if (_textScrollOffset < bottomScrollLimit)
                                                    adj_factor = _textScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_textScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));

                                                float adj_diffY = diffY * adj_factor;
                                                _textScrollOffset += adj_diffY;

                                                if (_textScrollOffset > stretchLimit)
                                                    _textScrollOffset = stretchLimit;
                                                else if (_textScrollOffset < bottomScrollLimit - stretchLimit)
                                                    _textScrollOffset = bottomScrollLimit - stretchLimit;
                                                else
                                                {
                                                    /* Calculate duration since last touch move */
                                                    float duration = 0;
                                                    if (!_textScrollSpeedRecordOn)
                                                    {
                                                        duration = (float)millisecs_elapsed / 1000f;
                                                        _textScrollSpeedRecordOn = true;
                                                    }
                                                    else
                                                    {
                                                        duration = ((float)(now.Ticks - _textScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                    }
                                                    _textScrollSpeedStamp = now;

                                                    /* Discard speed records to the opposite direction */
                                                    if (_textScrollSpeedRecords.Count > 0)
                                                    {
                                                        int prevsgn = Math.Sign(_textScrollSpeedRecords[0].Distance);
                                                        if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                            _textScrollSpeedRecords.Clear();
                                                    }

                                                    /* Add a new speed record */
                                                    _textScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                    /* Discard too old records */
                                                    while (_textScrollSpeedRecords.Count > 0)
                                                    {
                                                        long lastrecord_ms = (now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                        if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                            _textScrollSpeedRecords.RemoveAt(_textScrollSpeedRecords.Count - 1);
                                                        else
                                                            break;
                                                    }

                                                    /* Sum up the distances and durations of current records to get an average */
                                                    float totaldistance = 0;
                                                    float totalsecs = 0;
                                                    foreach (TouchSpeedRecord r in _textScrollSpeedRecords)
                                                    {
                                                        totaldistance += r.Distance;
                                                        totalsecs += r.Duration;
                                                    }
                                                    _textScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                    TextScrollSpeedOn = false;
                                                }
                                                InterlockedTextScrollOffset = _textScrollOffset;
                                            }
                                            TouchDictionary[e.Id].Location = e.Location;
                                            TouchMoved = true;
                                            _savedTimeStamp = DateTime.Now;

                                            if (_textScrollOffset != oldoffset)
                                                InvalidateSurface();
                                        }
                                        TouchDictionary[e.Id].Location = e.Location;
                                        TouchMoved = true;
                                    }
                                }

                            }
                            else if (TouchDictionary.Count == 2)
                            {
                                TouchDictionary[e.Id].Location = e.Location;
                                TouchMoved = true;
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Released:
                    {
                        TouchEntry entry;
                        bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                            if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !TouchMoved)
                            {
                                //Touching does not do anything currently
                            }
                        }

                        if (TouchDictionary.ContainsKey(e.Id))
                        {
                            TouchEntry removedEntry;
                            TouchDictionary.TryRemove(e.Id, out removedEntry);
                        }
                        else
                            TouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                        if (TouchDictionary.Count == 0)
                        {
                            lock (_textScrollLock)
                            {
                                long lastrecord_ms = 0;
                                if (_textScrollSpeedRecords.Count > 0)
                                {
                                    lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                }

                                if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                                {
                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                        || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                        _textScrollSpeed = 0;

                                    TextScrollSpeedOn = true;
                                    _textScrollSpeedReleaseStamp = DateTime.Now;
                                }
                                else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                {
                                    TextScrollSpeedOn = false;
                                    _textScrollSpeed = 0;
                                }
                                else if (Math.Abs(_textScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                {
                                    TextScrollSpeedOn = true;
                                    _textScrollSpeedReleaseStamp = DateTime.Now;
                                }
                                else
                                {
                                    TextScrollSpeedOn = false;
                                    _textScrollSpeed = 0;
                                }
                                _textScrollSpeedRecordOn = false;
                                _textScrollSpeedRecords.Clear();
                            }
                            TouchMoved = false;
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Cancelled:
                    if (TouchDictionary.ContainsKey(e.Id))
                    {
                        TouchEntry removedEntry;
                        TouchDictionary.TryRemove(e.Id, out removedEntry);
                    }
                    else
                        TouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                    lock (_textScrollLock)
                    {
                        if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                        {
                            long lastrecord_ms = 0;
                            if (_textScrollSpeedRecords.Count > 0)
                            {
                                lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                            }

                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                _textScrollSpeed = 0;

                            TextScrollSpeedOn = true;
                            _textScrollSpeedReleaseStamp = DateTime.Now;
                        }
                    }
                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    break;
                case SKTouchAction.WheelChanged:
                    break;
                default:
                    break;
            }
        }

        private void UpdateLabelScroll()
        {
            InvalidateSurface();
            lock (_textScrollLock)
            {
                float speed = _textScrollSpeed; /* pixels per second */
                float bottomScrollLimit = 0;
                float canvasheight = InterlockedCanvasHeight;
                if (canvasheight == 0.0f)
                    canvasheight = 1f;
                bottomScrollLimit = Math.Min(0, canvasheight - TextHeight);
                int sgn = Math.Sign(_textScrollSpeed);
                float delta = speed / UIUtils.GetGeneralAnimationFrequency(); /* pixels */
                _textScrollOffset += delta;
                if (_textScrollOffset < 0 && _textScrollOffset - delta > 0)
                {
                    _textScrollOffset = 0;
                    _textScrollSpeed = 0;
                    TextScrollSpeedOn = false;
                }
                else if (_textScrollOffset > bottomScrollLimit && _textScrollOffset - delta < bottomScrollLimit)
                {
                    _textScrollOffset = bottomScrollLimit;
                    _textScrollSpeed = 0;
                    TextScrollSpeedOn = false;
                }
                else if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                {
                    float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                    float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                    float deceleration_per_second = deceleration1 + deceleration2;
                    float distance_from_edge = _textScrollOffset > 0 ? _textScrollOffset : _textScrollOffset - bottomScrollLimit;
                    float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                    float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                    float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                    float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                    float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                    float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                    float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                    float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                    float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                        * (
                        Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                        + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                        + target_speed_at_edge
                        )
                        * canvasheight;
                    if (_textScrollOffset > 0 ? _textScrollSpeed <= 0 : _textScrollSpeed >= 0)
                    {
                        float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                        _textScrollSpeed += (-1.0f * deceleration3) * (float)UIUtils.GetGeneralAnimationInterval() / 1000;
                        if (target_factor < 1.0f)
                        {
                            _textScrollSpeed = _textScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                        }
                    }
                    else
                        _textScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * (float)UIUtils.GetGeneralAnimationInterval() / 1000;
                }
                else
                {
                    //if (_textScrollSpeedReleaseStamp != null)
                    {
                        long millisecs_elapsed = (DateTime.Now.Ticks - _textScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                        if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                        {
                            float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                            float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                            float deceleration_per_second = deceleration1 + deceleration2;
                            _textScrollSpeed += -1.0f * (float)sgn * ((deceleration_per_second * (float)UIUtils.GetGeneralAnimationInterval()) / 1000);
                            if (sgn == 0 || (sgn > 0 && _textScrollSpeed < 0) || (sgn < 0 && _textScrollSpeed > 0))
                                _textScrollSpeed = 0;
                        }
                    }
                }
                InterlockedTextScrollOffset = _textScrollOffset;
            }
        }

#if GNH_MAUI
        public Size CustomMeasureSize(double widthConstraint, double heightConstraint)
        {
            return CalculateLabelSize(widthConstraint, heightConstraint);
        }
#else
        protected override SizeRequest OnMeasure(double widthConstraint, double heightConstraint)
        {
            return new SizeRequest(CalculateLabelSize(widthConstraint, heightConstraint));
        }
#endif

        private double _currentWidth = 0;
        private double _currentHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentWidth || height != _currentHeight)
            {
                _currentWidth = width;
                _currentHeight = height;
                UpdateRolledDown();
                UpdateScrollable(IsScrollable, true);
            }
        }

        private void Base_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (IsScrollable && e.MouseWheelDelta != 0)
            {
                lock (_textScrollLock)
                {
                    float canvasheight = InterlockedCanvasHeight;
                    float bottomScrollLimit =  Math.Min(0, canvasheight - TextHeight);
                    _textScrollOffset += (canvasheight * e.MouseWheelDelta) / (10 * 120);
                    if (_textScrollOffset > 0)
                    {
                        _textScrollOffset = 0;
                        _textScrollSpeed = 0;
                        TextScrollSpeedOn = false;
                    }
                    else if (_textScrollOffset < bottomScrollLimit)
                    {
                        _textScrollOffset = bottomScrollLimit;
                        _textScrollSpeed = 0;
                        TextScrollSpeedOn = false;
                    }
                    InterlockedTextScrollOffset = _textScrollOffset;
                }
                InvalidateSurface();
            }
        }

        /* Scrolls a scrollable label by dips, positive toward the end of the text, clamped to the text as the
           mouse wheel clamps it; stops a fling or spring-back in progress. Returns true if the text moved. */
        public bool ScrollBy(float dips)
        {
            if (!IsScrollable || dips == 0f)
                return false;
            float canvasheight = InterlockedCanvasHeight;
            if (canvasheight <= 0f)
                return false;
            float pixelsPerDip = Height > 0 ? canvasheight / (float)Height : GHApp.DisplayDensity;
            bool moved;
            lock (_textScrollLock)
            {
                float bottomScrollLimit = Math.Min(0, canvasheight - TextHeight);
                float oldoffset = _textScrollOffset;
                _textScrollOffset -= dips * pixelsPerDip;
                if (_textScrollOffset > 0)
                    _textScrollOffset = 0;
                else if (_textScrollOffset < bottomScrollLimit)
                    _textScrollOffset = bottomScrollLimit;
                _textScrollSpeed = 0;
                if (TextScrollSpeedOn)
                    TextScrollSpeedOn = false;
                InterlockedTextScrollOffset = _textScrollOffset;
                moved = _textScrollOffset != oldoffset;
            }
            if (moved)
                InvalidateSurface();
            return moved;
        }

        /* Scrolls by most of the label's height; direction -1 toward the start, +1 toward the end */
        public bool ScrollPage(int direction)
        {
            if (direction == 0 || Height <= 0)
                return false;
            return ScrollBy((direction > 0 ? 1f : -1f) * (float)Height * PageScrollFraction);
        }

        private const float PageScrollFraction = 0.9f;

        /* Scrolls a scrollable label to the start (direction -1) or the end (+1) of the text; stops a fling or
           spring-back in progress. Returns true if the text moved. */
        public bool ScrollToEdge(int direction)
        {
            if (!IsScrollable || direction == 0)
                return false;
            float canvasheight = InterlockedCanvasHeight;
            if (canvasheight <= 0f)
                return false;
            bool moved;
            lock (_textScrollLock)
            {
                float bottomScrollLimit = Math.Min(0, canvasheight - TextHeight);
                float oldoffset = _textScrollOffset;
                _textScrollOffset = direction < 0 ? 0 : bottomScrollLimit;
                _textScrollSpeed = 0;
                if (TextScrollSpeedOn)
                    TextScrollSpeedOn = false;
                InterlockedTextScrollOffset = _textScrollOffset;
                moved = _textScrollOffset != oldoffset;
            }
            /* An explicit jump wins over the initial roll-down of the first paint */
            bool rollDownPending = CalculateInitialYPos;
            CalculateInitialYPos = false;
            if (moved || rollDownPending)
                InvalidateSurface();
            return moved;
        }

        //private void Base_SizeChanged(object sender, EventArgs e)
        //{
        //    if(_currentWidth > 0 && _currentHeight > 0)
        //        InvalidateSurface();
        //}

#if GNH_MAUI
        protected override void OnHandlerChanged()
        {
            base.OnHandlerChanged();
#if WINDOWS
            SkiaSharp.Views.Windows.SKXamlCanvas view = Handler?.PlatformView as SkiaSharp.Views.Windows.SKXamlCanvas;
            if(view != null)
                view.PointerWheelChanged += View_PointerWheelChanged;
#endif
        }

        protected override void OnHandlerChanging(HandlerChangingEventArgs args)
        {
            base.OnHandlerChanging(args);
#if WINDOWS
            SkiaSharp.Views.Windows.SKXamlCanvas view = args.OldHandler?.PlatformView as SkiaSharp.Views.Windows.SKXamlCanvas;
            if (view != null && args.NewHandler == null)
                view.PointerWheelChanged -= View_PointerWheelChanged;
#endif
        }

#if WINDOWS
        private void View_PointerWheelChanged(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (sender is Microsoft.UI.Xaml.UIElement)
            {
                var delta = e.GetCurrentPoint((Microsoft.UI.Xaml.UIElement)sender).Properties.MouseWheelDelta;
                if (delta != 0)
                {
                    MouseWheel?.Invoke(sender, new GHMouseWheelEventArgs(delta));
                }
            }
        }

#endif
#endif
    }

#if GNH_MAUI
#if GNH_AVALONIA
    internal class AutoSizeSKCanvasViewHandler : GnollHackM.GHAvaloniaCanvasViewHandler
    {
        public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
        {
            var custom = (this.VirtualView as CustomLabel).CustomMeasureSize(widthConstraint, heightConstraint);
            if (custom == Size.Zero)
                return base.GetDesiredSize(widthConstraint, heightConstraint);
            else
                return custom;
        }
    }
#else
    internal class AutoSizeSKCanvasViewHandler : SKCanvasViewHandler
    {
        public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
        {
            var custom = (this.VirtualView as CustomLabel).CustomMeasureSize(widthConstraint, heightConstraint);
#if WINDOWS
            /* WinUI measures a child only when its parent's measure pass calls Measure on it. A canvas left
               unmeasured stays flagged for measuring and ignores every later change to its requested size. */
            Size measured = base.GetDesiredSize(widthConstraint, heightConstraint);
            if (custom == Size.Zero)
                return measured;
            else
                return custom;
#else
            if (custom == Size.Zero)
                return base.GetDesiredSize(widthConstraint, heightConstraint);
            else
                return custom;
#endif
        }
#if WINDOWS

        // WORKAROUND(WA-SKIASHARP-0013): SKXamlCanvas takes the display scale only in its Loaded event
        protected override SkiaSharp.Views.Windows.SKXamlCanvas CreatePlatformView()
        {
            return new GHSKXamlCanvas();
        }
#endif
    }
#endif
#endif
}
