using Kelvin.Core.Fans;

namespace Kelvin.Tests.Fans;

public class RegulatorTests
{
    private static FanCurve Curve() => new([new(50, 20), new(90, 100)]);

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
    public void Ramp_UpFiveDownTwo()
    {
        Assert.Equal(55, Ramp.Step(50, 100, 1));
        Assert.Equal(48, Ramp.Step(50, 0, 1));
        Assert.Equal(80, Ramp.Step(78, 80, 1));
        Assert.Equal(20, Ramp.Step(21, 20, 1));
        Assert.Equal(60, Ramp.Step(50, 80, 2));
        Assert.Equal(46, Ramp.Step(50, 0, 2));
    }

    [Fact]
    public void Regulator_FallsAtMostTwoPercentPerSecond()
    {
        var r = new ChannelRegulator(Curve(), 20);
        r.Reset(100);
        var prev = r.Current;
        for (var i = 0; i < 10; i++)
        {
            var now = r.Update(30, 1);
            Assert.True(prev - now <= 2.0 + 1e-9);
            prev = now;
        }
        Assert.Equal(80, prev, 6);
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
