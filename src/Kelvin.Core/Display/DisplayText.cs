using System.Globalization;
using Kelvin.Core.Alerts;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Display;

/// <summary>The dashboard's texts and colours, kept pure so they can be tested without WPF. Texts come from
/// <see cref="Strings"/> in the given language.</summary>
public static class DisplayText
{
    private const string None = "—";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>The header's chip: <c>CPU Fan</c> → <c>CPU_FAN</c>, <c>Pump Fan</c> → <c>PUMP_FAN</c>, <c>System Fan #n</c> → <c>SYS_FANn</c>.</summary>
    public static string ChipOf(string id)
    {
        const string system = "System Fan #";
        if (id.StartsWith(system, StringComparison.Ordinal)) return "SYS_FAN" + id[system.Length..];
        return id.Replace(' ', '_').Replace("#", "").ToUpperInvariant();
    }

    /// <summary>The colour name of a zone whose stop still has one of the default colours, otherwise <c>BÖLGE n</c>.</summary>
    public static string ZoneName(int zone, IReadOnlyList<ColorStop> stops, Lang lang) =>
        DefaultColorName(zone, stops, lang) ?? Strings.Format(lang, "zone_n", zone + 1);

    /// <summary>The gauge caption: <c>SARI BÖLGE</c>, or <c>BÖLGE n</c> for a user colour; empty without a zone.</summary>
    public static string ZoneCaption(int? zone, IReadOnlyList<ColorStop> stops, Lang lang)
    {
        if (zone is not int z) return "";
        return DefaultColorName(z, stops, lang) is { } name
            ? Strings.Format(lang, "zone_caption", name)
            : Strings.Format(lang, "zone_n", z + 1);
    }

    private static string? DefaultColorName(int zone, IReadOnlyList<ColorStop> stops, Lang lang)
    {
        if (zone < 0 || zone >= stops.Count) return null;
        var color = stops[zone].Color;
        var defaults = ColorZones.DefaultStops;
        if (color == defaults[0].Color) return Strings.Get(lang, "zone_blue");
        if (color == defaults[1].Color) return Strings.Get(lang, "zone_yellow");
        if (color == defaults[2].Color) return Strings.Get(lang, "zone_red");
        return null;
    }

    /// <summary>The ring colour: the colour on the LEDs, else the zone's colour; null when neither is known (invalid stops).</summary>
    public static Rgb? RingColor(Rgb? light, int? zone, IReadOnlyList<ColorStop> stops)
    {
        if (light is { } l) return l;
        if (zone is not int z || ColorZones.Validate(stops) is not null) return null;
        return new ColorZones(stops).ColorOf(z);
    }

    public static string GaugeText(double? fanC) => fanC is double t ? $"{Num(t)}°" : None;

    public static string GaugeSubText(double? rawC, double? load, Lang lang) =>
        Strings.Format(lang, "gauge_sub", rawC is double t ? Num(t) + "°" : None, load is double l ? Percent(l, lang) : None);

    public static string FanModeLabel(FanMode mode, Lang lang) => mode switch
    {
        FanMode.Quiet => Strings.Get(lang, "fan_quiet"),
        FanMode.Balanced => Strings.Get(lang, "fan_balanced"),
        FanMode.Performance => Strings.Get(lang, "fan_performance"),
        _ => mode.ToString().ToUpperInvariant(),
    };

    /// <summary>The fan mode in running text (tray menu, the Fans page's "Düzenlenen").</summary>
    public static string FanModeName(FanMode mode, Lang lang) => mode switch
    {
        FanMode.Quiet => Strings.Get(lang, "fan_quiet_name"),
        FanMode.Balanced => Strings.Get(lang, "fan_balanced_name"),
        FanMode.Performance => Strings.Get(lang, "fan_performance_name"),
        _ => mode.ToString(),
    };

    public static string PowerModeLabel(PowerMode mode, Lang lang) => mode switch
    {
        PowerMode.Efficiency => Strings.Get(lang, "power_efficiency"),
        PowerMode.Balanced => Strings.Get(lang, "power_balanced"),
        PowerMode.Performance => Strings.Get(lang, "power_performance"),
        _ => mode.ToString().ToUpperInvariant(),
    };

    /// <summary>The power mode in running text (tray menu and tooltip).</summary>
    public static string PowerModeName(PowerMode mode, Lang lang) => mode switch
    {
        PowerMode.Efficiency => Strings.Get(lang, "power_efficiency_name"),
        PowerMode.Balanced => Strings.Get(lang, "power_balanced_name"),
        PowerMode.Performance => Strings.Get(lang, "power_performance_name"),
        _ => mode.ToString(),
    };

    public static string Header(FanMode fan, PowerMode power, Lang lang) =>
        Strings.Format(lang, "header", FanModeLabel(fan, lang), PowerModeLabel(power, lang));

    /// <summary><c>%48</c> in Turkish, <c>48%</c> in English.</summary>
    public static string Percent(double value, Lang lang) => Strings.Format(lang, "percent", Num(value));

