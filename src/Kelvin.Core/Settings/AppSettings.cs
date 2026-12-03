using Kelvin.Core.Lighting;

namespace Kelvin.Core.Settings;

public enum CaseFanSource { MaxCpuGpu, CpuOnly }

public sealed class AppSettings
{
    public List<Profile> Profiles { get; set; } = new();
    public string ActiveProfile { get; set; } = BuiltInProfiles.Balanced;
    public List<ColorStop> ColorStops { get; set; } = new();
    public Dictionary<string, string> ChannelNames { get; set; } = new();
    public CaseFanSource CaseFanSource { get; set; } = CaseFanSource.MaxCpuGpu;
    public bool StartWithWindows { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;

    public static AppSettings CreateDefault() => new()
    {
        Profiles = BuiltInProfiles.Create().ToList(),
        ActiveProfile = BuiltInProfiles.Balanced,
        ColorStops = TemperatureColorScale.Default.ToList(),
        ChannelNames = DefaultChannelNames(),
    };

    internal static Dictionary<string, string> DefaultChannelNames() => new()
    {
        ["CPU Fan"] = "Radyatör Fanları",
        ["Pump Fan"] = "Pompa",
        ["System Fan #1"] = "Kasa Fanları",
    };
}
