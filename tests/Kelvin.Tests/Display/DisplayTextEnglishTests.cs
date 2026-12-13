using Kelvin.Core.Alerts;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Display;

/// <summary>The English texts of <see cref="DisplayText"/>, and the tray tooltip in both languages.</summary>
public class DisplayTextEnglishTests
{
    private const Lang En = Lang.En;

    [Fact]
    public void Zones_Gauge_Header()
    {
        var stops = ColorZones.DefaultStops;
        Assert.Equal(["BLUE", "YELLOW", "RED"], Enumerable.Range(0, 3).Select(z => DisplayText.ZoneName(z, stops, En)));
        Assert.Equal("YELLOW ZONE", DisplayText.ZoneCaption(1, stops, En));
        var custom = new[] { new ColorStop(65, new Rgb(1, 2, 3)), stops[1], stops[2] };
        Assert.Equal("ZONE 1", DisplayText.ZoneCaption(0, custom, En));
        Assert.Equal("NOW 79° · LOAD 38%", DisplayText.GaugeSubText(79.4, 37.7, En));
        Assert.Equal("NOW — · LOAD —", DisplayText.GaugeSubText(null, null, En));
        Assert.Equal("FAN MODE: BALANCED · POWER: PERFORMANCE", DisplayText.Header(FanMode.Balanced, PowerMode.Performance, En));
        Assert.Equal(["EFFICIENCY", "BALANCED", "PERFORMANCE"], Enum.GetValues<PowerMode>().Select(m => DisplayText.PowerModeLabel(m, En)));
        Assert.Equal(["QUIET", "BALANCED", "PERFORMANCE"], Enum.GetValues<FanMode>().Select(m => DisplayText.FanModeLabel(m, En)));
        Assert.Equal(["Efficiency", "Balanced", "Performance"], Enum.GetValues<PowerMode>().Select(m => DisplayText.PowerModeName(m, En)));
        Assert.Equal(["Tasarruf", "Dengeli", "Performans"], Enum.GetValues<PowerMode>().Select(m => DisplayText.PowerModeName(m, Lang.Tr)));
        Assert.Equal("48%", DisplayText.Percent(47.6, En));
    }

    [Fact]
    public void Alerts_Probe_Roles()
    {
        var e = new AlertEvent(new DateTime(2026, 12, 13, 9, 5, 0), AlertKind.PumpStopped, Phrase.Of("text_pump_stopped"));
        Assert.Equal("09:05  Pump stopped: all fans at 100%.", DisplayText.AlertLine(e, En));
        Assert.Equal("09:05  Pompa durdu: bütün fanlar %100.", DisplayText.AlertLine(e, Lang.Tr)); // the same entry re-renders
        Assert.Equal(["CABLES", "PUMP STOPPED", "TEMPERATURE", "EMERGENCY", "FIRST SETUP", "DETECTION"],
            Enum.GetValues<AlertKind>().Select(k => DisplayText.AlertLabel(k, En)));
        Assert.Equal("DETECTED: PUMP", DisplayText.ProbeLabel(ProbeClass.PumpLike, En));
        Assert.Equal("DETECTED: ?", DisplayText.ProbeLabel(null, En));
        Assert.Equal(["Radiator fans", "Pump", "Case fans", "Empty"], Enum.GetValues<ChannelRole>().Select(r => DisplayText.RoleName(r, En)));
        Assert.Equal("RUNNING AS: Pump", DisplayText.RunningNote(ChannelRole.Radiator, ChannelRole.Pump, En));
        Assert.Equal(
            "\"Looks right, save\" saves this assignment and replaces the roles you picked by hand (Pump included): "
            + "CPU_FAN → Pump · SYS_FAN1 → Case fans",
            DisplayText.ProposalText(new Dictionary<string, ChannelRole> { ["System Fan #1"] = ChannelRole.Case, ["CPU Fan"] = ChannelRole.Pump }, En));
        Assert.Equal("A pump is connected here (≈3850 rpm).", ManualRoleRules.Reason(ProbeClass.PumpLike)!.Render(En));
    }

