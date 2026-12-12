using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

public static class BuiltInFanModes
{
    /// <summary>Fresh copy of the built-in curves of a mode ("Varsayılana dön").</summary>
    public static FanModeCurves Default(FanMode mode) => mode switch
    {
        FanMode.Quiet => Make(
            [(50, 20), (70, 30), (80, 50), (87, 80), (92, 100)],
            [(50, 20), (70, 30), (80, 55), (90, 100)]),
        FanMode.Balanced => Make(
            [(50, 25), (65, 35), (75, 55), (85, 80), (90, 100)],
            [(50, 30), (65, 40), (75, 60), (85, 100)]),
        FanMode.Performance => Make(
            [(45, 35), (60, 50), (70, 70), (80, 90), (85, 100)],
            [(45, 40), (60, 55), (70, 75), (80, 100)]),
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    internal static Dictionary<FanMode, FanModeCurves> CreateAll() =>
        Enum.GetValues<FanMode>().ToDictionary(m => m, Default);

    private static FanModeCurves Make((double, double)[] radiator, (double, double)[] caseFans) => new()
    {
        Radiator = ToCurve(radiator),
        Case = ToCurve(caseFans),
    };

    private static FanCurve ToCurve((double Temp, double Percent)[] pts) =>
        new(pts.Select(p => new CurvePoint(p.Temp, p.Percent)).ToList());
}
