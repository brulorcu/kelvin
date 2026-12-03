using Kelvin.Core.Safety;

namespace Kelvin.Tests.Safety;

public class SafetyMonitorTests
{
    private static SafetyMonitor InEmergency()
    {
        var m = new SafetyMonitor();
        for (int i = 0; i < 3; i++) m.Update(95, 60, 1);
        return m;
    }

    [Fact]
    public void Cpu95For3Seconds_TriggersEmergency()
    {
        var m = new SafetyMonitor();
        Assert.False(m.Update(95, 60, 1).Emergency);
        Assert.False(m.Update(95, 60, 1).Emergency);
        Assert.True(m.Update(95, 60, 1).Emergency);
    }

    [Fact]
    public void Cpu95BriefSpike_DoesNotTrigger()
    {
        var m = new SafetyMonitor();
        foreach (var t in new double[] { 95, 95, 90, 95 })
            Assert.False(m.Update(t, 60, 1).Emergency);
    }

    [Fact]
    public void Emergency_ReleasesOnlyBelowBothReleaseTemps()
    {
        var m = InEmergency();
        Assert.True(m.Update(90, 70, 1).Emergency);
        Assert.True(m.Update(87, 81, 1).Emergency);
        Assert.False(m.Update(87, 79, 1).Emergency);
    }

    [Fact]
    public void Gpu88For3Seconds_TriggersEmergency()
    {
        var m = new SafetyMonitor();
        Assert.False(m.Update(60, 88, 1).Emergency);
        Assert.False(m.Update(60, 88, 1).Emergency);
        Assert.True(m.Update(60, 88, 1).Emergency);
    }

    [Fact]
    public void CpuMissing3Ticks_SetsCpuLost()
    {
        var m = new SafetyMonitor();
        Assert.False(m.Update(null, 60, 1).CpuLost);
        Assert.False(m.Update(null, 60, 1).CpuLost);
        Assert.True(m.Update(null, 60, 1).CpuLost);
        Assert.False(m.Update(60, 60, 1).CpuLost);
    }

    [Fact]
    public void GpuMissing3Ticks_SetsGpuLostOnly()
    {
        var m = new SafetyMonitor();
        SafetyState s = default!;
        for (int i = 0; i < 3; i++) s = m.Update(60, double.NaN, 1);
        Assert.True(s.GpuLost);
        Assert.False(s.CpuLost);
        Assert.False(s.Emergency);
    }

    [Fact]
    public void MissingGpuDuringEmergency_ReleasesWhenCpuCool_ButMissingCpuKeepsIt()
    {
        var m = InEmergency();
        Assert.True(m.Update(null, 60, 1).Emergency);
        Assert.False(m.Update(80, null, 1).Emergency);
    }
}
