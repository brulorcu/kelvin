using Kelvin.Core.Safety;

namespace Kelvin.Core.Wiring;

public static class WiringClassifier
{
    /// <summary>Classifies a header by the peak RPM it reached during the probe window.</summary>
    public static ProbeClass Classify(double? maxRpm)
    {
        if (maxRpm is not double rpm || !double.IsFinite(rpm)) return ProbeClass.Unknown;
        if (rpm >= SafetyLimits.PumpRpmThreshold) return ProbeClass.PumpLike;
        return rpm > 0 ? ProbeClass.Fan : ProbeClass.Empty;
    }
}
