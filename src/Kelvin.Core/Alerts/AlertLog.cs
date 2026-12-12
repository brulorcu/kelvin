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

    /// <summary>
    /// The entries of <paramref name="newestFirst"/> raised after <paramref name="lastSeen"/>, oldest first.
    /// The marker is matched by instance (two raises can carry equal values). A null marker, or one no longer
    /// in the list, returns every entry.
    /// </summary>
    public static IReadOnlyList<AlertEvent> NewSince(IReadOnlyList<AlertEvent> newestFirst, AlertEvent? lastSeen)
    {
        var fresh = new List<AlertEvent>();
        foreach (var e in newestFirst)
        {
            if (ReferenceEquals(e, lastSeen)) break;
            fresh.Add(e);
        }
        fresh.Reverse();
        return fresh;
    }
}
