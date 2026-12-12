namespace Kelvin.Core.Settings;

public enum FanMode { Quiet, Balanced, Performance }

public static class FanModes
{
    public static string DisplayName(FanMode mode) => mode switch
    {
        FanMode.Quiet => "Sessiz",
        FanMode.Balanced => "Dengeli",
        FanMode.Performance => "Performans",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}
