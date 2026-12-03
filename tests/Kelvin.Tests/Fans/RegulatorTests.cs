using Kelvin.Core.Fans;

namespace Kelvin.Tests.Fans;

public class RegulatorTests
{
    private static FanCurve Curve() => new([new(50, 20), new(90, 100)]);

    [Fact]
    public void RollingAverage_SlidesWindow()
    {
        var avg = new RollingAverage(5);
        foreach (var v in new[] { 60, 60, 60, 60.0 }) avg.Add(v);
        Assert.Equal(62, avg.Add(70), 3);
        Assert.Equal(64, avg.Add(70), 3);
    }

    [Fact]
    public void RollingAverage_PartialWindow_AveragesWhatItHas() =>
        Assert.Equal(60, new RollingAverage(5).Add(60), 3);

    [Fact]
    public void Hysteresis_HoldsWithinBand_ThenFollowsDown()
    {
        var h = new HysteresisFilter(3);
        Assert.Equal(70, h.Apply(70));
        Assert.Equal(70, h.Apply(68));
        Assert.Equal(69, h.Apply(66));
    }

    [Fact]
    public void Hysteresis_RisesImmediately()
    {
        var h = new HysteresisFilter(3);
        h.Apply(70);
        Assert.Equal(75, h.Apply(75));
    }

    [Fact]
    public void Ramp_LimitsStepBothDirections()
    {
        Assert.Equal(55, Ramp.Step(50, 80, 1));
        Assert.Equal(80, Ramp.Step(78, 80, 1));
        Assert.Equal(45, Ramp.Step(50, 20, 1));
        Assert.Equal(20, Ramp.Step(22, 20, 1));
        Assert.Equal(60, Ramp.Step(50, 80, 2));
    }

    [Fact]
    public void Regulator_StartsAtMin_AndRamps()
    {
        var r = new ChannelRegulator(Curve(), 20);
        Assert.Equal(20, r.Current);
        r.Reset(20);
        Assert.Equal(25, r.Update(90, 1));
        Assert.Equal(25, r.Current);
    }

    [Fact]
    public void Regulator_AppliesMinPercent()
    {
        var r = new ChannelRegulator(Curve(), 40);
        r.Reset(40);
        Assert.Equal(40, r.Update(50, 1));
    }

    [Fact]
    public void Regulator_Reset_SetsCurrentAndReseedsHysteresis()
    {
        var r = new ChannelRegulator(Curve(), 20);
        r.Reset(100);
        Assert.Equal(100, r.Current);
        r.Update(90, 1);
        r.Reset(20);
        // hysteresis re-seeded: 50 C is taken as-is, not held at 90
        Assert.Equal(20, r.Update(50, 1));
    }

    [Fact]
    public void Regulator_CurveSetter_KeepsCurrent()
    {
        var r = new ChannelRegulator(Curve(), 20);
        r.Reset(60);
        r.Curve = new FanCurve([new(50, 100), new(90, 100)]);
        Assert.Equal(60, r.Current);
        Assert.Equal(65, r.Update(60, 1));
    }
}
