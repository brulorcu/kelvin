using System.Windows;
using System.Windows.Media;

namespace Kelvin.App.Controls;

/// <summary>Minimal line chart: a polyline of <see cref="Values"/> scaled to their own min/max.</summary>
public sealed class Sparkline : FrameworkElement
{
    private const double Inset = 2;

    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var values = Values;
        if (values == null || values.Count < 2) return;
        double width = ActualWidth - 2 * Inset, height = ActualHeight - 2 * Inset;
        if (width <= 0 || height <= 0) return;

        double min = values.Min(), max = values.Max(), range = max - min;
        Point At(int i)
        {
            double x = Inset + width * i / (values.Count - 1);
            double y = range > 0 ? Inset + height * (1 - (values[i] - min) / range) : Inset + height / 2;
            return new Point(x, y);
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(At(0), false, false);
            for (int i = 1; i < values.Count; i++) ctx.LineTo(At(i), true, true);
        }
        geometry.Freeze();

        var pen = new Pen(Stroke, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, pen, geometry);
    }
}
