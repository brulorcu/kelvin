using Kelvin.Core.Hardware;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Engine;

/// <param name="Role">The role the channel runs with now (an Empty channel that spins runs as Case).</param>
/// <param name="Probe">What the last probe saw on this header; null before the first probe.</param>
public sealed record ChannelState(string Id, string DisplayName, ChannelRole Role, ProbeClass? Probe, double? Rpm, double TargetPercent, bool Managed);

/// <param name="Probing">True while a probe runs, and while the first probe is still pending.</param>
/// <param name="CableWarning">The amber KABLO strip: Mismatch or PumpMissing.</param>
/// <param name="Effective">The decision's assignment, which "Doğru, kaydet" saves. A header saved as Pump still runs as Pump
/// until another role is saved (see <see cref="ChannelState.Role"/>).</param>
public sealed record WiringState(bool Probing, WiringStatus Status, bool CableWarning, bool CanConfirm, string Message,
    IReadOnlyDictionary<string, ChannelRole> Effective, IReadOnlyDictionary<string, ProbeClass> Probe);

/// <param name="CpuFanC">The smoothed CPU temperature the fans follow.</param>
/// <param name="GpuFanC">The smoothed GPU temperature the fans follow.</param>
public sealed record EngineState(
    SensorSnapshot Sensors,
    double? CpuFanC,
    double? GpuFanC,
    SafetyState Safety,
    IReadOnlyList<ChannelState> Channels,
    WiringState Wiring,
    bool PumpStopped,
    FanMode FanMode,
    PowerMode PowerMode,
    bool RgbAvailable);
