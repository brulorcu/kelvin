namespace Kelvin.Core.Fans;

public static class Ramp
{
    /// <summary>Moves current toward target by at most maxPerSecond*seconds, never overshooting.</summary>
    public static double Step(double current, double target, double seconds, double maxPerSecond = 5)
    {
        var max = Math.Max(0, maxPerSecond * seconds);
        var delta = target - current;
        return Math.Abs(delta) <= max ? target : current + Math.Sign(delta) * max;
    }
}
