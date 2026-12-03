namespace Kelvin.Core.Lighting;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>HSV ton açısı, derece [0,360); gri tonlarda 0.</summary>
    public double Hue => ToHsv().H;

    internal (double H, double S, double V) ToHsv()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double d = max - min;

        double h;
        if (d == 0) h = 0;
        else if (max == r) h = 60 * ((g - b) / d);
        else if (max == g) h = 60 * ((b - r) / d + 2);
        else h = 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
        if (h >= 360) h -= 360;

        double s = max == 0 ? 0 : d / max;
        return (h, s, max);
    }

    internal static Rgb FromHsv(double h, double s, double v)
    {
        double c = v * s;
        double hp = h / 60.0;
        double x = c * (1 - Math.Abs(hp % 2 - 1));
        double m = v - c;

        (double r, double g, double b) = hp switch
        {
            < 1 => (c, x, 0.0),
            < 2 => (x, c, 0.0),
            < 3 => (0.0, c, x),
            < 4 => (0.0, x, c),
            < 5 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return new Rgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static byte ToByte(double v) =>
        (byte)Math.Clamp((int)Math.Round(v * 255, MidpointRounding.AwayFromZero), 0, 255);
}
