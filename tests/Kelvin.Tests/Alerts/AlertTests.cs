using Kelvin.Core.Alerts;
using Kelvin.Core.Localization;

namespace Kelvin.Tests.Alerts;

public class AlertTests
{
    [Fact]
    public void Log_NewestFirstCappedAt20()
    {
        var log = new AlertLog();
        var t0 = new DateTime(2026, 12, 12, 10, 0, 0);
        for (var i = 0; i < 25; i++)
            log.Add(new AlertEvent(t0.AddMinutes(i), AlertKind.Temperature, Phrase.Of($"olay {i}")));

        Assert.Equal(20, log.Items.Count);
        Assert.Equal("olay 24", log.Items[0].Text.Key);
        Assert.Equal("olay 5", log.Items[19].Text.Key);
    }

    private static readonly DateTime T0 = new(2026, 12, 12, 10, 0, 0);

    private static AlertEvent Event(int minute, AlertKind kind = AlertKind.Temperature) =>
        new(T0.AddMinutes(minute), kind, Phrase.Of($"olay {minute}"));

    [Fact]
    public void NewSince_NoMarker_ReturnsAllOldestFirst()
    {
        var a = Event(0);
        var b = Event(1);
        IReadOnlyList<AlertEvent> newestFirst = [b, a];

        Assert.Equal([a, b], AlertLog.NewSince(newestFirst, null));
    }

    [Fact]
    public void NewSince_Marker_ReturnsOnlyNewerOldestFirst()
    {
        var a = Event(0);
        var b = Event(1);
        var c = Event(2);

        Assert.Equal([b, c], AlertLog.NewSince([c, b, a], a));
        Assert.Empty(AlertLog.NewSince([c, b, a], c));
    }

    [Fact]
    public void NewSince_SameSnapshotAgain_ReturnsNothing()
    {
        // A fail-safe or repeated tick republishes the same snapshot: no raise, no new entry.
        var a = Event(0, AlertKind.Emergency);
        IReadOnlyList<AlertEvent> snapshot = [a];

        Assert.Single(AlertLog.NewSince(snapshot, null));
        Assert.Empty(AlertLog.NewSince(snapshot.ToArray(), a));
    }

    [Fact]
    public void NewSince_EqualValuedEarlierEvent_IsStillNew()
    {
        // Two raises with the same time, kind and text are two raises: the marker is the instance.
        var first = Event(0);
        var second = Event(0);

        Assert.Equal([second], AlertLog.NewSince([second, first], first));
    }

    [Fact]
    public void NewSince_MarkerPushedOut_ReturnsAll()
    {
        var log = new AlertLog();
        var marker = Event(0);
        log.Add(marker);
        for (var i = 1; i <= 20; i++) log.Add(Event(i));

        var fresh = AlertLog.NewSince(log.Items, marker);

        Assert.Equal(20, fresh.Count);
        Assert.Equal("olay 1", fresh[0].Text.Key);
        Assert.Equal("olay 20", fresh[19].Text.Key);
    }

    [Fact]
    public void TempWarning_RaisesAfterTenSeconds()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 9; i++)
            Assert.False(w.Update(91, 60, 1));
        Assert.True(w.Update(91, 60, 1));
        Assert.True(w.Active);
        Assert.Equal("İşlemci 91° — 10 sn'dir yüksek.", w.Text(91, 60).Render(Lang.Tr));
        Assert.Equal("CPU 91° — too hot for 10 s.", w.Text(91, 60).Render(Lang.En));
    }

    [Fact]
    public void TempWarning_GpuOnlyHot_UsesGpuText()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 10; i++) w.Update(60, 86, 1);
        Assert.True(w.Active);
        Assert.Equal("Ekran kartı 86° — 10 sn'dir yüksek.", w.Text(60, 86).Render(Lang.Tr));
        Assert.Equal("GPU 86° — too hot for 10 s.", w.Text(60, 86).Render(Lang.En));
    }

    [Fact]
    public void TempWarning_NineSecondsThenDip_DoesNotRaise()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 9; i++) w.Update(92, 60, 1);
        Assert.False(w.Update(80, 60, 1));
        for (var i = 0; i < 9; i++) Assert.False(w.Update(92, 60, 1));
        Assert.False(w.Active);
    }

    [Fact]
    public void TempWarning_ClearsBelow85And80()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 10; i++) w.Update(92, 60, 1);
        Assert.True(w.Active);

        Assert.True(w.Update(86, 60, 1));   // still >= 85: stays
        Assert.True(w.Update(70, 80, 1));   // GPU at 80: stays
        Assert.False(w.Update(84, 79, 1));
        Assert.False(w.Active);
    }

    [Fact]
    public void TempWarning_MissingGpuCountsAsCool()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 10; i++) w.Update(92, null, 1);
        Assert.True(w.Active);
        Assert.False(w.Update(70, null, 1));

        var w2 = new TemperatureWarning();
        for (var i = 0; i < 20; i++) Assert.False(w2.Update(null, null, 1));
    }
}
