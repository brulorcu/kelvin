using System.Text.Json;
using System.Text.Json.Serialization;
using Kelvin.Core.Fans;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;

namespace Kelvin.Core.Settings;

public sealed class SettingsStore
{
    internal static readonly JsonSerializerOptions Options = new()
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
            if (SettingsMigration.IsV1(json))
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(_path))!;
                File.Copy(_path, Path.Combine(dir, "ayarlar.v1.json"), overwrite: true);
                var migrated = Sanitize(SettingsMigration.FromV1(json));
                Save(migrated);
                return migrated;
            }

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
        s.SchemaVersion = 2;
        s.Language = Languages.Normalize(s.Language);

        var modes = new Dictionary<FanMode, FanModeCurves>();
        foreach (var mode in Enum.GetValues<FanMode>())
        {
            var defaults = BuiltInFanModes.Default(mode);
            s.FanModes ??= new();
            s.FanModes.TryGetValue(mode, out var saved);
            modes[mode] = new FanModeCurves
            {
                Radiator = SanitizeCurve(saved?.Radiator, defaults.Radiator, ChannelRole.Radiator),
                Case = SanitizeCurve(saved?.Case, defaults.Case, ChannelRole.Case),
            };
        }
        s.FanModes = modes;

        s.PumpPercent = s.PumpPercent < 90 ? 80 : 100;
        s.Light ??= new LightSettings();
        s.Light = s.Light with { Brightness = Math.Clamp(s.Light.Brightness, 0, 10) };

        // Invalid stops would leave the light stuck; the spec requires exactly 3 valid ones.
        if (s.ColorStops is null || s.ColorStops.Any(stop => stop is null) || ColorZones.Validate(s.ColorStops) is not null)
            s.ColorStops = ColorZones.DefaultStops.ToList();

        return s;
    }

    private static FanCurve SanitizeCurve(FanCurve? saved, FanCurve fallback, ChannelRole role) =>
        saved?.Points is { Count: > 0 } ? saved.Sanitized(ChannelRoles.MinPercent(role)) : fallback;
}
