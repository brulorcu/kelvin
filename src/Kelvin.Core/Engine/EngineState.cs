using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Engine;

public sealed record ChannelState(string Id, string DisplayName, ChannelRole Role, double? Rpm, double TargetPercent, bool Managed);

public sealed record EngineState(
    SensorSnapshot Sensors,
    double? CpuAvgC,
    double? GpuAvgC,
    SafetyState Safety,
    IReadOnlyList<ChannelState> Channels,
    Rgb? LightColor,
    string ActiveProfile,
    bool RgbAvailable);
