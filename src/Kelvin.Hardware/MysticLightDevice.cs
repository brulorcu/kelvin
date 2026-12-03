using HidSharp;
using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Hardware;

/// <summary>MSI Mystic Light (HID 1462:7D77). Never throws; on failure reports unavailable and reopens on the next Apply.</summary>
public sealed class MysticLightDevice : IRgbController, IDisposable
{
    private const int VendorId = 0x1462;
    private const int ProductId = 0x7D77;

    private readonly string _backupPath;
    private readonly object _lock = new();
    private HidStream? _stream;
    private bool _disposed;

    public MysticLightDevice(string backupPath)
    {
        _backupPath = backupPath;
        lock (_lock) TryOpen();
    }

    public bool IsAvailable { get { lock (_lock) return _stream != null; } }

    public void Apply(LightEffect effect, Rgb color, int brightness)
    {
        lock (_lock)
        {
            if (!EnsureOpen()) return;
            try
            {
                var current = ReadReport(_stream!);
                Send(_stream!, current, MysticLightPacket.WithMainZone(current, effect, color, brightness));
            }
            catch { Fail(); }
        }
    }

    public void RestoreBackup()
    {
        lock (_lock)
        {
            if (!EnsureOpen()) return;
            try
            {
                if (!File.Exists(_backupPath)) return;
                var backup = File.ReadAllBytes(_backupPath);
                if (backup.Length != MysticLightPacket.Length) return;
                Send(_stream!, ReadReport(_stream!), backup);
            }
            catch { Fail(); }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            Fail();
        }
    }

    private bool EnsureOpen() => !_disposed && (_stream != null || TryOpen());

    private bool TryOpen()
    {
        try
        {
            var device = DeviceList.Local.GetHidDevices(VendorId, ProductId).FirstOrDefault();
            if (device == null) return false;
            var stream = device.Open();
            try
            {
                if (!File.Exists(_backupPath))
                {
                    var current = ReadReport(stream);
                    var dir = Path.GetDirectoryName(_backupPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(_backupPath, current);
                }
            }
            catch
            {
                stream.Dispose();
                return false;
            }
            _stream = stream;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] ReadReport(HidStream stream)
    {
        var buf = new byte[MysticLightPacket.Length];
        buf[0] = 0x52;
        stream.GetFeature(buf);
        return buf;
    }

    // Verified sequence: resend the current state first, then the new state.
    private static void Send(HidStream stream, byte[] current, byte[] next)
    {
        stream.SetFeature(current);
        stream.SetFeature(next);
    }

    private void Fail()
    {
        try { _stream?.Dispose(); } catch { }
        _stream = null;
    }
}
