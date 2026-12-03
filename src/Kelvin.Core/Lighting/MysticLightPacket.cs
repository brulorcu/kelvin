using Kelvin.Core.Settings;

namespace Kelvin.Core.Lighting;

/// <summary>Builds the 761-byte Mystic Light feature report (0x52) for the main zone.</summary>
public static class MysticLightPacket
{
    public const int Length = 761;
    public const int MainZone = 74;
    private const int SaveDataOffset = 184;
    private const byte ReportId = 0x52;

    public static byte[] WithMainZone(byte[] current, LightEffect effect, Rgb color, int brightness)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (current.Length != Length) throw new ArgumentException($"Report must be {Length} bytes.", nameof(current));
        if (current[0] != ReportId) throw new ArgumentException("Report id must be 0x52.", nameof(current));

        var p = (byte[])current.Clone();
        p[MainZone] = effect switch
        {
            LightEffect.Off => 0,
            LightEffect.Breathing => 2,
            _ => 1, // Static and TemperatureGauge are written as static
        };
        p[MainZone + 1] = color.R;
        p[MainZone + 2] = color.G;
        p[MainZone + 3] = color.B;
        int level = Math.Clamp(brightness, 0, 10);
        p[MainZone + 4] = (byte)((p[MainZone + 4] & 0x83) | (level << 2));
        p[SaveDataOffset] = 0;
        return p;
    }
}
