using Kelvin.Core.Fans;

namespace Kelvin.Tests.Fans;

public class ExponentialAverageTests
{
    [Fact]
    public void Ema_FirstSampleIsValue()
    {
        var ema = new ExponentialAverage(15);
        Assert.Null(ema.Value);
        Assert.Equal(60, ema.Add(60, 1));
        Assert.Equal(60, ema.Value);
    }

    [Fact]
    public void Ema_StepResponse_ReachesAbout63PercentAfterOneTau()
    {
        var ema = new ExponentialAverage(15);
        ema.Add(60, 1);
        double v = 0;
        for (var i = 0; i < 15; i++) v = ema.Add(70, 1);
        Assert.InRange(v, 66.0, 66.6);
    }

    [Fact]
    public void Ema_TenDegreeOneSecondSpike_MovesFanTempLessThan1C()
    {
        var ema = new ExponentialAverage(15);
        ema.Add(60, 1);
        var spiked = ema.Add(70, 1);
        Assert.True(spiked - 60 < 1.0);
        var after = ema.Add(60, 1);
        Assert.True(after - 60 < 1.0);
    }

    [Fact]
    public void Ema_ZeroSeconds_ReturnsCurrent()
    {
        var ema = new ExponentialAverage(15);
        ema.Add(60, 1);
        Assert.Equal(60, ema.Add(90, 0));
        Assert.Equal(60, ema.Add(90, -1));
    }

    [Fact]
    public void Ema_Reset_ForgetsValue()
    {
        var ema = new ExponentialAverage(15);
        ema.Add(60, 1);
        ema.Reset();
        Assert.Null(ema.Value);
        Assert.Equal(90, ema.Add(90, 1));
    }

    [Fact]
    public void Ema_TimeConstant_CanChangeLive()
    {
        var ema = new ExponentialAverage(15);
        ema.Add(60, 1);
        ema.TimeConstantSeconds = 6;
        var v = ema.Add(70, 1);
        Assert.Equal(60 + 10 * (1 - Math.Exp(-1.0 / 6)), v, 9);
    }
}
