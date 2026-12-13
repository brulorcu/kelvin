using Kelvin.Core.Display;
using Kelvin.Core.Fans;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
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

    private static (double, double)[] Pts(FanCurve c) => c.Points.Select(p => (p.TempC, p.Percent)).ToArray();

    [Fact]
    public void CreateDefault_HasV2Defaults()
    {
        var s = AppSettings.CreateDefault();

        Assert.Equal(2, s.SchemaVersion);
        Assert.Equal(FanMode.Balanced, s.FanMode);
        Assert.Equal(PowerMode.Balanced, s.PowerMode);
        Assert.False(s.StartWithWindows);
        Assert.True(s.MinimizeToTray);
        Assert.Null(s.ChannelAssignments);
        Assert.Equal(ResponseSpeed.Normal, s.Response);
        Assert.Equal(CaseFanSource.MaxCpuGpu, s.CaseFanSource);
        Assert.Equal(100, s.PumpPercent);
        Assert.Equal(new LightSettings(LightEffect.TemperatureGauge, new Rgb(0, 120, 255), 10), s.Light);

        Assert.Equal(3, s.FanModes.Count);
        foreach (var mode in Enum.GetValues<FanMode>())
        {
            var expected = BuiltInFanModes.Default(mode);
            Assert.Equal(Pts(expected.Radiator), Pts(s.FanModes[mode].Radiator));
            Assert.Equal(Pts(expected.Case), Pts(s.FanModes[mode].Case));
        }

        Assert.Equal(
            new[] { new ColorStop(65, new Rgb(0x3B, 0x82, 0xF6)), new ColorStop(75, new Rgb(0xFA, 0xCC, 0x15)), new ColorStop(85, new Rgb(0xEF, 0x44, 0x44)) },
            s.ColorStops);
    }

    [Fact]
    public void BuiltInFanModes_HaveSpecValues()
    {
        Assert.Equal(new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 50.0), (87.0, 80.0), (92.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Quiet).Radiator));
        Assert.Equal(new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 55.0), (90.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Quiet).Case));
        Assert.Equal(new[] { (50.0, 25.0), (65.0, 35.0), (75.0, 55.0), (85.0, 80.0), (90.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Balanced).Radiator));
        Assert.Equal(new[] { (50.0, 30.0), (65.0, 40.0), (75.0, 60.0), (85.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Balanced).Case));
        Assert.Equal(new[] { (45.0, 35.0), (60.0, 50.0), (70.0, 70.0), (80.0, 90.0), (85.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Performance).Radiator));
        Assert.Equal(new[] { (45.0, 40.0), (60.0, 55.0), (70.0, 75.0), (80.0, 100.0) }, Pts(BuiltInFanModes.Default(FanMode.Performance).Case));
    }

    [Fact]
    public void BuiltInFanModes_Default_ReturnsFreshCopy()
    {
        var a = BuiltInFanModes.Default(FanMode.Balanced);
        a.Radiator = new FanCurve([new CurvePoint(1, 99)]);
        Assert.Equal(5, BuiltInFanModes.Default(FanMode.Balanced).Radiator.Points.Count);
    }

    [Fact]
    public void FanModes_DisplayNames()
    {
        Assert.Equal("Sessiz", DisplayText.FanModeName(FanMode.Quiet, Lang.Tr));
        Assert.Equal("Dengeli", DisplayText.FanModeName(FanMode.Balanced, Lang.Tr));
        Assert.Equal("Performans", DisplayText.FanModeName(FanMode.Performance, Lang.Tr));
        Assert.Equal(["Quiet", "Balanced", "Performance"], Enum.GetValues<FanMode>().Select(m => DisplayText.FanModeName(m, Lang.En)));
    }

    [Fact]
    public void ResponseSpeeds_TimeConstants()
    {
        Assert.Equal(30, ResponseSpeeds.TimeConstantSeconds(ResponseSpeed.Calm));
        Assert.Equal(15, ResponseSpeeds.TimeConstantSeconds(ResponseSpeed.Normal));
        Assert.Equal(6, ResponseSpeeds.TimeConstantSeconds(ResponseSpeed.Fast));
    }

    [Fact]
    public void ChannelRoles_FloorsAndNames()
    {
        Assert.Equal(20, ChannelRoles.MinPercent(ChannelRole.Radiator));
        Assert.Equal(80, ChannelRoles.MinPercent(ChannelRole.Pump));
        Assert.Equal(20, ChannelRoles.MinPercent(ChannelRole.Case));
        Assert.Equal(0, ChannelRoles.MinPercent(ChannelRole.Empty));

        Assert.Equal("Radyatör fanları", DisplayText.RoleName(ChannelRole.Radiator, Lang.Tr));
        Assert.Equal("Pompa", DisplayText.RoleName(ChannelRole.Pump, Lang.Tr));
        Assert.Equal("Kasa fanları", DisplayText.RoleName(ChannelRole.Case, Lang.Tr));
        Assert.Equal("Boş", DisplayText.RoleName(ChannelRole.Empty, Lang.Tr));

        Assert.Equal(ChannelRole.Radiator, ChannelRoles.LegacyRoleOf("CPU Fan"));
        Assert.Equal(ChannelRole.Pump, ChannelRoles.LegacyRoleOf("Pump Fan"));
        Assert.Equal(ChannelRole.Case, ChannelRoles.LegacyRoleOf("System Fan #3"));
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var s = new SettingsStore(FilePath).Load();
        Assert.Equal(2, s.SchemaVersion);
        Assert.Equal(FanMode.Balanced, s.FanMode);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        s.FanMode = FanMode.Performance;
        s.PowerMode = PowerMode.Efficiency;
        s.PumpPercent = 80;
        s.Light = new LightSettings(LightEffect.Breathing, new Rgb(1, 2, 3), 4);
        s.CaseFanSource = CaseFanSource.CpuOnly;
        s.Response = ResponseSpeed.Fast;
        s.StartWithWindows = true;
        s.MinimizeToTray = false;
        s.ChannelAssignments = new Dictionary<string, ChannelRole>
        {
            ["CPU Fan"] = ChannelRole.Radiator,
            ["Pump Fan"] = ChannelRole.Pump,
            ["System Fan #1"] = ChannelRole.Case,
            ["System Fan #2"] = ChannelRole.Empty,
        };
        s.FanModes[FanMode.Quiet].Case = new FanCurve([new CurvePoint(40, 30), new CurvePoint(80, 90)]);
        s.ColorStops = [new(50, new Rgb(0, 255, 0)), new(60, new Rgb(0, 0, 255)), new(80, new Rgb(255, 0, 0))];

        store.Save(s);
        var text = File.ReadAllText(FilePath);
        Assert.Contains("\"Breathing\"", text);
        Assert.Contains("\"SchemaVersion\": 2", text);
        Assert.Contains(Environment.NewLine, text);

        var l = store.Load();
        Assert.Equal(2, l.SchemaVersion);
        Assert.Equal(FanMode.Performance, l.FanMode);
        Assert.Equal(PowerMode.Efficiency, l.PowerMode);
        Assert.Equal(80, l.PumpPercent);
        Assert.Equal(s.Light, l.Light);
        Assert.Equal(CaseFanSource.CpuOnly, l.CaseFanSource);
        Assert.Equal(ResponseSpeed.Fast, l.Response);
        Assert.True(l.StartWithWindows);
        Assert.False(l.MinimizeToTray);
        Assert.Equal(s.ChannelAssignments, l.ChannelAssignments);
        Assert.Equal(ChannelRole.Empty, l.ChannelAssignments!["System Fan #2"]);
        Assert.Equal(3, l.FanModes.Count);
        Assert.Equal(new[] { (40.0, 30.0), (80.0, 90.0) }, Pts(l.FanModes[FanMode.Quiet].Case));
        Assert.Equal(Pts(BuiltInFanModes.Default(FanMode.Performance).Radiator), Pts(l.FanModes[FanMode.Performance].Radiator));
        Assert.Equal(s.ColorStops, l.ColorStops);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Load_V2_SanitizesCurvesToRoleFloors()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        s.FanModes[FanMode.Balanced].Radiator = new FanCurve([new CurvePoint(80, 50), new CurvePoint(40, 5)]);
        s.FanModes.Remove(FanMode.Quiet);
        s.PumpPercent = 50;
        s.Light = s.Light with { Brightness = 99 };
        store.Save(s);

        var l = store.Load();

        Assert.Equal(new[] { new CurvePoint(40, 20), new CurvePoint(80, 50) }, l.FanModes[FanMode.Balanced].Radiator.Points);
        Assert.Equal(3, l.FanModes.Count);
        Assert.Equal(Pts(BuiltInFanModes.Default(FanMode.Quiet).Radiator), Pts(l.FanModes[FanMode.Quiet].Radiator));
        Assert.Equal(80, l.PumpPercent);
        Assert.Equal(10, l.Light.Brightness);
    }

    [Fact]
    public void Load_V2_RepairsEmptyColorStops()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{"SchemaVersion":2,"ColorStops":[]}""");

        var l = new SettingsStore(FilePath).Load();

        Assert.Equal(ColorZones.DefaultStops, l.ColorStops);
        Assert.Equal(3, l.FanModes.Count);
    }

    [Fact]
    public void Load_V2_RepairsInvalidColorStops()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        s.ColorStops = [new(80, new Rgb(1, 1, 1)), new(70, new Rgb(2, 2, 2)), new(90, new Rgb(3, 3, 3))]; // not increasing
        store.Save(s);

        var l = store.Load();

        Assert.Equal(ColorZones.DefaultStops, l.ColorStops);
    }

    [Fact]
    public void Load_V2_RepairsNullColorStop()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{"SchemaVersion":2,"ColorStops":[null,null,null]}""");

        var l = new SettingsStore(FilePath).Load();

        Assert.Equal(ColorZones.DefaultStops, l.ColorStops);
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
        Assert.Equal(FanMode.Balanced, s.FanMode);
        Assert.Equal(3, s.FanModes.Count);
    }

    [Fact]
    public void Load_UnreadableFile_ThrowsAndLeavesFileUntouched()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{\"SchemaVersion\":2}");

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => new SettingsStore(FilePath).Load());
        }

        Assert.True(File.Exists(FilePath));
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.bozuk.json")));
        Assert.Equal("{\"SchemaVersion\":2}", File.ReadAllText(FilePath));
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
}
