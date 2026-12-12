namespace Kelvin.Core.Fans;

public static class Ramp
{
    /// <summary>Moves current toward target by at most upPerSecond/downPerSecond * seconds, never overshooting.</summary>
    public static double Step(double current, double target, double seconds, double upPerSecond = 5, double downPerSecond = 2)
    {
        var delta = target - current;
        var max = Math.Max(0, (delta > 0 ? upPerSecond : downPerSecond) * seconds);
        return Math.Abs(delta) <= max ? target : current + Math.Sign(delta) * max;
    }
}
