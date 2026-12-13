using System.Text.Json;
using System.Text.Json.Serialization;
using Kelvin.Core.Lighting;

namespace Kelvin.Core.Settings;

public enum CaseFanSource { MaxCpuGpu, CpuOnly }

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;
    public FanMode FanMode { get; set; } = FanMode.Balanced;
    public PowerMode PowerMode { get; set; } = PowerMode.Balanced;
    public Dictionary<FanMode, FanModeCurves> FanModes { get; set; } = BuiltInFanModes.CreateAll();
    public int PumpPercent { get; set; } = 100;
    public LightSettings Light { get; set; } = new();
    public List<ColorStop> ColorStops { get; set; } = ColorZones.DefaultStops.ToList();

    /// <summary>Saved header-to-role wiring; null means nothing has been saved yet.</summary>
    public Dictionary<string, ChannelRole>? ChannelAssignments { get; set; }

    public CaseFanSource CaseFanSource { get; set; } = CaseFanSource.MaxCpuGpu;
    public ResponseSpeed Response { get; set; } = ResponseSpeed.Normal;
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>The language shown: "tr" or "en"; null follows the Windows display language. A value of the wrong
    /// type reads as null instead of making the whole file unreadable.</summary>
    [JsonConverter(typeof(LenientStringConverter))]
    public string? Language { get; set; }

    public static AppSettings CreateDefault() => new();
}

/// <summary>Reads a JSON string as is and any other token (number, object, array) as null.</summary>
internal sealed class LenientStringConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return reader.GetString();
        reader.Skip();
        return null;
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(value);
    }
}
