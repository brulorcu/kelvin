using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Kelvin.App.Controls;

/// <summary>
/// HUD ring gauge: a #1E293B track with an arc from 12 o'clock clockwise for <see cref="Value"/>/<see cref="Maximum"/>,
/// <see cref="Text"/> large in the middle, <see cref="SubText"/> under it and <see cref="Caption"/> below the ring.
/// The ring glows in the arc colour and the arc eases to new values, unless Windows animations are off.
/// </summary>
public sealed class RingGauge : FrameworkElement
{
    private const double Diameter = 160;
    private const double RingWidth = 11;
    private static readonly Duration Transition = new(TimeSpan.FromMilliseconds(250));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RingGauge), new PropertyMetadata(0.0, OnArcChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(RingGauge), new PropertyMetadata(100.0, OnArcChanged));

    public static readonly DependencyProperty ArcBrushProperty = DependencyProperty.Register(
        nameof(ArcBrush), typeof(Brush), typeof(RingGauge),
        new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)), OnArcBrushChanged));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(RingGauge), new PropertyMetadata("", OnTextChanged));

    public static readonly DependencyProperty SubTextProperty = DependencyProperty.Register(
        nameof(SubText), typeof(string), typeof(RingGauge), new PropertyMetadata("", OnTextChanged));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(RingGauge), new PropertyMetadata("", OnTextChanged));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush ArcBrush { get => (Brush)GetValue(ArcBrushProperty); set => SetValue(ArcBrushProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string SubText { get => (string)GetValue(SubTextProperty); set => SetValue(SubTextProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

    private readonly StackPanel _root;
    private readonly Ring _ring;
    private readonly TextBlock _text, _subText, _caption;

    public RingGauge()
    {
        _ring = new Ring { Width = Diameter, Height = Diameter, Stroke = ArcBrush };
        _text = NewText("HudFontHeading", 40, "HudTextBrush");
        _text.FontWeight = FontWeights.Bold;
        _text.LineHeight = 40; // tight like the mockup, so the sub-text stays inside the ring
        _text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        _subText = NewText("HudFontMono", 10, "HudSecondaryBrush");
        _subText.Margin = new Thickness(0, 4, 0, 0);
        _caption = NewText("HudFontMono", 10, "HudMutedBrush");
        _caption.Margin = new Thickness(0, 4, 0, 0);

        var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        center.Children.Add(_text);
        center.Children.Add(_subText);
        var face = new Grid { Width = Diameter, Height = Diameter, HorizontalAlignment = HorizontalAlignment.Center };
        face.Children.Add(_ring);
        face.Children.Add(center);

        _root = new StackPanel();
        _root.Children.Add(face);
        _root.Children.Add(_caption);
        AddVisualChild(_root);

        UpdateTexts();
        UpdateGlow();
    }

    private static TextBlock NewText(string fontKey, double size, string brushKey)
    {
        var text = new TextBlock { FontSize = size, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center };
        text.SetResourceReference(TextBlock.FontFamilyProperty, fontKey);
        text.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return text;
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => index == 0 ? _root : throw new ArgumentOutOfRangeException(nameof(index));

    protected override Size MeasureOverride(Size availableSize)
    {
        _root.Measure(availableSize);
        return _root.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _root.Arrange(new Rect(finalSize));
        return finalSize;
    }

    private static bool MotionOn => SystemParameters.ClientAreaAnimation;

    private static void OnArcChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var gauge = (RingGauge)d;
        double max = gauge.Maximum;
        double fraction = max > 0 && double.IsFinite(gauge.Value) ? Math.Clamp(gauge.Value / max, 0, 1) : 0;

        if (MotionOn && gauge.IsLoaded)
        {
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            gauge._ring.BeginAnimation(Ring.FractionProperty, new DoubleAnimation(fraction, Transition) { EasingFunction = ease });
        }
        else
        {
            gauge._ring.BeginAnimation(Ring.FractionProperty, null);
            gauge._ring.Fraction = fraction;
        }
        gauge.UpdateGlow(); // follows a change of the Windows animation setting at the next value
    }

    private static void OnArcBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var gauge = (RingGauge)d;
        gauge._ring.Stroke = (Brush)e.NewValue;
        gauge.UpdateGlow();
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((RingGauge)d).UpdateTexts();

    private void UpdateTexts()
    {
        _text.Text = Text;
        _subText.Text = SubText;
        _subText.Visibility = string.IsNullOrEmpty(SubText) ? Visibility.Collapsed : Visibility.Visible;
        _caption.Text = Caption;
        _caption.Visibility = string.IsNullOrEmpty(Caption) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateGlow()
    {
        if (!MotionOn)
        {
            _ring.Effect = null;
            return;
        }
        var color = ArcBrush is SolidColorBrush solid ? solid.Color : Color.FromRgb(0x3B, 0x82, 0xF6);
        if (_ring.Effect is DropShadowEffect glow && glow.Color == color) return;
        _ring.Effect = new DropShadowEffect { Color = color, BlurRadius = 26, ShadowDepth = 0, Opacity = 0.25 };
    }

    /// <summary>The track, the arc and the inner rim; the glow is this element's effect.</summary>
    private sealed class Ring : FrameworkElement
    {
        private static readonly Brush Track = Frozen(Color.FromRgb(0x1E, 0x29, 0x3B));
        private static readonly Brush Face = Frozen(Color.FromRgb(0x0B, 0x0B, 0x10));

        public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
            nameof(Fraction), typeof(double), typeof(Ring),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
            nameof(Stroke), typeof(Brush), typeof(Ring),
            new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 2 * RingWidth) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            double radius = (size - RingWidth) / 2;

            // Opaque face inside the ring (the grid does not show through), framed by a thin rim.
            dc.DrawEllipse(Face, new Pen(Track, 1), center, radius - RingWidth / 2 - 0.5, radius - RingWidth / 2 - 0.5);
            dc.DrawEllipse(null, new Pen(Track, RingWidth), center, radius, radius);

            double fraction = Math.Clamp(Fraction, 0, 1);
            if (fraction <= 0) return;
            var pen = new Pen(Stroke, RingWidth) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            if (fraction >= 0.9999)
            {
                dc.DrawEllipse(null, pen, center, radius, radius);
                return;
            }

            double angle = fraction * 2 * Math.PI; // clockwise from 12 o'clock
            var start = new Point(center.X, center.Y - radius);
            var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(start, false, false);
                ctx.ArcTo(end, new Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
            }
            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);
        }
    }
}
