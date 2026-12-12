using Kelvin.Core.Alerts;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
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
        Assert.Equal("MAVİ", DisplayText.ZoneName(0, stops));
        Assert.Equal("SARI", DisplayText.ZoneName(1, stops));
        Assert.Equal("KIRMIZI", DisplayText.ZoneName(2, stops));
    }

    [Fact]
    public void ZoneName_UserColour_NumberedZone()
    {
        var stops = new[] { ColorZones.DefaultStops[0], ColorZones.DefaultStops[1], new ColorStop(85, Purple) };
        Assert.Equal("MAVİ", DisplayText.ZoneName(0, stops));
        Assert.Equal("BÖLGE 3", DisplayText.ZoneName(2, stops));
    }

    [Fact]
    public void ZoneCaption_NamedOrNumberedOrEmpty()
    {
        var custom = new[] { new ColorStop(65, Purple), ColorZones.DefaultStops[1], ColorZones.DefaultStops[2] };
        Assert.Equal("SARI BÖLGE", DisplayText.ZoneCaption(1, ColorZones.DefaultStops));
        Assert.Equal("BÖLGE 1", DisplayText.ZoneCaption(0, custom));
        Assert.Equal("", DisplayText.ZoneCaption(null, ColorZones.DefaultStops));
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
        Assert.Equal("ANLIK 79° · YÜK %38", DisplayText.GaugeSubText(79.4, 37.7));
        Assert.Equal("ANLIK — · YÜK —", DisplayText.GaugeSubText(null, null));
    }

    [Fact]
    public void Header_UpperCaseModes()
    {
        Assert.Equal("FAN SESİ: DENGELİ · GÜÇ: PERFORMANS", DisplayText.Header(FanMode.Balanced, PowerMode.Performance));
        Assert.Equal("FAN SESİ: SESSİZ · GÜÇ: TASARRUF", DisplayText.Header(FanMode.Quiet, PowerMode.Efficiency));
        Assert.Equal(["TASARRUF", "DENGELİ", "PERFORMANS"], Enum.GetValues<PowerMode>().Select(DisplayText.PowerModeLabel));
        Assert.Equal(["SESSİZ", "DENGELİ", "PERFORMANS"], Enum.GetValues<FanMode>().Select(DisplayText.FanModeLabel));
    }

    [Fact]
    public void FanRowTexts()
    {
        Assert.Equal("%48", DisplayText.Percent(47.6));
        Assert.Equal("1120 rpm", DisplayText.Rpm(1120.4));
        Assert.Equal("— rpm", DisplayText.Rpm(null));
    }

    [Fact]
    public void PumpProtected_RoleOrPumpLikeProbe()
    {
        ChannelState Ch(ChannelRole role, ProbeClass? probe) => new("CPU Fan", "x", role, probe, 1000, 50, true);
        Assert.True(DisplayText.IsPumpProtected(Ch(ChannelRole.Pump, null)));
        Assert.True(DisplayText.IsPumpProtected(Ch(ChannelRole.Radiator, ProbeClass.PumpLike)));
        Assert.False(DisplayText.IsPumpProtected(Ch(ChannelRole.Radiator, ProbeClass.Fan)));
    }

    [Fact]
    public void AlertLine_TimeAndText_LabelPerKind()
    {
        var e = new AlertEvent(new DateTime(2026, 12, 13, 9, 5, 59), AlertKind.ProbeFailed, "Ölçüm başarısız.");
        Assert.Equal("09:05  Ölçüm başarısız.", DisplayText.AlertLine(e));
        Assert.Equal("ÖLÇÜM", DisplayText.AlertLabel(AlertKind.ProbeFailed));
        Assert.Equal("İLK TANIMA", DisplayText.AlertLabel(AlertKind.FirstRun));
        Assert.Equal("KABLO", DisplayText.AlertLabel(AlertKind.Cable));
        Assert.Equal("POMPA DURDU", DisplayText.AlertLabel(AlertKind.PumpStopped));
        Assert.Equal("SICAKLIK", DisplayText.AlertLabel(AlertKind.Temperature));
        Assert.Equal("ACİL DURUM", DisplayText.AlertLabel(AlertKind.Emergency));
    }
}
