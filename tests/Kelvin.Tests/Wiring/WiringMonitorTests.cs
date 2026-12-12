using Kelvin.Core.Hardware;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Wiring;

public class WiringMonitorTests
{
    private const string CpuFan = "CPU Fan";
    private const string PumpFan = "Pump Fan";

    private static readonly Dictionary<string, ChannelRole> Roles = new()
    {
        [CpuFan] = ChannelRole.Radiator,
        [PumpFan] = ChannelRole.Pump,
    };

    private static Dictionary<string, double> Commanded(double pump = 100, double cpu = 60) => new()
    {
        [CpuFan] = cpu,
        [PumpFan] = pump,
    };

    private static MonitorResult Tick(WiringMonitor monitor, double? pumpRpm, double cpuRpm = 1200, double pumpCommand = 100) =>
        monitor.Update(
            [new FanReading(CpuFan, cpuRpm, 60), new FanReading(PumpFan, pumpRpm, pumpCommand)],
            Roles, Commanded(pumpCommand), 1);

    [Fact]
    public void Monitor_FanChannelOver2600_SuspectImmediately()
    {
        var monitor = new WiringMonitor();

        var result = Tick(monitor, pumpRpm: 3850, cpuRpm: 2600);

        Assert.Equal([CpuFan], result.Suspects);
        Assert.False(result.PumpStopped);
    }

    [Fact]
    public void Monitor_FanChannelBelow2600_NotSuspect()
    {
        var monitor = new WiringMonitor();

        var result = Tick(monitor, pumpRpm: 3850, cpuRpm: 2599);

        Assert.Empty(result.Suspects);
    }

    [Fact]
    public void Monitor_PumpZeroFiveSeconds_PumpStopped()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 4; s++)
            Assert.False(Tick(monitor, pumpRpm: 0).PumpStopped);

        Assert.True(Tick(monitor, pumpRpm: 0).PumpStopped);
    }

    [Fact]
    public void Monitor_PumpRecovers_ClearsPumpStopped()
    {
        var monitor = new WiringMonitor();
        for (var s = 1; s <= 5; s++) Tick(monitor, pumpRpm: 0);
        Assert.True(Tick(monitor, pumpRpm: 0).PumpStopped);

        Assert.False(Tick(monitor, pumpRpm: 900).PumpStopped);

        // The 5 s count starts over after a recovery.
        for (var s = 1; s <= 4; s++)
            Assert.False(Tick(monitor, pumpRpm: 0).PumpStopped);
    }

    [Fact]
    public void Monitor_SingleZeroReading_DoesNotRaisePumpStopped()
    {
        var monitor = new WiringMonitor();

        foreach (var rpm in new double[] { 3850, 0, 3850, 3850, 0, 3850 })
            Assert.False(Tick(monitor, pumpRpm: rpm).PumpStopped);
    }

    [Fact]
    public void Monitor_NullReading_NeitherResetsNorAdvancesPumpStopped()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 4; s++) Tick(monitor, pumpRpm: 0);
        for (var s = 1; s <= 3; s++)
            Assert.False(Tick(monitor, pumpRpm: null).PumpStopped);

        Assert.True(Tick(monitor, pumpRpm: 0).PumpStopped);
    }

    [Fact]
    public void Monitor_NullReading_KeepsPumpStoppedRaised()
    {
        var monitor = new WiringMonitor();
        for (var s = 1; s <= 5; s++) Tick(monitor, pumpRpm: 0);

        Assert.True(Tick(monitor, pumpRpm: null).PumpStopped);
    }

    [Fact]
    public void Monitor_PumpHeaderFanLikeTenSeconds_Suspect()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 9; s++)
            Assert.Empty(Tick(monitor, pumpRpm: 1945, pumpCommand: 100).Suspects);

        var result = Tick(monitor, pumpRpm: 1945, pumpCommand: 100);
        Assert.Equal([PumpFan], result.Suspects);
        Assert.False(result.PumpStopped);
    }

    [Fact]
    public void Monitor_PumpHeaderLowCommand_NotSuspect()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 15; s++)
            Assert.Empty(Tick(monitor, pumpRpm: 1945, pumpCommand: 50).Suspects);
    }

    [Fact]
    public void Monitor_PumpHeaderPumpLikeRpm_NotSuspect()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 15; s++)
            Assert.Empty(Tick(monitor, pumpRpm: 3100, pumpCommand: 80).Suspects);
    }

    [Fact]
    public void Monitor_PumpHeaderFanLike_InterruptedByPumpRpm_StartsOver()
    {
        var monitor = new WiringMonitor();

        for (var s = 1; s <= 9; s++) Tick(monitor, pumpRpm: 1945);
        Tick(monitor, pumpRpm: 3850);
        for (var s = 1; s <= 9; s++)
            Assert.Empty(Tick(monitor, pumpRpm: 1945).Suspects);

        Assert.Equal([PumpFan], Tick(monitor, pumpRpm: 1945).Suspects);
    }

    [Fact]
    public void Monitor_Reset_ClearsCounters()
    {
        var monitor = new WiringMonitor();
        for (var s = 1; s <= 4; s++) Tick(monitor, pumpRpm: 0);

        monitor.Reset();

        Assert.False(Tick(monitor, pumpRpm: 0).PumpStopped);
    }
}
