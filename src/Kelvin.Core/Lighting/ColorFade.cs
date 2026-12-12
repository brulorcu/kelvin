namespace Kelvin.Core.Lighting;

/// <summary>Linear RGB fade in 3 steps, one per engine tick.</summary>
public sealed class ColorFade
{
    private const int Steps = 3;

    private Rgb _from, _to;
    private int _step = Steps;

    public bool Active => _step < Steps;

    public void Start(Rgb from, Rgb to)
    {
        _from = from;
        _to = to;
        _step = 0;
    }

    public Rgb? Next()
    {
        if (!Active) return null;
        _step++;
        if (_step == Steps) return _to;
        return new Rgb(Lerp(_from.R, _to.R), Lerp(_from.G, _to.G), Lerp(_from.B, _to.B));
    }

    private byte Lerp(byte a, byte b) => (byte)Math.Round(a + (b - a) * (double)_step / Steps);
}
