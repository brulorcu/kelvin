namespace Kelvin.Core.Alerts;

/// <summary>In-memory list of recent alerts, newest first.</summary>
public sealed class AlertLog(int capacity = 20)
{
    private readonly List<AlertEvent> _items = [];

    public IReadOnlyList<AlertEvent> Items => _items;

    public void Add(AlertEvent e)
    {
        _items.Insert(0, e);
        if (_items.Count > capacity)
            _items.RemoveRange(capacity, _items.Count - capacity);
    }
}