    [Fact]
    public void Lighting_Settings_Validation()
    {
        Assert.Equal(["TEMPERATURE", "STATIC", "BREATHING", "OFF"], Enum.GetValues<LightEffect>().Select(x => DisplayText.EffectLabel(x, En)));
        Assert.Equal(["CALM", "NORMAL", "FAST"], Enum.GetValues<ResponseSpeed>().Select(x => DisplayText.ResponseLabel(x, En)));
        Assert.Equal(["COLD · AND BELOW", "WARM", "HOT · AND ABOVE", "STOP 4"], Enumerable.Range(0, 4).Select(x => DisplayText.StopLabel(x, En)));
        var colors = ColorZones.DefaultStops.Select(s => s.Color).ToArray();
        Assert.Equal("Temperatures must increase, at least 5 °C apart.", DisplayText.StopsFromInput(["65", "68", "85"], colors, out _)?.Render(En));
        Assert.Equal("Temperatures must be between 30 and 100 °C.", DisplayText.StopsFromInput(["x", "75", "85"], colors, out _)?.Render(En));
        Assert.Equal("There must be three color stops.", ColorZones.Validate(null)?.Render(En));
    }

    private static EngineState State(bool pumpStopped = false, bool cable = false, bool emergency = false, bool cpuLost = false,
        bool hot = false, double? cpuFan = 59.4) =>
        new(new SensorSnapshot(null, null, null, null, [], []), cpuFan, null, new SafetyState(emergency, cpuLost, false), [],
            new WiringState(false, WiringStatus.Match, cable, false, Phrase.Empty,
                new Dictionary<string, ChannelRole>(), new Dictionary<string, ProbeClass>()),
            pumpStopped, FanMode.Quiet, PowerMode.Performance, false, null, null, null, null, null,
            hot, hot ? Phrase.Of("temp_cpu_high", "93") : Phrase.Empty, []);

    [Fact]
    public void Tooltip_BothLanguages()
    {
        Assert.Equal("Kelvin", DisplayText.Tooltip(null, null, En));
        Assert.Equal("Kelvin · CPU 59 °C · Fan Sessiz · Güç Performans", DisplayText.Tooltip(State(), null, Lang.Tr));
        Assert.Equal("Kelvin · CPU 59 °C · Fan Quiet · Power Performance", DisplayText.Tooltip(State(), null, En));
        Assert.Equal("Kelvin · CPU — °C · Fan Quiet · Power Performance", DisplayText.Tooltip(State(cpuFan: null), null, En));
        Assert.Equal("Kelvin · UYARI: Pompa durdu — fanlar %100", DisplayText.Tooltip(State(pumpStopped: true, cable: true), null, Lang.Tr));
        Assert.Equal("Kelvin · WARNING: Pump stopped — fans at 100%", DisplayText.Tooltip(State(pumpStopped: true), null, En));
        Assert.Equal("Kelvin · UYARI: Kablolar değişmiş görünüyor", DisplayText.Tooltip(State(cable: true), null, Lang.Tr));
        Assert.Equal("Kelvin · WARNING: Cabling seems to have changed", DisplayText.Tooltip(State(cable: true), null, En));
        Assert.Equal("Kelvin · UYARI: Aşırı sıcaklık — fanlar %100", DisplayText.Tooltip(State(emergency: true), null, Lang.Tr));
        Assert.Equal("Kelvin · WARNING: Overheating — fans at 100%", DisplayText.Tooltip(State(emergency: true), null, En));
        Assert.Equal("Kelvin · UYARI: CPU sıcaklığı okunamıyor — fanlar %100", DisplayText.Tooltip(State(cpuLost: true), null, Lang.Tr));
        Assert.Equal("Kelvin · WARNING: CPU 93° — too hot for 10 s.", DisplayText.Tooltip(State(hot: true), null, En));
        Assert.Equal("Kelvin · UYARI: Donanıma erişilemiyor (PawnIO sürücüsü kurulu mu?) — fanlar BIOS denetiminde.",
            DisplayText.Tooltip(State(), Phrase.Of("text_hardware_fault"), Lang.Tr));
        Assert.Equal("Kelvin · WARNING: Can't access the hardware (is the PawnIO driver installed?) — the BIOS controls the fans.",
            DisplayText.Tooltip(null, Phrase.Of("text_hardware_fault"), En));
    }
}
