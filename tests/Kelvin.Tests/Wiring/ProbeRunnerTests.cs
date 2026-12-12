using Kelvin.Core.Hardware;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Wiring;

public class ProbeRunnerTests
{
    private const string CpuFan = "CPU Fan";
    private const string PumpFan = "Pump Fan";

    [Fact]
    public void ProbeRunner_DoneAfterSixSeconds()
    {
        var probe = new ProbeRunner([CpuFan]);

        for (var s = 1; s <= 5; s++)
        {
            probe.Add([new FanReading(CpuFan, 1900, 100)], 1);
            Assert.False(probe.IsDone);
        }

        probe.Add([new FanReading(CpuFan, 1900, 100)], 1);
        Assert.True(probe.IsDone);
        Assert.Equal(ProbeClass.Fan, probe.Result()[CpuFan]);
    }

    [Fact]
    public void ProbeRunner_UsesMaxOfWindow_NotFirstSample()
    {
        var probe = new ProbeRunner([CpuFan]);

        foreach (var rpm in new double[] { 2300, 2900, 3400, 3700, 3850, 3850 })
            probe.Add([new FanReading(CpuFan, rpm, 100)], 1);

        Assert.True(probe.IsDone);
        Assert.Equal(3850, probe.MaxRpm[CpuFan]);
        Assert.Equal(ProbeClass.PumpLike, probe.Result()[CpuFan]);
    }

    [Fact]
    public void ProbeRunner_IgnoresSamplesBeforeWindow()
    {
        var probe = new ProbeRunner([CpuFan]);

        // A pump-like burst before second 4 must not count; the window only sees a fan.
        foreach (var rpm in new double[] { 4000, 4000, 4000, 1900, 1900, 1900 })
            probe.Add([new FanReading(CpuFan, rpm, 100)], 1);

        Assert.Equal(1900, probe.MaxRpm[CpuFan]);
        Assert.Equal(ProbeClass.Fan, probe.Result()[CpuFan]);
    }

    [Fact]
    public void ProbeRunner_NoFiniteSampleInWindow_Unknown()
    {
        var probe = new ProbeRunner([CpuFan, PumpFan]);

        var window = new double?[] { 1900, 1900, 1900, null, double.NaN, double.PositiveInfinity };
        foreach (var rpm in window)
            probe.Add([new FanReading(CpuFan, rpm, 100)], 1);

        Assert.True(probe.IsDone);
        Assert.Null(probe.MaxRpm[CpuFan]);
        Assert.Null(probe.MaxRpm[PumpFan]);
        Assert.Equal(ProbeClass.Unknown, probe.Result()[CpuFan]);
        Assert.Equal(ProbeClass.Unknown, probe.Result()[PumpFan]);
    }

    [Fact]
    public void ProbeRunner_ZeroInWindow_Empty_AndUnlistedChannelIgnored()
    {
        var probe = new ProbeRunner([PumpFan]);

        for (var s = 1; s <= 6; s++)
            probe.Add([new FanReading(PumpFan, 0, 100), new FanReading("System Fan #9", 1200, 100)], 1);

        Assert.Equal(ProbeClass.Empty, probe.Result()[PumpFan]);
        Assert.False(probe.Result().ContainsKey("System Fan #9"));
    }

    [Fact]
    public void ProbeRunner_SamplesAfterDone_AreIgnored()
    {
        var probe = new ProbeRunner([CpuFan]);

        for (var s = 1; s <= 6; s++)
            probe.Add([new FanReading(CpuFan, 1900, 100)], 1);
        probe.Add([new FanReading(CpuFan, 3900, 100)], 1);

        Assert.Equal(1900, probe.MaxRpm[CpuFan]);
        Assert.Equal(ProbeClass.Fan, probe.Result()[CpuFan]);
    }
}
