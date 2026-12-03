namespace Kelvin.Core.Fans;

/// <summary>Moving average over the last <c>window</c> samples.</summary>
public sealed class RollingAverage
{
    private readonly Queue<double> _samples = new();
    private readonly int _window;
    private double _sum;

    public RollingAverage(int window)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(window, 1);
        _window = window;
    }

    public double Add(double value)
    {
        _samples.Enqueue(value);
        _sum += value;
        if (_samples.Count > _window) _sum -= _samples.Dequeue();
        return _sum / _samples.Count;
    }
}
