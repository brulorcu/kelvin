using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;

namespace Kelvin.Tests.Lighting;

public class ColorZonesTests
{
    private static ColorZones Default() => new(ColorZones.DefaultStops);

    private static List<ColorStop> Stops(double a, double b, double c) =>
        [new(a, new Rgb(1, 2, 3)), new(b, new Rgb(4, 5, 6)), new(c, new Rgb(7, 8, 9))];

    [Fact]
    public void DefaultStops_AreBlueYellowRed()
    {
        var d = ColorZones.DefaultStops;
        Assert.Equal(3, d.Count);
        Assert.Equal(new ColorStop(65, new Rgb(0x3B, 0x82, 0xF6)), d[0]);
        Assert.Equal(new ColorStop(75, new Rgb(0xFA, 0xCC, 0x15)), d[1]);
        Assert.Equal(new ColorStop(85, new Rgb(0xEF, 0x44, 0x44)), d[2]);
    }

    [Fact]
    public void Zones_DefaultBoundariesAre70And80()
    {
        var z = Default();
        Assert.Equal([70.0, 80.0], z.Boundaries);
        Assert.Equal(0, z.ZoneOf(69.9));
        Assert.Equal(1, z.ZoneOf(70));
        Assert.Equal(2, z.ZoneOf(80));
        Assert.Equal(0, z.ZoneOf(40));
        Assert.Equal(2, z.ZoneOf(99));
    }

    [Fact]
    public void ColorOf_ReturnsStopColor()
    {
        var z = Default();
        Assert.Equal(new Rgb(0x3B, 0x82, 0xF6), z.ColorOf(0));
        Assert.Equal(new Rgb(0xEF, 0x44, 0x44), z.ColorOf(2));
    }

    [Fact]
    public void Validate_AcceptsDefaults() => Assert.Null(ColorZones.Validate(ColorZones.DefaultStops));

    [Fact]
    public void Validate_RejectsWrongCountOrderGapRange()
    {
        Assert.Equal("Üç renk durağı olmalı.", ColorZones.Validate(Stops(65, 75, 85).Take(2).ToList())?.Render(Lang.Tr));
        Assert.Equal("Üç renk durağı olmalı.", ColorZones.Validate(null!)?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", ColorZones.Validate(Stops(29, 75, 85))?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar 30–100 °C arasında olmalı.", ColorZones.Validate(Stops(65, 75, 101))?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar artan sırada ve en az 5 °C arayla olmalı.", ColorZones.Validate(Stops(75, 65, 85))?.Render(Lang.Tr));
        Assert.Equal("Sıcaklıklar artan sırada ve en az 5 °C arayla olmalı.", ColorZones.Validate(Stops(65, 69, 85))?.Render(Lang.Tr));
        Assert.Null(ColorZones.Validate(Stops(30, 35, 100)));
    }

    [Fact]
    public void Tracker_FirstUpdateSnaps() => Assert.Equal(2, new ZoneTracker(Default()).Update(83, 1));

    [Fact]
    public void Tracker_NeedsTwoDegreesBeyondBoundary()
    {
        var t = new ZoneTracker(Default());
        Assert.Equal(0, t.Update(60, 1));
        for (int i = 0; i < 20; i++) Assert.Equal(0, t.Update(71.9, 1));
    }

    [Fact]
    public void Tracker_NeedsTenSecondsDwell()
    {
        var t = new ZoneTracker(Default());
        t.Update(60, 1);
        for (int i = 0; i < 9; i++) Assert.Equal(0, t.Update(73, 1));
        Assert.Equal(1, t.Update(73, 1));
    }

    [Fact]
    public void Tracker_DipResetsDwell()
    {
        var t = new ZoneTracker(Default());
        t.Update(60, 1);
        for (int i = 0; i < 9; i++) t.Update(73, 1);
        Assert.Equal(0, t.Update(71, 1)); // back inside the band
        for (int i = 0; i < 9; i++) Assert.Equal(0, t.Update(73, 1));
        Assert.Equal(1, t.Update(73, 1));
    }

    [Fact]
    public void Tracker_GoesDownAfterDwellBelowBand()
    {
        var t = new ZoneTracker(Default());
        Assert.Equal(1, t.Update(75, 1));
        for (int i = 0; i < 9; i++) Assert.Equal(1, t.Update(67.9, 1));
        Assert.Equal(0, t.Update(67.9, 1));
    }

    [Fact]
    public void Tracker_Reset_SnapsAgain()
    {
        var t = new ZoneTracker(Default());
        t.Update(60, 1);
        t.Reset();
        Assert.Equal(2, t.Update(90, 1));
    }

    [Fact]
    public void Fade_ThreeStepsThenNull()
    {
        var f = new ColorFade();
        Assert.False(f.Active);
        Assert.Null(f.Next());
        f.Start(new Rgb(0, 0, 0), new Rgb(30, 60, 90));
        Assert.True(f.Active);
        Assert.Equal(new Rgb(10, 20, 30), f.Next());
        Assert.Equal(new Rgb(20, 40, 60), f.Next());
        Assert.Equal(new Rgb(30, 60, 90), f.Next());
        Assert.False(f.Active);
        Assert.Null(f.Next());
    }
}
