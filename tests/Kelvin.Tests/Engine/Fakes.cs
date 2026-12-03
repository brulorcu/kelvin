using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Engine;

internal sealed class FakeSensors : ISensorSource
{
    public double? Cpu { get; set; } = 60;
    public double? Gpu { get; set; } = 50;
    public Dictionary<string, double?> Rpm { get; } = new();
    public Dictionary<string, double?> Percent { get; } = new();
    public bool Throw { get; set; }

    public SensorSnapshot Read()
    {
        if (Throw) throw new InvalidOperationException("sensor read failed");
        var fans = Rpm.Keys.Union(Percent.Keys)
            .Select(id => new FanReading(id, Rpm.GetValueOrDefault(id), Percent.GetValueOrDefault(id)))
            .ToList();
        return new SensorSnapshot(Cpu, Gpu, 10, 5, fans, []);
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

    public void Apply(LightEffect effect, Rgb color, int brightness)
    {
        ApplyCount++;
        if (Throw) throw new InvalidOperationException("hid failed");
        LastApplied = (effect, color, brightness);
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
