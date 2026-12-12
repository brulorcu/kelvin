using System.Text.Json;
using System.Text.Json.Nodes;
using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

/// <summary>Reads a 1.0 settings file (profile list) into the v2 model. Unknown 1.0 fields are ignored.</summary>
public static class SettingsMigration
{
    private const string RadiatorKey = "CPU Fan";
    private const string CaseKey = "System Fan #1";

    /// <summary>A file is v1 when it has no SchemaVersion property. Throws JsonException when it is not a JSON object.</summary>
    public static bool IsV1(string json) => Parse(json)["SchemaVersion"] is null;

    public static AppSettings FromV1(string json)
    {
        var root = Parse(json);
        var profiles = (root["Profiles"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Where(p => p["Name"] is JsonValue)
            .ToList();

        var settings = AppSettings.CreateDefault();

        foreach (var (mode, name) in BuiltInNames)
        {
            var profile = Find(profiles, name);
            var defaults = BuiltInFanModes.Default(mode);
            settings.FanModes[mode] = new FanModeCurves
            {
                Radiator = ReadCurve(profile, RadiatorKey) ?? defaults.Radiator,
                Case = ReadCurve(profile, CaseKey) ?? defaults.Case,
            };
        }

        var activeName = Text(root["ActiveProfile"]);
        var active = Find(profiles, activeName) ?? Find(profiles, "Dengeli");
        settings.FanMode = BuiltInNames.Any(b => b.Name == activeName)
            ? BuiltInNames.First(b => b.Name == activeName).Mode
            : FanMode.Balanced;

        if (active is not null)
        {
            settings.PowerMode = Read(active["PowerMode"], settings.PowerMode);
            settings.PumpPercent = Read(active["PumpPercent"], settings.PumpPercent);
            settings.Light = Read(active["Light"], settings.Light);
        }

        settings.CaseFanSource = Read(root["CaseFanSource"], settings.CaseFanSource);
        settings.MinimizeToTray = Read(root["MinimizeToTray"], settings.MinimizeToTray);
        // ColorStops stay at the v2 defaults and StartWithWindows at false: 1.0's values were
        // never customised and the 2.0 installer removes the startup task.

        settings.ChannelAssignments = new Dictionary<string, ChannelRole>
        {
            [RadiatorKey] = ChannelRoles.LegacyRoleOf(RadiatorKey),
            ["Pump Fan"] = ChannelRoles.LegacyRoleOf("Pump Fan"),
        };
        for (int i = 1; i <= 6; i++)
            settings.ChannelAssignments[$"System Fan #{i}"] = ChannelRoles.LegacyRoleOf($"System Fan #{i}");

        return settings;
    }

    private static readonly (FanMode Mode, string Name)[] BuiltInNames =
    [
        (FanMode.Quiet, "Sessiz"),
        (FanMode.Balanced, "Dengeli"),
        (FanMode.Performance, "Performans"),
    ];

    private static JsonObject Parse(string json) =>
        JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Ayar dosyası bir JSON nesnesi değil.");

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static JsonObject? Find(List<JsonObject> profiles, string? name) =>
        name is null ? null : profiles.FirstOrDefault(p => Text(p["Name"]) == name);

    private static FanCurve? ReadCurve(JsonObject? profile, string channel)
    {
        var points = (profile?["Curves"]?[channel]?["Points"] as JsonArray)?
            .OfType<JsonObject>()
            .Select(p => new CurvePoint(Read(p["TempC"], double.NaN), Read(p["Percent"], double.NaN)))
            .ToList();
        if (points is null || points.Count == 0 || points.Any(p => double.IsNaN(p.TempC) || double.IsNaN(p.Percent)))
            return null;
        return new FanCurve(points);
    }

    /// <summary>Reads a field with the store's JSON rules; a missing or malformed field gives the fallback.</summary>
    private static T Read<T>(JsonNode? node, T fallback)
    {
        if (node is null) return fallback;
        try { return node.Deserialize<T>(SettingsStore.Options) ?? fallback; }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException) { return fallback; }
    }
}
