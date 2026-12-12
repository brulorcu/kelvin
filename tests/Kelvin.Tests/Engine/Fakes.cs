using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Engine;

internal sealed class FakeSensors(FakeFans? fans = null) : ISensorSource
{
    /// <summary>The percent a channel is assumed to run at before Kelvin commands it (BIOS control).</summary>
    public const double BiosPercent = 50;

    public double? Cpu { get; set; } = 60;
    public double? Gpu { get; set; } = 50;
    public Dictionary<string, double?> Rpm { get; } = new();
    public Dictionary<string, double?> Percent { get; } = new();
    public bool Throw { get; set; }

    /// <summary>
    /// When set (and the sensors know the fans), the RPM of every fan channel is modelled from the
    /// percent last commanded to it, so tests can describe what is physically plugged into each header.
    /// </summary>
    public Func<string, double, double?>? RpmFor { get; set; }

    public SensorSnapshot Read()
    {
        if (Throw) throw new InvalidOperationException("sensor read failed");
        var modelled = RpmFor is not null && fans is not null ? fans.Channels : [];
        var fanReadings = modelled.Union(Rpm.Keys).Union(Percent.Keys)
            .Select(id => new FanReading(id, RpmOf(id), Percent.GetValueOrDefault(id)))
            .ToList();
        return new SensorSnapshot(Cpu, Gpu, 10, 5, fanReadings, []);
    }

    private double? RpmOf(string id)
    {
        if (RpmFor is null || fans is null || !fans.Channels.Contains(id)) return Rpm.GetValueOrDefault(id);
        return RpmFor(id, fans.Last.TryGetValue(id, out var commanded) ? commanded : BiosPercent);
    }
}

internal sealed class FakeFans : IFanController
{
    public FakeFans(params string[] channels) => Channels = channels;

    public IReadOnlyList<string> Channels { get; }

    /// <summary>Every Set call in order.</summary>
    public List<(string Id, double Percent)> Calls { get; } = new();
    public Dictionary<string, double> Last { get; } = new();
    public HashSet<string> Failing { get; } = new();
    public int ReleaseCount { get; private set; }

    public void Set(string channelId, double percent)
    {
        Calls.Add((channelId, percent));
        if (Failing.Contains(channelId)) throw new InvalidOperationException("set failed");
        Last[channelId] = percent;
    }

    public void ReleaseAll() => ReleaseCount++;
}

internal sealed class FakeRgb : IRgbController
{
    public bool IsAvailable { get; set; } = true;
    public bool Throw { get; set; }
    public int ApplyCount { get; private set; }
    public int RestoreCount { get; private set; }
    public (LightEffect Effect, Rgb Color, int Brightness)? LastApplied { get; private set; }
    /// <summary>Every successful Apply in order.</summary>
    public List<(LightEffect Effect, Rgb Color, int Brightness)> Applied { get; } = new();

    public void Apply(LightEffect effect, Rgb color, int brightness)
    {
        ApplyCount++;
        if (Throw) throw new InvalidOperationException("hid failed");
        LastApplied = (effect, color, brightness);
        Applied.Add((effect, color, brightness));
    }

    public void RestoreBackup() => RestoreCount++;
}

internal sealed class FakePower : IPowerModeService
{
    public List<PowerMode> Calls { get; } = new();

    public bool TrySet(PowerMode mode)
    {
        Calls.Add(mode);
        return true;
    }
}