    public static string Rpm(double? rpm) => $"{(rpm is double r ? Num(r) : None)} rpm";

    /// <summary>The name of a header role (role combos, fan rows).</summary>
    public static string RoleName(ChannelRole role, Lang lang) => role switch
    {
        ChannelRole.Radiator => Strings.Get(lang, "role_radiator"),
        ChannelRole.Pump => Strings.Get(lang, "role_pump"),
        ChannelRole.Case => Strings.Get(lang, "role_case"),
        _ => Strings.Get(lang, "role_empty"),
    };

    /// <summary>Held at or above the pump minimum: the role is Pump, or the last probe saw a pump on the header.</summary>
    public static bool IsPumpProtected(ChannelState channel) =>
        channel.Role == ChannelRole.Pump || channel.Probe == ProbeClass.PumpLike;

    public static string AlertLine(AlertEvent alert, Lang lang) =>
        $"{alert.At.ToString("HH:mm", Invariant)}  {alert.Text.Render(lang)}";

    public static string AlertLabel(AlertKind kind, Lang lang) => kind switch
    {
        AlertKind.Cable => Strings.Get(lang, "alert_cable"),
        AlertKind.PumpStopped => Strings.Get(lang, "alert_pump_stopped"),
        AlertKind.Temperature => Strings.Get(lang, "alert_temperature"),
        AlertKind.Emergency => Strings.Get(lang, "alert_emergency"),
        AlertKind.FirstRun => Strings.Get(lang, "alert_first_run"),
        AlertKind.ProbeFailed => Strings.Get(lang, "alert_probe"),
        _ => kind.ToString().ToUpperInvariant(),
    };

    /// <summary>What the last probe saw on a header, as the Fans page shows it; <c>?</c> before the first probe.</summary>
    public static string ProbeLabel(ProbeClass? probe, Lang lang) => probe switch
    {
        ProbeClass.PumpLike => Strings.Get(lang, "probe_pump"),
        ProbeClass.Fan => Strings.Get(lang, "probe_fan"),
        ProbeClass.Empty => Strings.Get(lang, "probe_empty"),
        _ => Strings.Get(lang, "probe_unknown"),
    };

    /// <summary>The dashboard lists a managed header that spins, plus any pump-protected header (a stopped pump
    /// must stay visible). Empty headers at 0 rpm stay on the Fans page only.</summary>
    public static bool ShowOnDashboard(ChannelState channel) =>
        channel.Managed && (IsPumpProtected(channel) || channel.Rpm is double rpm && double.IsFinite(rpm) && rpm > 0);

    /// <summary>The Fans page lists a header that spins or whose role is not Empty.</summary>
    public static bool ShowOnFansPage(ChannelState channel) =>
        channel.Role != ChannelRole.Empty || channel.Rpm is double rpm && double.IsFinite(rpm) && rpm > 0;

    /// <summary>The "BOŞ GİRİŞLER" block: a header the probe saw empty that the main list leaves out, so it can still
    /// be given a role (spec §6) and a header saved as Boş does not vanish.</summary>
    public static bool ShowAsEmptyHeader(ChannelState channel) =>
        channel.Probe == ProbeClass.Empty && !ShowOnFansPage(channel);

    /// <summary>The muted line under a role combo when the header runs with another role than the one shown
    /// (mid-KABLO: the saved role vs. the decision's); null when they agree.</summary>
    public static string? RunningNote(ChannelRole shown, ChannelRole run, Lang lang) =>
        shown == run ? null : Strings.Format(lang, "role_running", RoleName(run, lang));

    /// <summary>The role a header's combo shows: the saved role, else the decision's, else the run role.</summary>
    public static ChannelRole ShownRole(string id, IReadOnlyDictionary<string, ChannelRole>? saved,
        IReadOnlyDictionary<string, ChannelRole> effective, ChannelRole runRole) =>
        saved is not null && saved.TryGetValue(id, out var s) ? s
        : effective.TryGetValue(id, out var e) ? e
        : runRole;

    /// <summary>What "Doğru, kaydet" saves: the decision's roles (Empty left out), which replace the user's manual choices.</summary>
    public static string ProposalText(IReadOnlyDictionary<string, ChannelRole> effective, Lang lang) =>
        Strings.Format(lang, "wiring_proposal", string.Join(" · ", effective
            .Where(r => r.Value != ChannelRole.Empty)
            .Select(r => (Chip: ChipOf(r.Key), r.Value))
            .OrderBy(r => r.Chip, StringComparer.Ordinal)
            .Select(r => $"{r.Chip} → {RoleName(r.Value, lang)}")));

