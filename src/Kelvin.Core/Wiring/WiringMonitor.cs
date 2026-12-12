using Kelvin.Core.Hardware;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Wiring;

/// <summary>One tick of the runtime wiring check: is a pump stopped, and which channels look miswired.</summary>
public sealed record MonitorResult(bool PumpStopped, IReadOnlyList<string> Suspects);

/// <summary>
/// Runtime wiring watchdog. A null RPM reading neither advances nor resets a counter,
/// so a sensor dropout cannot fake or hide a stopped pump.
/// </summary>
public sealed class WiringMonitor
{
    private readonly Dictionary<string, double> _zeroSeconds = [];
    private readonly Dictionary<string, double> _fanLikeSeconds = [];

    public MonitorResult Update(
        IReadOnlyList<FanReading> fans,
        IReadOnlyDictionary<string, ChannelRole> roles,
        IReadOnlyDictionary<string, double> commanded,
        double seconds)
    {
        var pumpStopped = false;
        var suspects = new List<string>();

        foreach (var fan in fans)
        {
            if (!roles.TryGetValue(fan.ChannelId, out var role)) continue;
            var id = fan.ChannelId;
            double? rpm = fan.Rpm is double r && double.IsFinite(r) ? r : null;

            if (role != ChannelRole.Pump)
            {
                // A pump on a non-pump header: suspect at once.
                if (rpm >= SafetyLimits.PumpRpmThreshold) suspects.Add(id);
                continue;
            }

            if (rpm is double value)
            {
                _zeroSeconds[id] = value == 0 ? Get(_zeroSeconds, id) + seconds : 0;

                var fanLike = commanded.TryGetValue(id, out var command)
                    && command >= SafetyLimits.PumpMin
                    && value > 0 && value < SafetyLimits.PumpFanSuspectRpm;
                _fanLikeSeconds[id] = fanLike ? Get(_fanLikeSeconds, id) + seconds : 0;
            }

            if (Get(_zeroSeconds, id) >= SafetyLimits.PumpStoppedSeconds) pumpStopped = true;
            if (Get(_fanLikeSeconds, id) >= SafetyLimits.PumpFanSuspectSeconds) suspects.Add(id);
        }

        return new MonitorResult(pumpStopped, suspects);
    }

    public void Reset()
    {
        _zeroSeconds.Clear();
        _fanLikeSeconds.Clear();
    }

    private static double Get(Dictionary<string, double> counters, string id) =>
        counters.TryGetValue(id, out var value) ? value : 0;
}
