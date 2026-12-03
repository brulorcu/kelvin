namespace Kelvin.Core.Lighting;

/// <summary>Throttle limits for light updates; tuned after the --rgb-tarama flicker test.</summary>
public static class LightingTiming
{
    public const double MinIntervalSeconds = 1;
    public const double MinHueDelta = 4;
}