    /// <summary>The curve editor's marker, as the engine picks the fan temperature: the CPU for the radiator; for the
    /// case the higher of CPU and GPU when <paramref name="source"/> says so. Null without a CPU value (the fans hold).</summary>
    public static double? CurveMarkerC(ChannelRole curve, CaseFanSource source, double? cpuFanC, double? gpuFanC)
    {
        if (cpuFanC is not double cpu) return null;
        return curve == ChannelRole.Case && source == CaseFanSource.MaxCpuGpu && gpuFanC is double gpu
            ? Math.Max(cpu, gpu)
            : cpu;
    }

    /// <summary>The tray tooltip: the most important active warning, otherwise the CPU temperature and the two modes.
    /// <paramref name="s"/> is null until the engine's first tick (and stays null when the hardware is unreachable).</summary>
    public static string Tooltip(EngineState? s, Phrase? hardwareFault, Lang lang)
    {
        if (hardwareFault is not null) return Strings.Format(lang, "tray_warning", hardwareFault.Render(lang));
        if (s is null) return "Kelvin";
        if (s.PumpStopped) return Strings.Format(lang, "tray_warning", Strings.Get(lang, "tray_pump_stopped"));
        if (s.Wiring.CableWarning) return Strings.Format(lang, "tray_warning", Strings.Get(lang, "tray_cable"));
        if (s.Safety.Emergency) return Strings.Format(lang, "tray_warning", Strings.Get(lang, "tray_emergency"));
        if (s.Safety.CpuLost) return Strings.Format(lang, "tray_warning", Strings.Get(lang, "tray_cpu_lost"));
        if (s.TemperatureWarning) return Strings.Format(lang, "tray_warning", s.TemperatureText.Render(lang));
        string cpu = s.CpuFanC is double c ? Num(c) : None;
        return Strings.Format(lang, "tray_status", cpu, FanModeName(s.FanMode, lang), PowerModeName(s.PowerMode, lang));
    }

    // ---- IŞIK and AYARLAR pages ----

    private const double ScaleMinC = 40;
    private const double ScaleMaxC = 100;
    private const double ScaleEdgeGapC = 6;

    public static string EffectLabel(LightEffect effect, Lang lang) => effect switch
    {
        LightEffect.TemperatureGauge => Strings.Get(lang, "effect_temperature"),
        LightEffect.Static => Strings.Get(lang, "effect_static"),
        LightEffect.Breathing => Strings.Get(lang, "effect_breathing"),
        LightEffect.Off => Strings.Get(lang, "effect_off"),
        _ => effect.ToString().ToUpperInvariant(),
    };

    public static string ResponseLabel(ResponseSpeed speed, Lang lang) => speed switch
    {
        ResponseSpeed.Calm => Strings.Get(lang, "response_calm"),
        ResponseSpeed.Normal => Strings.Get(lang, "response_normal"),
        ResponseSpeed.Fast => Strings.Get(lang, "response_fast"),
        _ => speed.ToString().ToUpperInvariant(),
    };

    /// <summary>The caption of a colour stop's box: the lowest stop also covers everything below, the highest everything above.</summary>
    public static string StopLabel(int index, Lang lang) => index switch
    {
        0 => Strings.Get(lang, "stop_cold"),
        1 => Strings.Get(lang, "stop_warm"),
        2 => Strings.Get(lang, "stop_hot"),
        _ => Strings.Format(lang, "stop_n", index + 1),
    };

    /// <summary>Where a temperature sits on the 40–100 °C colour bar, 0–1 (clamped).</summary>
    public static double ScaleFraction(double tempC) => Math.Clamp((tempC - ScaleMinC) / (ScaleMaxC - ScaleMinC), 0, 1);

    /// <summary>The bar's 40°/100° end label is shown unless a stop's label would sit on top of it.</summary>
    public static bool ShowScaleEdge(double edgeC, IEnumerable<double> stopTemps) =>
        stopTemps.All(t => Math.Abs(Math.Clamp(t, ScaleMinC, ScaleMaxC) - edgeC) >= ScaleEdgeGapC);

    /// <summary>The colour stops typed into the zone editor's degree boxes (whole degrees; a trailing ° is allowed).
    /// Returns null and the stops when they pass <see cref="ColorZones.Validate"/>, otherwise its message and no stops.
    /// A box that is not a whole number gets the range message.</summary>
    public static Phrase? StopsFromInput(IReadOnlyList<string> temps, IReadOnlyList<Rgb> colors, out List<ColorStop>? stops)
    {
        stops = null;
        if (temps.Count != colors.Count) return ColorZones.Validate(null);
        var candidate = new List<ColorStop>(temps.Count);
        for (int i = 0; i < temps.Count; i++)
        {
            string text = (temps[i] ?? "").Trim().TrimEnd('°').Trim();
            if (!int.TryParse(text, NumberStyles.Integer, Invariant, out int t)) return ColorZones.RangeError;
            candidate.Add(new ColorStop(t, colors[i]));
        }

        if (ColorZones.Validate(candidate) is { } error) return error;
        stops = candidate;
        return null;
    }

    private static string Num(double value) => double.IsFinite(value) ? value.ToString("0", Invariant) : None;
}
