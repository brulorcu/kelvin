namespace Kelvin.Core.Engine;

/// <summary>Fixed-capacity rolling window of the most recent values (oldest dropped first).</summary>
public sealed class History
{
    private readonly Queue<double> _items = new();
    private readonly int _capacity;

    public History(int capacity = 60)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>Appends a value; NaN and infinities are ignored.</summary>
    public void Add(double value)
    {
        if (!double.IsFinite(value)) return;
        _items.Enqueue(value);
        while (_items.Count > _capacity) _items.Dequeue();
    }

    /// <summary>Snapshot copy, oldest first.</summary>
    public IReadOnlyList<double> Values => _items.ToArray();
}
