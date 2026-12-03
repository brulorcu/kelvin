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
}
