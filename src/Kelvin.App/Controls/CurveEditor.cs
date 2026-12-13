using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Kelvin.App.Localization;
using Kelvin.Core.Display;
using Kelvin.Core.Fans;

namespace Kelvin.App.Controls;

/// <summary>
/// Draggable fan-curve editor in the HUD look: X = temperature (20–100 °C), Y = fan percent (0–100), square handles.
/// Drag a point to move it, double-click empty space to add one, right-click a point to remove it.
/// While dragging only the local copy changes; <see cref="CurveCommitted"/> fires on release / add / remove.
/// </summary>
public sealed class CurveEditor : FrameworkElement
{
    private const double MinTemp = CurveEditing.MinTempC, MaxTemp = CurveEditing.MaxTempC;
    private const double HandleHalf = 5, HitRadius = 11;
    private const double PadLeft = 40, PadRight = 14, PadTop = 12, PadBottom = 26;

    public static readonly DependencyProperty CurveProperty = DependencyProperty.Register(
        nameof(Curve), typeof(FanCurve), typeof(CurveEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCurveChanged));

    public static readonly DependencyProperty MinPercentProperty = DependencyProperty.Register(
        nameof(MinPercent), typeof(double), typeof(CurveEditor),
        new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CurrentTempProperty = DependencyProperty.Register(
        nameof(CurrentTemp), typeof(double?), typeof(CurveEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private FanCurve? _working;
    private int _dragIndex = -1;

    public FanCurve? Curve { get => (FanCurve?)GetValue(CurveProperty); set => SetValue(CurveProperty, value); }
    public double MinPercent { get => (double)GetValue(MinPercentProperty); set => SetValue(MinPercentProperty, value); }
    public double? CurrentTemp { get => (double?)GetValue(CurrentTempProperty); set => SetValue(CurrentTempProperty, value); }

    /// <summary>Raised with the edited curve when an edit is finished (mouse-up, add, remove).</summary>
    public event Action<FanCurve>? CurveCommitted;

    private static void OnCurveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var editor = (CurveEditor)d;
        if (editor._dragIndex < 0) editor._working = (FanCurve?)e.NewValue; // ignore external pushes mid-drag
    }

    private double PlotW => Math.Max(1, ActualWidth - PadLeft - PadRight);
    private double PlotH => Math.Max(1, ActualHeight - PadTop - PadBottom);
    private double X(double temp) => PadLeft + PlotW * (temp - MinTemp) / (MaxTemp - MinTemp);
    private double Y(double percent) => PadTop + PlotH * (1 - percent / 100);
    private double TempAt(double x) => MinTemp + (x - PadLeft) / PlotW * (MaxTemp - MinTemp);
    private double PercentAt(double y) => (1 - (y - PadTop) / PlotH) * 100;

    private Brush Res(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private Typeface LabelFace => new(TryFindResource("HudFontMono") as FontFamily ?? new FontFamily("Consolas"),
        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < PadLeft + PadRight + 20 || h < PadTop + PadBottom + 20) return;

        var gridPen = new Pen(Res("HudLineBrush", Brushes.DimGray), 1);
        var text = Res("HudMutedBrush", Brushes.Gray);
        var accent = Res("HudAccentBrush", Brushes.DodgerBlue);
        var primary = Res("HudTextBrush", Brushes.White);
        var amber = Res("HudAmberBrush", Brushes.Orange);
        var face = LabelFace;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // hit-testable surface

        // Area below the channel's floor.
        double floorY = Y(MinPercent);
        var shade = accent.Clone();
        shade.Opacity = 0.12;
        dc.DrawRectangle(shade, null, new Rect(PadLeft, floorY, PlotW, Y(0) - floorY));

        for (int t = 20; t <= 100; t += 10)
        {
            dc.DrawLine(gridPen, new Point(X(t), PadTop), new Point(X(t), PadTop + PlotH));
            Label(dc, face, t.ToString(CultureInfo.InvariantCulture), text, dpi, X(t), PadTop + PlotH + 6, centered: true);
        }
        for (int p = 0; p <= 100; p += 10)
        {
            dc.DrawLine(gridPen, new Point(PadLeft, Y(p)), new Point(PadLeft + PlotW, Y(p)));
            Label(dc, face, p.ToString(CultureInfo.InvariantCulture), text, dpi, PadLeft - 6, Y(p) - 7, right: true);
        }

        if (CurrentTemp is double now && now >= MinTemp && now <= MaxTemp)
        {
            var pen = new Pen(amber, 1) { DashStyle = DashStyles.Dash };
            dc.DrawLine(pen, new Point(X(now), PadTop), new Point(X(now), PadTop + PlotH));
            Label(dc, face, $"{now.ToString("0", CultureInfo.InvariantCulture)}°", amber, dpi, X(now) + 4, PadTop + 2);
        }

        var curve = _working;
        if (curve == null || curve.Points.Count == 0) return;
        var pts = curve.Points;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(PadLeft, Y(pts[0].Percent)), false, false);
            foreach (var p in pts) ctx.LineTo(new Point(X(p.TempC), Y(p.Percent)), true, true);
            ctx.LineTo(new Point(PadLeft + PlotW, Y(pts[^1].Percent)), true, true);
        }
        geometry.Freeze();
        dc.DrawGeometry(null, new Pen(accent, 2) { LineJoin = PenLineJoin.Miter }, geometry);

        var background = Res("HudBackgroundBrush", Brushes.Black);
        var outline = new Pen(accent, 1.5);
        for (int i = 0; i < pts.Count; i++)
        {
            var c = new Point(X(pts[i].TempC), Y(pts[i].Percent));
            dc.DrawRectangle(i == _dragIndex ? primary : background, outline,
                new Rect(c.X - HandleHalf, c.Y - HandleHalf, 2 * HandleHalf, 2 * HandleHalf));
        }

        if (_dragIndex >= 0)
        {
            var p = pts[_dragIndex];
            string at = $"{p.TempC.ToString("0", CultureInfo.InvariantCulture)}° / {DisplayText.Percent(p.Percent, Loc.Current)}";
            Label(dc, face, at, primary, dpi, X(p.TempC) + 10, Y(p.Percent) - 22);
        }
    }

