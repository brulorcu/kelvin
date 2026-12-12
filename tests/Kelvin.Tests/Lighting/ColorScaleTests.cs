using Kelvin.Core.Lighting;

namespace Kelvin.Tests.Lighting;

public class ColorScaleTests
{
    // The algorithm tests below use fixed 1.0 stops so they stay independent of the shipped defaults.
    private static TemperatureColorScale Default() => new(
    [
        new(55, new Rgb(0, 0, 255)),
        new(70, new Rgb(255, 180, 0)),
        new(85, new Rgb(255, 0, 0)),
    ]);

    [Fact]
    public void Default_HasExpectedStops()
    {
        var d = TemperatureColorScale.Default;
        Assert.Equal(3, d.Count);
        Assert.Equal(new ColorStop(65, new Rgb(0x3B, 0x82, 0xF6)), d[0]);
        Assert.Equal(new ColorStop(75, new Rgb(0xFA, 0xCC, 0x15)), d[1]);
        Assert.Equal(new ColorStop(85, new Rgb(0xEF, 0x44, 0x44)), d[2]);
    }

    [Fact]
    public void Evaluate_BelowFirstStop_ReturnsFirstColor() => Assert.Equal(new Rgb(0, 0, 255), Default().Evaluate(40));

    [Fact]
    public void Evaluate_AtFirstStop_ReturnsExactColor() => Assert.Equal(new Rgb(0, 0, 255), Default().Evaluate(55));

    [Fact]
    public void Evaluate_AtMiddleStop_ReturnsExactColor() => Assert.Equal(new Rgb(255, 180, 0), Default().Evaluate(70));

    [Fact]
    public void Evaluate_AtLastStop_ReturnsExactColor() => Assert.Equal(new Rgb(255, 0, 0), Default().Evaluate(85));

    [Fact]
    public void Evaluate_AboveLastStop_ReturnsLastColor() => Assert.Equal(new Rgb(255, 0, 0), Default().Evaluate(95));

    [Fact]
    public void Evaluate_BetweenStops_InterpolatesHue() =>
        Assert.InRange(Default().Evaluate(62.5).Hue, 139, 143);

    [Fact]
    public void Evaluate_UnsortedStops_AreSorted()
    {
        var s = new TemperatureColorScale([new(85, new Rgb(255, 0, 0)), new(55, new Rgb(0, 0, 255))]);
        Assert.Equal(new Rgb(0, 0, 255), s.Evaluate(10));
        Assert.Equal(new Rgb(255, 0, 0), s.Evaluate(90));
    }

    [Fact]
    public void Constructor_NoStops_Throws() =>
        Assert.Throws<ArgumentException>(() => new TemperatureColorScale([]));

    [Fact]
    public void Constructor_NullStops_Throws() =>
        Assert.Throws<ArgumentException>(() => new TemperatureColorScale(null!));

    [Fact]
    public void Evaluate_SingleStop_ReturnsThatColor() =>
        Assert.Equal(new Rgb(1, 2, 3), new TemperatureColorScale([new(50, new Rgb(1, 2, 3))]).Evaluate(99));

    [Theory]
    [InlineData(255, 0, 0, 0)]
    [InlineData(0, 255, 0, 120)]
    [InlineData(0, 0, 255, 240)]
    [InlineData(128, 128, 128, 0)]
    [InlineData(0, 0, 0, 0)]
    public void Hue_KnownColors(byte r, byte g, byte b, double expected) =>
        Assert.Equal(expected, new Rgb(r, g, b).Hue, 6);

    [Fact]
    public void Hue_StaysInRange()
    {
        var h = new Rgb(255, 0, 10).Hue;
        Assert.InRange(h, 0, 359.999);
    }

    [Fact]
    public void ShouldSend_SmallChange_False() =>
        Assert.False(TemperatureColorScale.ShouldSend(new(0, 0, 255), new(0, 10, 255)));

    [Fact]
    public void ShouldSend_LargeChange_True() =>
        Assert.True(TemperatureColorScale.ShouldSend(new(0, 0, 255), new(0, 128, 255)));

    [Fact]
    public void ShouldSend_IdenticalColors_False() =>
        Assert.False(TemperatureColorScale.ShouldSend(new(10, 20, 30), new(10, 20, 30)));

    [Fact]
    public void ShouldSend_BlackToColor_True() =>
        Assert.True(TemperatureColorScale.ShouldSend(new(0, 0, 0), new(0, 0, 255)));

    [Fact]
    public void ShouldSend_HueDiffIsCircular()
    {
        // ~359 deg vs ~1 deg: circular difference ~2, below default 4.
        Assert.False(TemperatureColorScale.ShouldSend(new(255, 0, 4), new(255, 4, 0)));
        // ~350 deg vs ~10 deg: circular difference 20.
        Assert.True(TemperatureColorScale.ShouldSend(new(255, 0, 43), new(255, 43, 0)));
    }

    [Fact]
    public void ShouldSend_SaturationChange_True() =>
        Assert.True(TemperatureColorScale.ShouldSend(new(255, 0, 0), new(255, 128, 128)));

    [Fact]
    public void ShouldSend_CustomMinHueDelta()
    {
        var a = new Rgb(255, 0, 0);
        var b = new Rgb(255, 30, 0); // ~7 deg
        Assert.False(TemperatureColorScale.ShouldSend(a, b, 10));
        Assert.True(TemperatureColorScale.ShouldSend(a, b, 5));
    }
}
