namespace Kelvin.Core.Safety;

/// <summary>Single source of truth for safety floors and thresholds.</summary>
public static class SafetyLimits
{
    public const double RadiatorMin = 20;
    public const double CaseMin = 20;
    public const double PumpMin = 80;

    public const double CpuEmergency = 95;
    public const double GpuEmergency = 88;
    public const double CpuRelease = 88;
    public const double GpuRelease = 80;

    public const int EmergencySeconds = 3;
    public const int LostTicks = 3;

    /// <summary>A header whose probe peak reaches this RPM carries a pump.</summary>
    public const double PumpRpmThreshold = 2600;
    /// <summary>Below this RPM at a high command, the pump header likely carries a fan.</summary>
    /// <remarks>1500 would miss real radiator fans (~1950 rpm at 100%); a real pump at ≥80% runs well above 2600.</remarks>
    public const double PumpFanSuspectRpm = PumpRpmThreshold;
    public const int PumpStoppedSeconds = 5;
    public const int PumpFanSuspectSeconds = 10;

    public const int ProbeSeconds = 6;
    /// <summary>The probe result is the peak RPM from this second to <see cref="ProbeSeconds"/>.</summary>
    public const int ProbeWindowStart = 4;
    public const int ProbeRetrySeconds = 30;
    public const int ReprobeMinIntervalSeconds = 30;

    /// <summary>Longest step one tick may count: after sleep or a stalled sensor read, a single sample must not
    /// fill the pump-stopped, emergency, warning or probe timers.</summary>
    public const double MaxTickSeconds = 1.5;
}
