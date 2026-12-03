namespace Kelvin.Core.Hardware;

public static class SensorValues
{
    /// <summary>Temperatures at or below 0, NaN or infinity are treated as missing (null), so sensor-loss handling fires.</summary>
    public static double? Temperature(float? raw) =>
        raw is { } v && float.IsFinite(v) && v > 0 ? v : null;
}
