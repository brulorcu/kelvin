namespace Kelvin.Core.Fans;

/// <summary>Time-based exponential moving average; the time constant can be changed live.</summary>
public sealed class ExponentialAverage(double timeConstantSeconds)
{
    public double? Value { get; private set; }

    public double TimeConstantSeconds { get; set; } = timeConstantSeconds;

    /// <summary>Adds a sample taken <paramref name="seconds"/> after the previous one and returns the average.</summary>
    public double Add(double sample, double seconds)
    {
        if (Value is not double current)
        {
            Value = sample;
            return sample;
        }

        if (seconds <= 0) return current;

        var alpha = 1 - Math.Exp(-seconds / TimeConstantSeconds);
        Value = current + alpha * (sample - current);
        return Value.Value;
    }

    public void Reset() => Value = null;
}
