using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

public static class BuiltInProfiles
{
    public const string Quiet = "Sessiz";
    public const string Balanced = "Dengeli";
    public const string Performance = "Performans";

    public static IReadOnlyList<Profile> Create() =>
    [
        Make(Quiet, PowerMode.Efficiency,
            [(50, 20), (70, 30), (80, 50), (87, 80), (92, 100)],
            [(50, 20), (70, 30), (80, 55), (90, 100)]),
        Make(Balanced, PowerMode.Balanced,
            [(50, 25), (65, 35), (75, 55), (85, 80), (90, 100)],
            [(50, 30), (65, 40), (75, 60), (85, 100)]),
        Make(Performance, PowerMode.Performance,
            [(45, 35), (60, 50), (70, 70), (80, 90), (85, 100)],
            [(45, 40), (60, 55), (70, 75), (80, 100)]),
    ];

    /// <summary>Fresh copy of the named built-in profile ("Varsayılana dön").</summary>
    public static Profile Default(string name) =>
        Create().FirstOrDefault(p => p.Name == name)
        ?? throw new ArgumentException($"Hazır profil değil: {name}", nameof(name));

    private static Profile Make(string name, PowerMode mode, (double, double)[] radiator, (double, double)[] caseFans) => new()
    {
        Name = name,
        IsBuiltIn = true,
        PowerMode = mode,
        PumpPercent = 100,
        Light = new LightSettings(),
        Curves =
        {
            ["CPU Fan"] = ToCurve(radiator),
            ["System Fan #1"] = ToCurve(caseFans),
        },
    };

    private static FanCurve ToCurve((double Temp, double Percent)[] pts) =>
        new(pts.Select(p => new CurvePoint(p.Temp, p.Percent)).ToList());
}
