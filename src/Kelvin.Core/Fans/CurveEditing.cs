namespace Kelvin.Core.Fans;

/// <summary>Pure editing operations for the fan-curve editor. All return new curves and never break the curve invariants.</summary>
public static class CurveEditing
{
    public const int MinPoints = 2;
    public const int MaxPoints = 8;
    public const double MinTempC = 20;
    public const double MaxTempC = 100;
    public const double MinGapC = 1;

    public static FanCurve MovePoint(FanCurve curve, int index, double tempC, double percent, double minPercent)
    {
        var pts = curve.Points;
        if (index < 0 || index >= pts.Count) throw new ArgumentOutOfRangeException(nameof(index));

        double lo = index == 0 ? MinTempC : pts[index - 1].TempC + MinGapC;
        double hi = index == pts.Count - 1 ? MaxTempC : pts[index + 1].TempC - MinGapC;
        if (hi < lo) hi = lo;

        var moved = new CurvePoint(
            Math.Clamp(Math.Round(tempC), lo, hi),
            Math.Clamp(Math.Round(percent), minPercent, 100));
        var list = pts.ToList();
        list[index] = moved;
        return new FanCurve(list);
    }

    public static FanCurve AddPoint(FanCurve curve, double tempC, double minPercent)
    {
        var pts = curve.Points;
        tempC = Math.Round(tempC);
        if (pts.Count >= MaxPoints || tempC < MinTempC || tempC > MaxTempC) return curve;
        if (pts.Any(p => Math.Abs(p.TempC - tempC) < MinGapC)) return curve;

        var percent = Math.Clamp(Math.Round(curve.Evaluate(tempC)), minPercent, 100);
        var list = pts.ToList();
        int at = list.FindIndex(p => p.TempC > tempC);
        list.Insert(at < 0 ? list.Count : at, new CurvePoint(tempC, percent));
        return new FanCurve(list);
    }

    public static FanCurve RemovePoint(FanCurve curve, int index)
    {
        var pts = curve.Points;
        if (index < 0 || index >= pts.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (pts.Count <= MinPoints) return curve;
        var list = pts.ToList();
        list.RemoveAt(index);
        return new FanCurve(list);
    }
}
