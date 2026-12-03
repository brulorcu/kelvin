namespace Kelvin.Core.Fans;

/// <summary>Per-channel pipeline: hysteresis -> curve -> min floor -> ramp.</summary>
public sealed class ChannelRegulator
{
    private readonly double _minPercent;
    private HysteresisFilter _hysteresis = new();

    public ChannelRegulator(FanCurve curve, double minPercent)
    {
        Curve = curve;
        _minPercent = minPercent;
        Current = minPercent;
    }

    public double Current { get; private set; }

    public FanCurve Curve { get; set; }

    public double Update(double smoothedTempC, double seconds)
    {
        var temp = _hysteresis.Apply(smoothedTempC);
        var target = Math.Max(_minPercent, Curve.Evaluate(temp));
        Current = Ramp.Step(Current, target, seconds);
        return Current;
    }

    public void Reset(double percent)
    {
        Current = percent;
        _hysteresis = new HysteresisFilter();
    }
}
