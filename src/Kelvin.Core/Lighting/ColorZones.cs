using Kelvin.Core.Localization;

namespace Kelvin.Core.Lighting;

/// <summary>Three temperature zones; boundaries sit at the midpoints between the colour stops.</summary>
public sealed class ColorZones
{
    private readonly ColorStop[] _stops;

    public ColorZones(IReadOnlyList<ColorStop> stops)
    {
        if (Validate(stops) is { } error) throw new ArgumentException(error.ToString(), nameof(stops));
        _stops = stops.ToArray();
        Boundaries = [(_stops[0].TempC + _stops[1].TempC) / 2, (_stops[1].TempC + _stops[2].TempC) / 2];
    }

    public static IReadOnlyList<ColorStop> DefaultStops { get; } =
    [
        new(65, new Rgb(0x3B, 0x82, 0xF6)),
        new(75, new Rgb(0xFA, 0xCC, 0x15)),
        new(85, new Rgb(0xEF, 0x44, 0x44)),
    ];

    public IReadOnlyList<double> Boundaries { get; }

    public int ZoneOf(double tempC) => tempC < Boundaries[0] ? 0 : tempC < Boundaries[1] ? 1 : 2;

    public Rgb ColorOf(int zone) => _stops[Math.Clamp(zone, 0, 2)].Color;

    /// <summary>The message for a stop outside 30–100 °C (also for a degree box that is not a whole number).</summary>
    public static Phrase RangeError { get; } = Phrase.Of("stops_range");

    /// <summary>Null when valid, otherwise the message to show.</summary>
    public static Phrase? Validate(IReadOnlyList<ColorStop>? stops)
    {
        if (stops is null || stops.Count != 3) return Phrase.Of("stops_count");
        if (stops.Any(s => s.TempC < 30 || s.TempC > 100)) return RangeError;
        if (stops[1].TempC - stops[0].TempC < 5 || stops[2].TempC - stops[1].TempC < 5)
            return Phrase.Of("stops_order");
        return null;
    }
}
