using Kelvin.Core.Alerts;

namespace Kelvin.Tests.Alerts;

public class AlertTests
{
    [Fact]
    public void Log_NewestFirstCappedAt20()
    {
        var log = new AlertLog();
        var t0 = new DateTime(2026, 12, 12, 10, 0, 0);
        for (var i = 0; i < 25; i++)
            log.Add(new AlertEvent(t0.AddMinutes(i), AlertKind.Temperature, $"olay {i}"));

        Assert.Equal(20, log.Items.Count);
        Assert.Equal("olay 24", log.Items[0].Text);
        Assert.Equal("olay 5", log.Items[19].Text);
    }

    [Fact]
    public void TempWarning_RaisesAfterTenSeconds()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 9; i++)
            Assert.False(w.Update(91, 60, 1));
        Assert.True(w.Update(91, 60, 1));
        Assert.True(w.Active);
        Assert.Equal("İşlemci 91° — 10 sn'dir yüksek.", w.Text(91, 60));
    }

    [Fact]
    public void TempWarning_GpuOnlyHot_UsesGpuText()
    {
        var w = new TemperatureWarning();
        for (var i = 0; i < 10; i++) w.Update(60, 86, 1);
        Assert.True(w.Active);
        Assert.Equal("Ekran kartı 86° — 10 sn'dir yüksek.", w.Text(60, 86));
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
