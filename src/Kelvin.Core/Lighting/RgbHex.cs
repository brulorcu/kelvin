using System.Globalization;

namespace Kelvin.Core.Lighting;

/// <summary>"#RRGGBB" text conversion for colour entry boxes.</summary>
public static class RgbHex
{
    public static string ToHex(Rgb c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static bool TryParse(string? text, out Rgb rgb)
    {
        rgb = default;
        var t = text?.Trim();
        if (string.IsNullOrEmpty(t)) return false;
        if (t[0] == '#') t = t[1..];
        if (t.Length != 6 || !t.All(Uri.IsHexDigit)) return false;
        int v = int.Parse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        rgb = new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}
