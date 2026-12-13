using Kelvin.Core.Alerts;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Display;

public class DisplayTextTests
{
    private static readonly Rgb Purple = new(0x80, 0x00, 0x80);

    [Fact]
    public void ChipOf_MapsIds()
    {
        Assert.Equal("CPU_FAN", DisplayText.ChipOf("CPU Fan"));
        Assert.Equal("PUMP_FAN", DisplayText.ChipOf("Pump Fan"));
        Assert.Equal("SYS_FAN1", DisplayText.ChipOf("System Fan #1"));
        Assert.Equal("SYS_FAN6", DisplayText.ChipOf("System Fan #6"));
        Assert.Equal("AUX_FAN", DisplayText.ChipOf("Aux Fan")); // anything else: upper case, spaces to underscores
    }

    [Fact]
    public void ZoneName_DefaultStops_TurkishNames()
    {
        var stops = ColorZones.DefaultStops;
        Assert.Equal("MAVİ", DisplayText.ZoneName(0, stops, Lang.Tr));
        Assert.Equal("SARI", DisplayText.ZoneName(1, stops, Lang.Tr));
        Assert.Equal("KIRMIZI", DisplayText.ZoneName(2, stops, Lang.Tr));
    }

    [Fact]
    public void ZoneName_UserColour_NumberedZone()
    {
        var stops = new[] { ColorZones.DefaultStops[0], ColorZones.DefaultStops[1], new ColorStop(85, Purple) };
        Assert.Equal("MAVİ", DisplayText.ZoneName(0, stops, Lang.Tr));
        Assert.Equal("BÖLGE 3", DisplayText.ZoneName(2, stops, Lang.Tr));
    }

    [Fact]
    public void ZoneCaption_NamedOrNumberedOrEmpty()
    {
        var custom = new[] { new ColorStop(65, Purple), ColorZones.DefaultStops[1], ColorZones.DefaultStops[2] };
        Assert.Equal("SARI BÖLGE", DisplayText.ZoneCaption(1, ColorZones.DefaultStops, Lang.Tr));
        Assert.Equal("BÖLGE 1", DisplayText.ZoneCaption(0, custom, Lang.Tr));
        Assert.Equal("", DisplayText.ZoneCaption(null, ColorZones.DefaultStops, Lang.Tr));
    }

    [Fact]
    public void RingColor_LightFirst_ThenZoneColour_ElseNull()
    {
        var stops = ColorZones.DefaultStops;
        Assert.Equal(Purple, DisplayText.RingColor(Purple, 0, stops));
        Assert.Equal(new Rgb(0xFA, 0xCC, 0x15), DisplayText.RingColor(null, 1, stops));
        Assert.Null(DisplayText.RingColor(null, null, stops));
        Assert.Null(DisplayText.RingColor(null, 1, [])); // invalid stops
    }

    [Fact]
    public void GaugeTexts()
    {
        Assert.Equal("72°", DisplayText.GaugeText(71.6));
        Assert.Equal("—", DisplayText.GaugeText(null));
        Assert.Equal("ANLIK 79° · YÜK %38", DisplayText.GaugeSubText(79.4, 37.7, Lang.Tr));
        Assert.Equal("ANLIK — · YÜK —", DisplayText.GaugeSubText(null, null, Lang.Tr));
    }

    [Fact]
    public void Header_UpperCaseModes()
    {
        Assert.Equal("FAN SESİ: DENGELİ · GÜÇ: PERFORMANS", DisplayText.Header(FanMode.Balanced, PowerMode.Performance, Lang.Tr));
        Assert.Equal("FAN SESİ: SESSİZ · GÜÇ: TASARRUF", DisplayText.Header(FanMode.Quiet, PowerMode.Efficiency, Lang.Tr));
        Assert.Equal(["TASARRUF", "DENGELİ", "PERFORMANS"], Enum.GetValues<PowerMode>().Select(x => DisplayText.PowerModeLabel(x, Lang.Tr)));
        Assert.Equal(["SESSİZ", "DENGELİ", "PERFORMANS"], Enum.GetValues<FanMode>().Select(x => DisplayText.FanModeLabel(x, Lang.Tr)));
    }

