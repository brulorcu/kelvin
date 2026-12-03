using Kelvin.Core.Engine;

namespace Kelvin.Tests.Engine;

public class HistoryTests
{
    [Fact]
    public void History_KeepsLast60InOrder()
    {
        var h = new History();
        for (int i = 1; i <= 65; i++) h.Add(i);

        Assert.Equal(60, h.Values.Count);
        Assert.Equal(6, h.Values[0]);
        Assert.Equal(65, h.Values[^1]);
        Assert.Equal(Enumerable.Range(6, 60).Select(i => (double)i), h.Values);
    }

    [Fact]
    public void History_IgnoresNonFiniteValues()
    {
        var h = new History(3);
        h.Add(1);
        h.Add(double.NaN);
        h.Add(double.PositiveInfinity);
        h.Add(double.NegativeInfinity);
        h.Add(2);

        Assert.Equal(new[] { 1.0, 2.0 }, h.Values);
    }

    [Fact]
    public void History_ValuesIsASnapshot()
    {
        var h = new History(3);
        h.Add(1);
        var snap = h.Values;
        h.Add(2);

        Assert.Single(snap);
    }
}
