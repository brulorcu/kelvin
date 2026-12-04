using Kelvin.Core.Hardware;
using LibreHardwareMonitor.Hardware;

namespace Kelvin.Hardware;

/// <summary>Single LibreHardwareMonitor <see cref="Computer"/> exposing sensors and SuperIO fan control.</summary>
public sealed class LhmHardware : ISensorSource, IFanController, IDisposable
{
    private readonly Computer _computer;
    private readonly List<IHardware> _superIo = new();
    private readonly Dictionary<string, ISensor> _controls = new();
    private readonly object _gate = new();
    private bool _disposed;

    public LhmHardware()
    {
        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true };
        try
        {
            _computer.Open();
            foreach (var board in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Motherboard))
                foreach (var sub in board.SubHardware.Where(s => s.HardwareType == HardwareType.SuperIO))
                {
                    _superIo.Add(sub);
                    foreach (var s in sub.Sensors.Where(s => s.SensorType == SensorType.Control && s.Control != null))
                        _controls.TryAdd(s.Name, s);
                }
        }
        catch
        {
            try { _computer.Close(); } catch { /* keep the original failure */ }
            throw;
        }
        Channels = _controls.Keys.ToList();
    }

    public IReadOnlyList<string> Channels { get; }

    public SensorSnapshot Read()
    {
        lock (_gate)
        {
            if (_disposed) return new SensorSnapshot(null, null, null, null, [], []);
            try
            {
                foreach (var h in _computer.Hardware) UpdateRecursive(h);

                var cpu = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
                var gpu = _computer.Hardware.FirstOrDefault(h =>
                    h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel);

                var fans = Channels.Select(id => new FanReading(id, SuperIoFanRpm(id), Value(_controls[id]))).ToList();
                var gpuFans = gpu == null
                    ? new List<FanReading>()
                    : gpu.Sensors.Where(s => s.SensorType == SensorType.Fan)
                        .Select(f => new FanReading(f.Name, Value(f), GpuFanPercent(gpu, f.Name))).ToList();

                return new SensorSnapshot(
                    SensorValues.Temperature(Raw(cpu, SensorType.Temperature, "Core (Tctl/Tdie)")),
                    SensorValues.Temperature(Raw(gpu, SensorType.Temperature, "GPU Core")),
                    Find(cpu, SensorType.Load, "CPU Total"),
                    Find(gpu, SensorType.Load, "GPU Core"),
                    fans, gpuFans);
            }
            catch
            {
                return new SensorSnapshot(null, null, null, null, [], []);
            }
        }
    }

    public void Set(string channelId, double percent)
    {
        lock (_gate)
        {
            if (!_controls.TryGetValue(channelId, out var sensor))
                throw new ArgumentException($"Unknown fan channel: {channelId}", nameof(channelId));
            if (_disposed) return;
            var clamped = double.IsNaN(percent) ? 100 : Math.Clamp(percent, 0, 100);
            sensor.Control!.SetSoftware((float)clamped);
        }
    }

    public void ReleaseAll()
    {
        lock (_gate)
        {
            foreach (var sensor in _controls.Values)
            {
                try { sensor.Control?.SetDefault(); } catch { /* keep releasing the rest */ }
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            ReleaseAll();
            _disposed = true;
            _computer.Close();
        }
    }

    private double? SuperIoFanRpm(string id)
    {
        foreach (var hw in _superIo)
        {
            var fan = hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Fan && s.Name == id);
            if (fan != null) return Value(fan);
        }
        return null;
    }

    private static double? GpuFanPercent(IHardware gpu, string fanName)
    {
        // "GPU Fan 1" -> control sensor of the same name
        var ctl = gpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Control && s.Name == fanName);
        return ctl == null ? null : Value(ctl);
    }

    private static double? Find(IHardware? hw, SensorType type, string name) =>
        hw == null ? null : Value(hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name));

    private static float? Raw(IHardware? hw, SensorType type, string name) =>
        hw?.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value;

    private static double? Value(ISensor? s) =>
        s?.Value is float v && !float.IsNaN(v) ? v : null;

    private static void UpdateRecursive(IHardware hw)
    {
        hw.Update();
        foreach (var sub in hw.SubHardware) UpdateRecursive(sub);
    }
}
