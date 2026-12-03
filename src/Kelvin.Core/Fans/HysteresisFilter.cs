namespace Kelvin.Core.Fans;

/// <summary>Rises immediately, but only follows a fall once it exceeds the band.</summary>
public sealed class HysteresisFilter
{
    private readonly double _band;
    private double? _effective;

    public HysteresisFilter(double band = 3) => _band = band;

    public double Apply(double tempC)
    {
        if (_effective is not { } eff || tempC >= eff) _effective = tempC;
        else if (tempC < eff - _band) _effective = tempC + _band;
        return _effective.Value;
    }
}
