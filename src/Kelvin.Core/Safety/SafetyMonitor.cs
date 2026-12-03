namespace Kelvin.Core.Safety;

public sealed record SafetyState(bool Emergency, bool CpuLost, bool GpuLost);

/// <summary>Tracks emergency overheating and sensor loss. Call once per tick.</summary>
public sealed class SafetyMonitor
{
    private double _hotSeconds;
    private bool _emergency;
    private int _cpuMissing;
    private int _gpuMissing;

    public SafetyState Update(double? cpuC, double? gpuC, double seconds)
    {
        var cpu = Valid(cpuC);
        var gpu = Valid(gpuC);
        if (double.IsNaN(seconds) || seconds < 0) seconds = 0;

        _cpuMissing = cpu is null ? _cpuMissing + 1 : 0;
        _gpuMissing = gpu is null ? _gpuMissing + 1 : 0;

        if (_emergency)
        {
            // Missing GPU satisfies its release condition; missing CPU keeps emergency.
            bool cpuCool = cpu is double c && c < SafetyLimits.CpuRelease;
            bool gpuCool = gpu is null || gpu < SafetyLimits.GpuRelease;
            if (cpuCool && gpuCool)
            {
                _emergency = false;
                _hotSeconds = 0;
            }
        }
        else
        {
            bool hot = cpu >= SafetyLimits.CpuEmergency || gpu >= SafetyLimits.GpuEmergency;
            _hotSeconds = hot ? _hotSeconds + seconds : 0;
            if (_hotSeconds >= SafetyLimits.EmergencySeconds)
                _emergency = true;
        }

        return new SafetyState(
            _emergency,
            _cpuMissing >= SafetyLimits.LostTicks,
            _gpuMissing >= SafetyLimits.LostTicks);
    }

    private static double? Valid(double? v) => v is double d && double.IsFinite(d) ? d : null;
}