    private static void Label(DrawingContext dc, Typeface face, string s, Brush brush, double dpi, double x, double y,
        bool centered = false, bool right = false)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10, brush, dpi);
        double left = centered ? x - ft.Width / 2 : right ? x - ft.Width : x;
        dc.DrawText(ft, new Point(left, y));
    }

    private int HitPoint(Point pos)
    {
        var pts = _working?.Points;
        if (pts == null) return -1;
        int best = -1;
        double bestDist = HitRadius;
        for (int i = 0; i < pts.Count; i++)
        {
            double d = (new Point(X(pts[i].TempC), Y(pts[i].Percent)) - pos).Length;
            if (d <= bestDist) { best = i; bestDist = d; }
        }
        return best;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_working == null) return;
        var pos = e.GetPosition(this);
        int hit = HitPoint(pos);
        if (hit >= 0)
        {
            _dragIndex = hit;
            CaptureMouse();
            InvalidateVisual();
        }
        else if (e.ClickCount == 2 && InPlot(pos))
        {
            var added = CurveEditing.AddPoint(_working, TempAt(pos.X), MinPercent);
            if (!ReferenceEquals(added, _working))
            {
                _working = added;
                InvalidateVisual();
                CurveCommitted?.Invoke(added);
            }
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragIndex < 0 || _working == null) return;
        var pos = e.GetPosition(this);
        _working = CurveEditing.MovePoint(_working, _dragIndex, TempAt(pos.X), PercentAt(pos.Y), MinPercent);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragIndex < 0) return;
        _dragIndex = -1;
        ReleaseMouseCapture();
        InvalidateVisual();
        if (_working != null) CurveCommitted?.Invoke(_working);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_dragIndex < 0) return;
        _dragIndex = -1; // capture stolen: commit what we have
        InvalidateVisual();
        if (_working != null) CurveCommitted?.Invoke(_working);
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (_working == null || _dragIndex >= 0) return;
        int hit = HitPoint(e.GetPosition(this));
        if (hit < 0) return;
        var removed = CurveEditing.RemovePoint(_working, hit);
        if (!ReferenceEquals(removed, _working))
        {
            _working = removed;
            InvalidateVisual();
            CurveCommitted?.Invoke(removed);
        }
        e.Handled = true;
    }

    private bool InPlot(Point p) =>
        p.X >= PadLeft && p.X <= PadLeft + PlotW && p.Y >= PadTop && p.Y <= PadTop + PlotH;
}
