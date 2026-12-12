using Kelvin.Core.Hardware;
using Kelvin.Core.Safety;

namespace Kelvin.Core.Wiring;

/// <summary>
/// Collects the startup probe: every controllable channel runs at 100% for <see cref="SafetyLimits.ProbeSeconds"/>,
/// and each channel is classified by its peak RPM from <see cref="SafetyLimits.ProbeWindowStart"/> on,
/// so a slowly spinning-up pump is judged by its peak, not its first sample.
/// </summary>
public sealed class ProbeRunner
{
    private readonly IReadOnlyList<string> _channels;
    private readonly Dictionary<string, double?> _maxRpm;
    private double _elapsed;

    public ProbeRunner(IReadOnlyList<string> channels)
    {
        _channels = channels;
        _maxRpm = channels.Distinct().ToDictionary(id => id, _ => (double?)null);
    }

    public bool IsDone => _elapsed >= SafetyLimits.ProbeSeconds;

    /// <summary>Peak finite RPM per channel inside the window; null when the window had no finite sample.</summary>
    public IReadOnlyDictionary<string, double?> MaxRpm => _maxRpm;

    public void Add(IReadOnlyList<FanReading> fans, double seconds)
    {
        if (IsDone) return;
        _elapsed += seconds;
        if (_elapsed < SafetyLimits.ProbeWindowStart) return;

        foreach (var fan in fans)
        {
            if (!_maxRpm.TryGetValue(fan.ChannelId, out var max)) continue;
            if (fan.Rpm is not double rpm || !double.IsFinite(rpm)) continue;
            if (max is null || rpm > max) _maxRpm[fan.ChannelId] = rpm;
        }
    }

    public IReadOnlyDictionary<string, ProbeClass> Result() =>
        _channels.Distinct().ToDictionary(id => id, id => WiringClassifier.Classify(_maxRpm[id]));
}
