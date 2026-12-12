namespace Kelvin.Core.Lighting;

/// <summary>Follows the zone of a smoothed temperature with 2 °C hysteresis and a 10 s dwell.</summary>
public sealed class ZoneTracker(ColorZones zones)
{
    private const double Hysteresis = 2;
    private const double DwellSeconds = 10;

    private int? _zone;
    private int _candidate;
    private double _dwell;

    public int Update(double lightEmaC, double seconds)
    {
        if (_zone is not int current)
        {
            _zone = zones.ZoneOf(lightEmaC);
            _dwell = 0;
            return _zone.Value;
        }

        int target = TargetBeyondBand(current, lightEmaC);
        if (target == current)
        {
            _dwell = 0;
            return current;
        }

        if (target != _candidate) _dwell = 0;
        _candidate = target;
        _dwell += seconds;
        if (_dwell >= DwellSeconds)
        {
            _zone = target;
            _dwell = 0;
            return target;
        }
        return current;
    }

    public void Reset()
    {
        _zone = null;
        _dwell = 0;
    }

    private int TargetBeyondBand(int current, double t)
    {
        var b = zones.Boundaries;
        int up = current;
        while (up < 2 && t >= b[up] + Hysteresis) up++;
        if (up != current) return up;

        int down = current;
        while (down > 0 && t < b[down - 1] - Hysteresis) down--;
        return down;
    }
}
