namespace Kelvin.Core.Fans;

public sealed record CurvePoint(double TempC, double Percent);

public sealed record FanCurve(IReadOnlyList<CurvePoint> Points)
{
    /// <summary>Sıcaklığa karşılık gelen fan yüzdesi; noktalar arası doğrusal, uçlarda sabit.</summary>
    public double Evaluate(double tempC)
    {
        if (Points is null || Points.Count == 0)
            throw new ArgumentException("Eğri en az bir nokta içermeli.", nameof(Points));

        var pts = Points;
        if (tempC <= pts[0].TempC) return pts[0].Percent;
        if (tempC >= pts[^1].TempC) return pts[^1].Percent;

        for (int i = 1; i < pts.Count; i++)
        {
            var a = pts[i - 1];
            var b = pts[i];
            if (tempC <= b.TempC)
            {
                double span = b.TempC - a.TempC;
                if (span <= 0) return b.Percent;
                return a.Percent + (b.Percent - a.Percent) * (tempC - a.TempC) / span;
            }
        }
        return pts[^1].Percent;
    }

    /// <summary>Sıcaklığa göre sıralar, yüzdeyi [minPercent,100] aralığına kırpar, aynı sıcaklıkta ilk noktayı tutar.</summary>
    public FanCurve Sanitized(double minPercent)
    {
        if (Points is null || Points.Count == 0)
            throw new ArgumentException("Eğri en az bir nokta içermeli.", nameof(Points));

        var result = new List<CurvePoint>();
        foreach (var p in Points.OrderBy(p => p.TempC)) // OrderBy kararlıdır
        {
            if (result.Count > 0 && result[^1].TempC == p.TempC) continue;
            result.Add(new CurvePoint(p.TempC, Math.Clamp(p.Percent, minPercent, 100)));
        }
        return new FanCurve(result);
    }
}