    [Fact]
    public void FanRowTexts()
    {
        Assert.Equal("%48", DisplayText.Percent(47.6, Lang.Tr));
        Assert.Equal("1120 rpm", DisplayText.Rpm(1120.4));
        Assert.Equal("— rpm", DisplayText.Rpm(null));
    }

    [Fact]
    public void PumpProtected_RoleOrPumpLikeProbe()
    {
        ChannelState Ch(ChannelRole role, ProbeClass? probe) => new("CPU Fan", role, probe, 1000, 50, true);
        Assert.True(DisplayText.IsPumpProtected(Ch(ChannelRole.Pump, null)));
        Assert.True(DisplayText.IsPumpProtected(Ch(ChannelRole.Radiator, ProbeClass.PumpLike)));
        Assert.False(DisplayText.IsPumpProtected(Ch(ChannelRole.Radiator, ProbeClass.Fan)));
    }

    [Fact]
    public void AlertLine_TimeAndText_LabelPerKind()
    {
        var e = new AlertEvent(new DateTime(2026, 12, 13, 9, 5, 59), AlertKind.ProbeFailed, Phrase.Of("wiring_probe_failed"));
        Assert.Equal("09:05  Fan girişleri ölçülemedi — fanlar %100.", DisplayText.AlertLine(e, Lang.Tr));
        Assert.Equal("ÖLÇÜM", DisplayText.AlertLabel(AlertKind.ProbeFailed, Lang.Tr));
        Assert.Equal("İLK TANIMA", DisplayText.AlertLabel(AlertKind.FirstRun, Lang.Tr));
        Assert.Equal("KABLO", DisplayText.AlertLabel(AlertKind.Cable, Lang.Tr));
        Assert.Equal("POMPA DURDU", DisplayText.AlertLabel(AlertKind.PumpStopped, Lang.Tr));
        Assert.Equal("SICAKLIK", DisplayText.AlertLabel(AlertKind.Temperature, Lang.Tr));
        Assert.Equal("ACİL DURUM", DisplayText.AlertLabel(AlertKind.Emergency, Lang.Tr));
    }
    [Fact]
    public void ProbeLabel_PerClass()
    {
        Assert.Equal("ÖLÇÜM: POMPA", DisplayText.ProbeLabel(ProbeClass.PumpLike, Lang.Tr));
        Assert.Equal("ÖLÇÜM: FAN", DisplayText.ProbeLabel(ProbeClass.Fan, Lang.Tr));
        Assert.Equal("ÖLÇÜM: BOŞ", DisplayText.ProbeLabel(ProbeClass.Empty, Lang.Tr));
        Assert.Equal("ÖLÇÜM: ?", DisplayText.ProbeLabel(ProbeClass.Unknown, Lang.Tr));
        Assert.Equal("ÖLÇÜM: ?", DisplayText.ProbeLabel(null, Lang.Tr)); // before the first probe
    }

    [Fact]
    public void ShowOnFansPage_SpinningOrNotEmpty()
    {
        ChannelState Ch(ChannelRole role, double? rpm) => new("System Fan #3", role, ProbeClass.Empty, rpm, 0, false);
        Assert.True(DisplayText.ShowOnFansPage(Ch(ChannelRole.Case, 0)));
        Assert.True(DisplayText.ShowOnFansPage(Ch(ChannelRole.Empty, 640)));
        Assert.False(DisplayText.ShowOnFansPage(Ch(ChannelRole.Empty, 0)));
        Assert.False(DisplayText.ShowOnFansPage(Ch(ChannelRole.Empty, null)));
        Assert.False(DisplayText.ShowOnFansPage(Ch(ChannelRole.Empty, double.NaN)));
    }

