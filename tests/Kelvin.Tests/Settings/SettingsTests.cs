using Kelvin.Core.Fans;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Settings;

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kelvin-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "ayarlar.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void BuiltIns_HaveSpecValues()
    {
        var all = BuiltInProfiles.Create();
        Assert.Equal(new[] { "Sessiz", "Dengeli", "Performans" }, all.Select(p => p.Name));
        Assert.All(all, p => { Assert.True(p.IsBuiltIn); Assert.Equal(100, p.PumpPercent); });

        var sessiz = all[0];
        Assert.Equal(
            new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 50.0), (87.0, 80.0), (92.0, 100.0) },
            sessiz.Curves["CPU Fan"].Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(
            new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 55.0), (90.0, 100.0) },
            sessiz.Curves["System Fan #1"].Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(
            new[] { (50.0, 25.0), (65.0, 35.0), (75.0, 55.0), (85.0, 80.0), (90.0, 100.0) },
            all[1].Curves["CPU Fan"].Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(
            new[] { (45.0, 40.0), (60.0, 55.0), (70.0, 75.0), (80.0, 100.0) },
            all[2].Curves["System Fan #1"].Points.Select(p => (p.TempC, p.Percent)));

        Assert.Equal(PowerMode.Efficiency, all[0].PowerMode);
        Assert.Equal(PowerMode.Balanced, all[1].PowerMode);
        Assert.Equal(PowerMode.Performance, all[2].PowerMode);
        Assert.Equal(new LightSettings(LightEffect.TemperatureGauge, new Rgb(0, 120, 255), 10), all[1].Light);
    }

    [Fact]
    public void Default_ReturnsFreshCopy_AndRejectsUnknown()
    {
        var a = BuiltInProfiles.Default("Dengeli");
        a.PumpPercent = 80;
        Assert.Equal(100, BuiltInProfiles.Default("Dengeli").PumpPercent);
        Assert.Throws<ArgumentException>(() => BuiltInProfiles.Default("Yok"));
    }

    [Fact]
    public void ChannelRoles_MapToRolesAndFloors()
    {
        Assert.Equal(ChannelRole.Radiator, ChannelRoles.RoleOf("CPU Fan"));
        Assert.Equal(ChannelRole.Pump, ChannelRoles.RoleOf("Pump Fan"));
        Assert.Equal(ChannelRole.Case, ChannelRoles.RoleOf("System Fan #3"));
        Assert.Equal(20, ChannelRoles.MinPercent("CPU Fan"));
        Assert.Equal(80, ChannelRoles.MinPercent("Pump Fan"));
        Assert.Equal(20, ChannelRoles.MinPercent("System Fan #2"));
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaultsWithDengeliActive()
    {
        var s = new SettingsStore(FilePath).Load();
        Assert.Equal("Dengeli", s.ActiveProfile);
        Assert.Equal(3, s.Profiles.Count);
        Assert.Equal("Radyatör Fanları", s.ChannelNames["CPU Fan"]);
        Assert.Equal(CaseFanSource.MaxCpuGpu, s.CaseFanSource);
        Assert.True(s.StartWithWindows);
        Assert.True(s.MinimizeToTray);
        Assert.Equal(TemperatureColorScale.Default, s.ColorStops);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        var custom = BuiltInProfiles.Default("Performans");
        custom.Name = "Özel";
        custom.IsBuiltIn = false;
        custom.PumpPercent = 80;
        custom.PowerMode = PowerMode.Efficiency;
        custom.Light = new LightSettings(LightEffect.Breathing, new Rgb(1, 2, 3), 4);
        custom.Curves["System Fan #2"] = new FanCurve(new[] { new CurvePoint(40, 30), new CurvePoint(80, 90) });
        s.Profiles.Add(custom);
        s.ActiveProfile = "Özel";
        s.CaseFanSource = CaseFanSource.CpuOnly;
        s.StartWithWindows = false;
        s.ChannelNames["System Fan #2"] = "Ön Fan";
        s.ColorStops = new List<ColorStop> { new(50, new Rgb(0, 255, 0)), new(80, new Rgb(255, 0, 0)) };

        store.Save(s);
        var text = File.ReadAllText(FilePath);
        Assert.Contains("\"Breathing\"", text);
        Assert.Contains(Environment.NewLine, text);

        var l = store.Load();
        Assert.Equal("Özel", l.ActiveProfile);
        Assert.Equal(CaseFanSource.CpuOnly, l.CaseFanSource);
        Assert.False(l.StartWithWindows);
        Assert.Equal("Ön Fan", l.ChannelNames["System Fan #2"]);
        Assert.Equal(s.ColorStops, l.ColorStops);
        Assert.Equal(4, l.Profiles.Count);
        var lc = l.Profiles.Single(p => p.Name == "Özel");
        Assert.False(lc.IsBuiltIn);
        Assert.Equal(80, lc.PumpPercent);
        Assert.Equal(PowerMode.Efficiency, lc.PowerMode);
        Assert.Equal(custom.Light, lc.Light);
        Assert.Equal(custom.Curves["System Fan #2"].Points, lc.Curves["System Fan #2"].Points);
        Assert.Equal(
            BuiltInProfiles.Default("Sessiz").Curves["CPU Fan"].Points,
            l.Profiles.Single(p => p.Name == "Sessiz").Curves["CPU Fan"].Points);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Load_CorruptJson_RenamesToBozukAndReturnsDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{bozuk");
        var bozuk = Path.Combine(_dir, "ayarlar.bozuk.json");
        File.WriteAllText(bozuk, "eski");

        var s = new SettingsStore(FilePath).Load();

        Assert.True(File.Exists(bozuk));
        Assert.Equal("{bozuk", File.ReadAllText(bozuk));
        Assert.False(File.Exists(FilePath));
        Assert.Equal("Dengeli", s.ActiveProfile);
        Assert.Equal(3, s.Profiles.Count);
    }

    [Fact]
    public void Load_UnreadableFile_ThrowsAndLeavesFileUntouched()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{\"ActiveProfile\":\"Sessiz\"}");

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => new SettingsStore(FilePath).Load());
        }

        Assert.True(File.Exists(FilePath));
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.bozuk.json")));
        Assert.Equal("{\"ActiveProfile\":\"Sessiz\"}", File.ReadAllText(FilePath));
    }

    [Fact]
    public void BackupExisting_CopiesFileToYedek_AndIsNoOpWhenMissing()
    {
        var store = new SettingsStore(FilePath);
        store.BackupExisting(); // no file: nothing happens
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.yedek.json")));

        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "eski");
        store.BackupExisting();

        Assert.Equal("eski", File.ReadAllText(Path.Combine(_dir, "ayarlar.yedek.json")));
        Assert.Equal("eski", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Load_SanitizesUnsortedAndBelowFloorCurves()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        var p = s.Profiles[1];
        p.Curves["CPU Fan"] = new FanCurve(new[] { new CurvePoint(80, 50), new CurvePoint(40, 5) });
        p.PumpPercent = 50;
        p.Light = p.Light with { Brightness = 99 };
        store.Save(s);

        var l = store.Load();
        var lp = l.Profiles.Single(x => x.Name == "Dengeli");
        Assert.Equal(new[] { new CurvePoint(40, 20), new CurvePoint(80, 50) }, lp.Curves["CPU Fan"].Points);
        Assert.Equal(80, lp.PumpPercent);
        Assert.Equal(10, lp.Light.Brightness);
    }

    [Fact]
    public void Load_RepairsMissingBuiltInsActiveProfileAndColorStops()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath,
            """{"Profiles":[{"Name":"Sessiz","IsBuiltIn":true,"Curves":{},"PumpPercent":95,"PowerMode":"Efficiency","Light":{"Effect":"Off","Color":{"R":0,"G":0,"B":0},"Brightness":-3}}],"ActiveProfile":"Yok","ColorStops":[]}""");

        var l = new SettingsStore(FilePath).Load();

        Assert.Equal(new[] { "Sessiz", "Dengeli", "Performans" }, l.Profiles.Select(p => p.Name));
        Assert.Equal("Dengeli", l.ActiveProfile);
        Assert.Equal(100, l.Profiles[0].PumpPercent);
        Assert.Equal(0, l.Profiles[0].Light.Brightness);
        Assert.Equal(TemperatureColorScale.Default, l.ColorStops);
    }
}
