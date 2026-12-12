using Kelvin.Core.Lighting;

namespace Kelvin.Core.Settings;

public enum CaseFanSource { MaxCpuGpu, CpuOnly }

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;
    public FanMode FanMode { get; set; } = FanMode.Balanced;
    public PowerMode PowerMode { get; set; } = PowerMode.Balanced;
    public Dictionary<FanMode, FanModeCurves> FanModes { get; set; } = BuiltInFanModes.CreateAll();
    public int PumpPercent { get; set; } = 100;
    public LightSettings Light { get; set; } = new();
    public List<ColorStop> ColorStops { get; set; } = TemperatureColorScale.Default.ToList();

    /// <summary>Saved header-to-role wiring; null means nothing has been saved yet.</summary>
    public Dictionary<string, ChannelRole>? ChannelAssignments { get; set; }

    public CaseFanSource CaseFanSource { get; set; } = CaseFanSource.MaxCpuGpu;
    public ResponseSpeed Response { get; set; } = ResponseSpeed.Normal;
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;

    public static AppSettings CreateDefault() => new();
}
