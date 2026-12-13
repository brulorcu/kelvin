using System.Globalization;
using Kelvin.Core.Localization;

namespace Kelvin.Core.Alerts;

/// <summary>
/// Raw-temperature warning: raises when CPU ≥90 or GPU ≥85 for 10 s, clears when CPU &lt;85 and GPU &lt;80.
/// A missing value counts as cool. Never influences fan speeds.
/// </summary>
public sealed class TemperatureWarning
{
    private const double CpuRaise = 90, GpuRaise = 85, CpuClear = 85, GpuClear = 80, HoldSeconds = 10;
    private double _hotSeconds;

    public bool Active { get; private set; }

    /// <summary>Feeds one reading taken <paramref name="seconds"/> after the previous one; returns <see cref="Active"/>.</summary>
    public bool Update(double? cpuRaw, double? gpuRaw, double seconds)
    {
        if (Active)
        {
            if ((cpuRaw ?? 0) < CpuClear && (gpuRaw ?? 0) < GpuClear)
            {
                Active = false;
                _hotSeconds = 0;
            }
            return Active;
        }

        if ((cpuRaw ?? 0) >= CpuRaise || (gpuRaw ?? 0) >= GpuRaise)
        {
            _hotSeconds += seconds;
            if (_hotSeconds >= HoldSeconds) Active = true;
        }
        else
        {
            _hotSeconds = 0;
        }
        return Active;
    }

    public Phrase Text(double? cpuRaw, double? gpuRaw)
    {
        var cpuHot = (cpuRaw ?? 0) >= CpuRaise || ((cpuRaw ?? 0) >= CpuClear && (gpuRaw ?? 0) < GpuClear);
        return cpuHot || gpuRaw is null
            ? Phrase.Of("temp_cpu_high", Degrees(cpuRaw ?? 0))
            : Phrase.Of("temp_gpu_high", Degrees(gpuRaw.Value));
    }

    private static string Degrees(double value) => value.ToString("0", CultureInfo.InvariantCulture);
}
