using Kelvin.Core.Alerts;
using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Engine;

/// <param name="Role">The role the channel runs with now (an Empty channel that spins runs as Case).</param>
/// <param name="Probe">What the last probe saw on this header; null before the first probe.</param>
public sealed record ChannelState(string Id, ChannelRole Role, ProbeClass? Probe, double? Rpm, double TargetPercent, bool Managed);

/// <param name="Probing">True while a probe runs, and while the first probe is still pending.</param>
/// <param name="CableWarning">The amber KABLO strip: Mismatch or PumpMissing.</param>
/// <param name="Effective">The decision's assignment, which "Doğru, kaydet" saves. A header saved as Pump still runs as Pump
/// until another role is saved (see <see cref="ChannelState.Role"/>).</param>
public sealed record WiringState(bool Probing, WiringStatus Status, bool CableWarning, bool CanConfirm, Phrase Message,
    IReadOnlyDictionary<string, ChannelRole> Effective, IReadOnlyDictionary<string, ProbeClass> Probe);

/// <param name="CpuFanC">The smoothed CPU temperature the fans follow.</param>
/// <param name="GpuFanC">The smoothed GPU temperature the fans follow.</param>
/// <param name="CpuLightC">The slower (20 s) CPU average the light follows.</param>
/// <param name="GpuLightC">The slower (20 s) GPU average; it never drives the light.</param>
/// <param name="CpuZone">The light's colour zone (2 °C hysteresis, 10 s dwell); null while the colour stops are invalid.</param>
/// <param name="GpuZone">The zone of <paramref name="GpuLightC"/>, without dwell; null while the colour stops are invalid.</param>
/// <param name="LightColor">The colour on the LEDs now: the gauge (or its fade step) or the static colour; null when off or not sent yet.</param>
/// <param name="TemperatureText">The SICAKLIK text while <paramref name="TemperatureWarning"/> is on, otherwise empty.</param>
/// <param name="Alerts">A snapshot of the recent alerts, newest first.</param>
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
    bool RgbAvailable,
    double? CpuLightC,
    double? GpuLightC,
    int? CpuZone,
    int? GpuZone,
    Rgb? LightColor,
    bool TemperatureWarning,
    Phrase TemperatureText,
    IReadOnlyList<AlertEvent> Alerts);
