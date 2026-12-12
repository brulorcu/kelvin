using System.Globalization;
using Kelvin.Core.Alerts;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Display;

/// <summary>The dashboard's texts and colours, kept pure so they can be tested without WPF.</summary>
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
    public static string ZoneName(int zone, IReadOnlyList<ColorStop> stops)
    {
        if (zone >= 0 && zone < stops.Count)
        {
            var color = stops[zone].Color;
            var defaults = ColorZones.DefaultStops;
            if (color == defaults[0].Color) return "MAVİ";
            if (color == defaults[1].Color) return "SARI";
            if (color == defaults[2].Color) return "KIRMIZI";
        }
        return $"BÖLGE {zone + 1}";
    }

    /// <summary>The gauge caption: <c>SARI BÖLGE</c>, or <c>BÖLGE n</c> for a user colour; empty without a zone.</summary>
    public static string ZoneCaption(int? zone, IReadOnlyList<ColorStop> stops)
    {
        if (zone is not int z) return "";
        string name = ZoneName(z, stops);
        return name.StartsWith("BÖLGE", StringComparison.Ordinal) ? name : $"{name} BÖLGE";
    }

    /// <summary>The ring colour: the colour on the LEDs, else the zone's colour; null when neither is known (invalid stops).</summary>
    public static Rgb? RingColor(Rgb? light, int? zone, IReadOnlyList<ColorStop> stops)
    {
        if (light is { } l) return l;
        if (zone is not int z || ColorZones.Validate(stops) is not null) return null;
        return new ColorZones(stops).ColorOf(z);
    }

    public static string GaugeText(double? fanC) => fanC is double t ? $"{Num(t)}°" : None;

    public static string GaugeSubText(double? rawC, double? load) =>
        $"ANLIK {(rawC is double t ? Num(t) + "°" : None)} · YÜK {(load is double l ? "%" + Num(l) : None)}";

    public static string FanModeLabel(FanMode mode) => mode switch
    {
        FanMode.Quiet => "SESSİZ",
        FanMode.Balanced => "DENGELİ",
        FanMode.Performance => "PERFORMANS",
        _ => mode.ToString().ToUpperInvariant(),
    };

    public static string PowerModeLabel(PowerMode mode) => mode switch
    {
        PowerMode.Efficiency => "TASARRUF",
        PowerMode.Balanced => "DENGELİ",
        PowerMode.Performance => "PERFORMANS",
        _ => mode.ToString().ToUpperInvariant(),
    };

    public static string Header(FanMode fan, PowerMode power) => $"FAN SESİ: {FanModeLabel(fan)} · GÜÇ: {PowerModeLabel(power)}";

    public static string Percent(double value) => $"%{Num(value)}";

    public static string Rpm(double? rpm) => $"{(rpm is double r ? Num(r) : None)} rpm";

    /// <summary>Held at or above the pump minimum: the role is Pump, or the last probe saw a pump on the header.</summary>
    public static bool IsPumpProtected(ChannelState channel) =>
        channel.Role == ChannelRole.Pump || channel.Probe == ProbeClass.PumpLike;

    public static string AlertLine(AlertEvent alert) => $"{alert.At.ToString("HH:mm", Invariant)}  {alert.Text}";

    public static string AlertLabel(AlertKind kind) => kind switch
    {
        AlertKind.Cable => "KABLO",
        AlertKind.PumpStopped => "POMPA DURDU",
        AlertKind.Temperature => "SICAKLIK",
        AlertKind.Emergency => "ACİL DURUM",
        AlertKind.FirstRun => "İLK TANIMA",
        AlertKind.ProbeFailed => "ÖLÇÜM",
        _ => kind.ToString().ToUpperInvariant(),
    };

    /// <summary>What the last probe saw on a header, as the Fans page shows it; <c>?</c> before the first probe.</summary>
    public static string ProbeLabel(ProbeClass? probe) => probe switch
    {
        ProbeClass.PumpLike => "ÖLÇÜM: POMPA",
        ProbeClass.Fan => "ÖLÇÜM: FAN",
        ProbeClass.Empty => "ÖLÇÜM: BOŞ",
        _ => "ÖLÇÜM: ?",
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
    public static string? RunningNote(ChannelRole shown, ChannelRole run) =>
        shown == run ? null : $"ŞU AN: {ChannelRoles.DisplayName(run)}";

    /// <summary>The role a header's combo shows: the saved role, else the decision's, else the run role.</summary>
    public static ChannelRole ShownRole(string id, IReadOnlyDictionary<string, ChannelRole>? saved,
        IReadOnlyDictionary<string, ChannelRole> effective, ChannelRole runRole) =>
        saved is not null && saved.TryGetValue(id, out var s) ? s
        : effective.TryGetValue(id, out var e) ? e
        : runRole;

    /// <summary>What "Doğru, kaydet" saves: the decision's roles (Empty left out), which replace the user's manual choices.</summary>
    public static string ProposalText(IReadOnlyDictionary<string, ChannelRole> effective) =>
        "\"Doğru, kaydet\" bu atamayı kaydeder ve elle seçtiğiniz rollerin (Pompa dahil) yerine geçer: "
        + string.Join(" · ", effective
            .Where(r => r.Value != ChannelRole.Empty)
            .Select(r => (Chip: ChipOf(r.Key), r.Value))
            .OrderBy(r => r.Chip, StringComparer.Ordinal)
            .Select(r => $"{r.Chip} → {ChannelRoles.DisplayName(r.Value)}"));

    /// <summary>The curve editor's marker, as the engine picks the fan temperature: the CPU for the radiator; for the
    /// case the higher of CPU and GPU when <paramref name="source"/> says so. Null without a CPU value (the fans hold).</summary>
    public static double? CurveMarkerC(ChannelRole curve, CaseFanSource source, double? cpuFanC, double? gpuFanC)
    {
        if (cpuFanC is not double cpu) return null;
        return curve == ChannelRole.Case && source == CaseFanSource.MaxCpuGpu && gpuFanC is double gpu
            ? Math.Max(cpu, gpu)
            : cpu;
    }

    // ---- IŞIK and AYARLAR pages ----

    private const double ScaleMinC = 40;
    private const double ScaleMaxC = 100;
    private const double ScaleEdgeGapC = 6;

    public static string EffectLabel(LightEffect effect) => effect switch
    {
        LightEffect.TemperatureGauge => "SICAKLIK",
        LightEffect.Static => "SABİT",
        LightEffect.Breathing => "NEFES",
        LightEffect.Off => "KAPALI",
        _ => effect.ToString().ToUpperInvariant(),
    };

    public static string ResponseLabel(ResponseSpeed speed) => speed switch
    {
        ResponseSpeed.Calm => "SAKİN",
        ResponseSpeed.Normal => "NORMAL",
        ResponseSpeed.Fast => "HIZLI",
        _ => speed.ToString().ToUpperInvariant(),
    };

    /// <summary>The caption of a colour stop's box: the lowest stop also covers everything below, the highest everything above.</summary>
    public static string StopLabel(int index) => index switch
    {
        0 => "SOĞUK · ALTI",
        1 => "ILIK",
        2 => "SICAK · ÜSTÜ",
        _ => $"DURAK {index + 1}",
    };

    /// <summary>Where a temperature sits on the 40–100 °C colour bar, 0–1 (clamped).</summary>
    public static double ScaleFraction(double tempC) => Math.Clamp((tempC - ScaleMinC) / (ScaleMaxC - ScaleMinC), 0, 1);

    /// <summary>The bar's 40°/100° end label is shown unless a stop's label would sit on top of it.</summary>
    public static bool ShowScaleEdge(double edgeC, IEnumerable<double> stopTemps) =>
        stopTemps.All(t => Math.Abs(Math.Clamp(t, ScaleMinC, ScaleMaxC) - edgeC) >= ScaleEdgeGapC);

    /// <summary>The colour stops typed into the zone editor's degree boxes (whole degrees; a trailing ° is allowed).
    /// Returns null and the stops when they pass <see cref="ColorZones.Validate"/>, otherwise its message and no stops.
    /// A box that is not a whole number gets the range message.</summary>
    public static string? StopsFromInput(IReadOnlyList<string> temps, IReadOnlyList<Rgb> colors, out List<ColorStop>? stops)
    {
        stops = null;
        if (temps.Count != colors.Count) return ColorZones.Validate(null);
        var candidate = new List<ColorStop>(temps.Count);
        for (int i = 0; i < temps.Count; i++)
        {
            string text = (temps[i] ?? "").Trim().TrimEnd('°').Trim();
            if (!int.TryParse(text, NumberStyles.Integer, Invariant, out int t)) return "Sıcaklıklar 30–100 °C arasında olmalı.";
            candidate.Add(new ColorStop(t, colors[i]));
        }

        if (ColorZones.Validate(candidate) is { } error) return error;
        stops = candidate;
        return null;
    }

    private static string Num(double value) => double.IsFinite(value) ? value.ToString("0", Invariant) : None;
}
