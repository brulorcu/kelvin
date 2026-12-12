using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

/// <summary>The two editable curves of one fan mode: radiator fans and case fans.</summary>
public sealed class FanModeCurves
{
    public FanCurve Radiator { get; set; } = new([]);
    public FanCurve Case { get; set; } = new([]);
}
