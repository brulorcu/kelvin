using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

public enum PowerMode { Efficiency, Balanced, Performance }

public sealed class Profile
{
    public string Name { get; set; } = "";
    public bool IsBuiltIn { get; set; }
    public Dictionary<string, FanCurve> Curves { get; set; } = new();
    public int PumpPercent { get; set; } = 100;
    public PowerMode PowerMode { get; set; } = PowerMode.Balanced;
    public LightSettings Light { get; set; } = new();
}