    [Fact]
    public void ShowOnDashboard_ManagedAndSpinningOrPump()
    {
        ChannelState Ch(ChannelRole role, ProbeClass? probe, double? rpm, bool managed = true) =>
            new("System Fan #3", role, probe, rpm, 25, managed);
        Assert.True(DisplayText.ShowOnDashboard(Ch(ChannelRole.Case, ProbeClass.Fan, 634)));
        Assert.False(DisplayText.ShowOnDashboard(Ch(ChannelRole.Case, ProbeClass.Empty, 0))); // empty header
        Assert.False(DisplayText.ShowOnDashboard(Ch(ChannelRole.Case, ProbeClass.Empty, null)));
        Assert.True(DisplayText.ShowOnDashboard(Ch(ChannelRole.Pump, ProbeClass.PumpLike, 0))); // a stopped pump stays visible
        Assert.True(DisplayText.ShowOnDashboard(Ch(ChannelRole.Radiator, ProbeClass.PumpLike, 0)));
        Assert.False(DisplayText.ShowOnDashboard(Ch(ChannelRole.Case, ProbeClass.Fan, 634, managed: false)));
    }

    [Fact]
    public void EmptyHeaderBlock_ProbedEmptyAndNotListedAbove()
    {
        ChannelState Ch(ChannelRole role, ProbeClass? probe, double? rpm) => new("System Fan #3", role, probe, rpm, 0, false);
        Assert.True(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Empty, ProbeClass.Empty, 0)));
        Assert.True(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Empty, ProbeClass.Empty, null)));
        Assert.False(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Case, ProbeClass.Empty, 0))); // in the main list
        Assert.False(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Empty, ProbeClass.Empty, 640))); // spins: main list
        Assert.False(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Empty, null, 0))); // not probed yet
        Assert.False(DisplayText.ShowAsEmptyHeader(Ch(ChannelRole.Empty, ProbeClass.Unknown, 0)));
    }

    [Fact]
    public void RunningNote_OnlyWhenShownRoleDiffersFromRunRole()
    {
        Assert.Equal("ŞU AN: Pompa", DisplayText.RunningNote(ChannelRole.Radiator, ChannelRole.Pump, Lang.Tr));
        Assert.Equal("ŞU AN: Boş", DisplayText.RunningNote(ChannelRole.Case, ChannelRole.Empty, Lang.Tr));
        Assert.Null(DisplayText.RunningNote(ChannelRole.Pump, ChannelRole.Pump, Lang.Tr));
    }

    [Fact]
    public void ShownRole_SavedFirst_ThenDecision_ThenRunRole()
    {
        var saved = new Dictionary<string, ChannelRole> { ["CPU Fan"] = ChannelRole.Radiator };
        var effective = new Dictionary<string, ChannelRole> { ["CPU Fan"] = ChannelRole.Pump, ["Pump Fan"] = ChannelRole.Radiator };
        Assert.Equal(ChannelRole.Radiator, DisplayText.ShownRole("CPU Fan", saved, effective, ChannelRole.Pump));
        Assert.Equal(ChannelRole.Radiator, DisplayText.ShownRole("Pump Fan", saved, effective, ChannelRole.Pump));
        Assert.Equal(ChannelRole.Pump, DisplayText.ShownRole("CPU Fan", null, effective, ChannelRole.Case));
        Assert.Equal(ChannelRole.Case, DisplayText.ShownRole("System Fan #1", null, effective, ChannelRole.Case));
    }

    [Fact]
    public void ProposalText_ListsNonEmptyRolesByHeader()
    {
        var roles = new Dictionary<string, ChannelRole>
        {
            ["System Fan #1"] = ChannelRole.Case,
            ["Pump Fan"] = ChannelRole.Radiator,
            ["CPU Fan"] = ChannelRole.Pump,
            ["System Fan #2"] = ChannelRole.Empty,
        };
        Assert.Equal(
            "\"Doğru, kaydet\" bu atamayı kaydeder ve elle seçtiğiniz rollerin (Pompa dahil) yerine geçer: "
            + "CPU_FAN → Pompa · PUMP_FAN → Radyatör fanları · SYS_FAN1 → Kasa fanları",
            DisplayText.ProposalText(roles, Lang.Tr));
    }

    [Fact]
    public void CurveMarker_RadiatorCpu_CaseBySource()
    {
        Assert.Equal(60, DisplayText.CurveMarkerC(ChannelRole.Radiator, CaseFanSource.MaxCpuGpu, 60, 70));
        Assert.Equal(70, DisplayText.CurveMarkerC(ChannelRole.Case, CaseFanSource.MaxCpuGpu, 60, 70));
        Assert.Equal(60, DisplayText.CurveMarkerC(ChannelRole.Case, CaseFanSource.CpuOnly, 60, 70));
        Assert.Equal(60, DisplayText.CurveMarkerC(ChannelRole.Case, CaseFanSource.MaxCpuGpu, 60, null)); // GPU missing
        Assert.Null(DisplayText.CurveMarkerC(ChannelRole.Case, CaseFanSource.MaxCpuGpu, null, 70)); // the fans hold without CPU
    }

    [Fact]
    public void LightingAndSettingsLabels()
    {
        Assert.Equal(["SICAKLIK", "SABİT", "NEFES", "KAPALI"],
            Enum.GetValues<LightEffect>().Select(x => DisplayText.EffectLabel(x, Lang.Tr)));
        Assert.Equal(["SAKİN", "NORMAL", "HIZLI"], Enum.GetValues<ResponseSpeed>().Select(x => DisplayText.ResponseLabel(x, Lang.Tr)));
        Assert.Equal(["SOĞUK · ALTI", "ILIK", "SICAK · ÜSTÜ"], Enumerable.Range(0, 3).Select(x => DisplayText.StopLabel(x, Lang.Tr)));
    }

    [Fact]
    public void ScaleFraction_MapsFortyToHundred()
    {
        Assert.Equal(0, DisplayText.ScaleFraction(40));
        Assert.Equal(0.5, DisplayText.ScaleFraction(70));
        Assert.Equal(1, DisplayText.ScaleFraction(100));
        Assert.Equal(0, DisplayText.ScaleFraction(30)); // a valid stop below the bar sits at its left end
    }

    [Fact]
    public void ScaleEdge_HiddenWhenAStopLabelWouldOverlapIt()
    {
        Assert.True(DisplayText.ShowScaleEdge(40, [65, 75, 85]));
        Assert.True(DisplayText.ShowScaleEdge(100, [65, 75, 85]));
        Assert.False(DisplayText.ShowScaleEdge(40, [44, 75, 85]));
        Assert.False(DisplayText.ShowScaleEdge(100, [65, 75, 96]));
    }

    [Fact]
    public void StopsFromInput_Valid_BuildsStops()
    {
        var colors = ColorZones.DefaultStops.Select(s => s.Color).ToArray();
        Assert.Null(DisplayText.StopsFromInput([" 60", "70°", "90"], colors, out var stops)?.Render(Lang.Tr));
        Assert.Equal([new ColorStop(60, colors[0]), new ColorStop(70, colors[1]), new ColorStop(90, colors[2])], stops);
    }

    [Fact]
    public void StopsFromInput_Invalid_GivesTheValidationMessage_AndNoStops()
    {
        var colors = ColorZones.DefaultStops.Select(s => s.Color).ToArray();
        Assert.Equal("Sıcaklıklar artan sırada ve en az 5 °C arayla olmalı.",
            DisplayText.StopsFromInput(["65", "68", "85"], colors, out var stops)?.Render(Lang.Tr));
        Assert.Null(stops);
        Assert.Equal("Sıcaklıklar artan sırada ve en az 5 °C arayla olmalı.",
            DisplayText.StopsFromInput(["75", "65", "85"], colors, out _)?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", DisplayText.StopsFromInput(["25", "65", "85"], colors, out _)?.Render(Lang.Tr));
        // Not a whole number (empty, text, decimals): the range message, never a NaN that would pass validation.
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", DisplayText.StopsFromInput(["", "75", "85"], colors, out _)?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", DisplayText.StopsFromInput(["abc", "75", "85"], colors, out _)?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", DisplayText.StopsFromInput(["65.5", "75", "85"], colors, out _)?.Render(Lang.Tr));
        Assert.Equal("Üç renk durağı olmalı.", DisplayText.StopsFromInput(["65", "75"], colors, out _)?.Render(Lang.Tr));
    }
}
