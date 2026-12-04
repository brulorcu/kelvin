using System.Text.Json;
using System.Text.Json.Serialization;
using Kelvin.Core.Fans;
using Kelvin.Core.Lighting;

namespace Kelvin.Core.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public SettingsStore(string path) => _path = path;

    public AppSettings Load()
    {
        if (!File.Exists(_path)) return AppSettings.CreateDefault();

        try
        {
            var json = File.ReadAllText(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options)
                ?? throw new JsonException("Boş ayar dosyası.");
            return Sanitize(settings);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            MoveToCorrupt();
            return AppSettings.CreateDefault();
        }
    }

    public void Save(AppSettings s)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(_path))!;
        Directory.CreateDirectory(dir);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(s, Options));
        if (File.Exists(_path)) File.Replace(tmp, _path, null);
        else File.Move(tmp, _path);
    }

    /// <summary>Copies the existing settings file to ayarlar.yedek.json (no-op when there is none). Throws on IO failure.</summary>
    public void BackupExisting()
    {
        if (!File.Exists(_path)) return;
        var dir = Path.GetDirectoryName(Path.GetFullPath(_path))!;
        File.Copy(_path, Path.Combine(dir, "ayarlar.yedek.json"), overwrite: true);
    }

    private void MoveToCorrupt()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(_path))!;
        File.Move(_path, Path.Combine(dir, "ayarlar.bozuk.json"), overwrite: true);
    }

    private static AppSettings Sanitize(AppSettings s)
    {
        s.Profiles = (s.Profiles ?? new()).Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name)).ToList();

        foreach (var p in s.Profiles)
        {
            var curves = new Dictionary<string, FanCurve>();
            foreach (var (id, curve) in p.Curves ?? new())
            {
                if (curve?.Points is { Count: > 0 })
                    curves[id] = curve.Sanitized(ChannelRoles.MinPercent(id));
            }
            p.Curves = curves;
            p.PumpPercent = p.PumpPercent < 90 ? 80 : 100;
            p.Light ??= new LightSettings();
            p.Light = p.Light with { Brightness = Math.Clamp(p.Light.Brightness, 0, 10) };
        }

        foreach (var builtIn in BuiltInProfiles.Create())
        {
            if (s.Profiles.All(p => p.Name != builtIn.Name)) s.Profiles.Add(builtIn);
        }

        if (s.Profiles.All(p => p.Name != s.ActiveProfile)) s.ActiveProfile = BuiltInProfiles.Balanced;

        if (s.ColorStops is null || s.ColorStops.Count == 0)
            s.ColorStops = TemperatureColorScale.Default.ToList();

        s.ChannelNames ??= AppSettings.DefaultChannelNames();
        return s;
    }
}
