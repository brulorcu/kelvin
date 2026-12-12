namespace Kelvin.Core.Lighting;

public sealed class TemperatureColorScale
{
    private const double MinBrightnessOrSaturationDelta = 0.1;

    private readonly ColorStop[] _stops;

    public TemperatureColorScale(IReadOnlyList<ColorStop> stops)
    {
        if (stops is null || stops.Count == 0)
            throw new ArgumentException("Renk ölçeği en az bir durak içermeli.", nameof(stops));
        _stops = stops.OrderBy(s => s.TempC).ToArray();
    }

    public static IReadOnlyList<ColorStop> Default { get; } =
    [
        new(65, new Rgb(0x3B, 0x82, 0xF6)),
        new(75, new Rgb(0xFA, 0xCC, 0x15)),
        new(85, new Rgb(0xEF, 0x44, 0x44)),
    ];

    /// <summary>Sıcaklığa karşılık gelen renk; duraklar arası HSV'de doğrusal (ton sarmalanmaz), uçlarda sabit.</summary>
    public Rgb Evaluate(double tempC)
    {
        if (tempC <= _stops[0].TempC) return _stops[0].Color;
        if (tempC >= _stops[^1].TempC) return _stops[^1].Color;

        for (int i = 1; i < _stops.Length; i++)
        {
            var a = _stops[i - 1];
            var b = _stops[i];
            if (tempC == b.TempC) return b.Color;
            if (tempC > b.TempC) continue;

            double t = (tempC - a.TempC) / (b.TempC - a.TempC);
            var (h1, s1, v1) = a.Color.ToHsv();
            var (h2, s2, v2) = b.Color.ToHsv();
            return Rgb.FromHsv(h1 + (h2 - h1) * t, s1 + (s2 - s1) * t, v1 + (v2 - v1) * t);
        }

        return _stops[^1].Color;
    }

    /// <summary>
    /// Yeni rengin gönderilmesi gerekir mi: dairesel ton farkı en az <paramref name="minHueDelta"/>
    /// ya da parlaklık/doygunluk farkı en az 0,1 ise.
    /// </summary>
    public static bool ShouldSend(Rgb last, Rgb next, double minHueDelta = 4)
    {
        var (h1, s1, v1) = last.ToHsv();
        var (h2, s2, v2) = next.ToHsv();

        double dh = Math.Abs(h1 - h2);
        if (dh > 180) dh = 360 - dh;

        return dh >= minHueDelta
            || Math.Abs(v1 - v2) >= MinBrightnessOrSaturationDelta
            || Math.Abs(s1 - s2) >= MinBrightnessOrSaturationDelta;
    }
}
