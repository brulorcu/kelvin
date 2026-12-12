using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Settings;

public sealed class MigrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kelvin-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "ayarlar.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static string FixturePath => Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", "ayarlar_v1.json");

    [Fact]
    public void IsV1_DetectsMissingSchemaVersion()
    {
        Assert.True(SettingsMigration.IsV1("""{"ActiveProfile":"Sessiz"}"""));
        Assert.False(SettingsMigration.IsV1("""{"SchemaVersion":2}"""));
    }

    [Fact]
    public void Migrate_RealV1File_KeepsQuietCurvesAndEfficiency()
    {
        var s = SettingsMigration.FromV1(File.ReadAllText(FixturePath));

        Assert.Equal(2, s.SchemaVersion);
        Assert.Equal(FanMode.Quiet, s.FanMode);
        Assert.Equal(PowerMode.Efficiency, s.PowerMode);
        Assert.Equal(100, s.PumpPercent);
        Assert.Equal(new LightSettings(LightEffect.TemperatureGauge, new Rgb(0, 120, 255), 10), s.Light);
        Assert.False(s.StartWithWindows);
        Assert.True(s.MinimizeToTray);
        Assert.Equal(CaseFanSource.MaxCpuGpu, s.CaseFanSource);
        Assert.Equal(ResponseSpeed.Normal, s.Response);

        Assert.Equal(
            new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 50.0), (87.0, 80.0), (92.0, 100.0) },
            s.FanModes[FanMode.Quiet].Radiator.Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(
            new[] { (50.0, 20.0), (70.0, 30.0), (80.0, 55.0), (90.0, 100.0) },
            s.FanModes[FanMode.Quiet].Case.Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(
            new[] { (45.0, 35.0), (60.0, 50.0), (70.0, 70.0), (80.0, 90.0), (85.0, 100.0) },
            s.FanModes[FanMode.Performance].Radiator.Points.Select(p => (p.TempC, p.Percent)));

        Assert.Equal(
            new[] { new ColorStop(65, new Rgb(0x3B, 0x82, 0xF6)), new ColorStop(75, new Rgb(0xFA, 0xCC, 0x15)), new ColorStop(85, new Rgb(0xEF, 0x44, 0x44)) },
            s.ColorStops);

        var expected = new Dictionary<string, ChannelRole>
        {
            ["CPU Fan"] = ChannelRole.Radiator,
            ["Pump Fan"] = ChannelRole.Pump,
        };
        for (int i = 1; i <= 6; i++) expected[$"System Fan #{i}"] = ChannelRole.Case;
        Assert.Equal(expected, s.ChannelAssignments);
    }

    [Fact]
    public void Load_V1File_WritesV1BackupAndSavesV2()
    {
        Directory.CreateDirectory(_dir);
        var original = File.ReadAllBytes(FixturePath);
        File.WriteAllBytes(FilePath, original);

        var s = new SettingsStore(FilePath).Load();

        Assert.Equal(FanMode.Quiet, s.FanMode);
        var backup = Path.Combine(_dir, "ayarlar.v1.json");
        Assert.True(File.Exists(backup));
        Assert.Equal(original, File.ReadAllBytes(backup));
        Assert.Contains("\"SchemaVersion\": 2", File.ReadAllText(FilePath));
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.bozuk.json")));

        // A second load reads the v2 file as-is and leaves the backup alone.
        var again = new SettingsStore(FilePath).Load();
        Assert.Equal(FanMode.Quiet, again.FanMode);
        Assert.Equal(original, File.ReadAllBytes(backup));
    }

    [Fact]
    public void Migrate_V1WithUserProfileAndUnknownActive_FallsBackToBalanced()
    {
        const string json = """
        {
          "Profiles": [
            { "Name": "Oyun", "IsBuiltIn": false, "Curves": {}, "PumpPercent": 80, "PowerMode": "Performance",
              "Light": { "Effect": "Static", "Color": { "R": 1, "G": 2, "B": 3, "Hue": 210 }, "Brightness": 4 } }
          ],
          "ActiveProfile": "Oyun"
        }
        """;

        var s = SettingsMigration.FromV1(json);

        Assert.Equal(FanMode.Balanced, s.FanMode);
        Assert.Equal(PowerMode.Performance, s.PowerMode);
        Assert.Equal(80, s.PumpPercent);
        Assert.Equal(new LightSettings(LightEffect.Static, new Rgb(1, 2, 3), 4), s.Light);
        // Built-in curves are missing from this file: defaults fill in.
        Assert.Equal(5, s.FanModes[FanMode.Balanced].Radiator.Points.Count);
    }

    [Fact]
    public void Migrate_CustomBuiltInCurves_AreReadFromTheFile()
    {
        const string json = """
        {
          "Profiles": [
            { "Name": "Sessiz", "IsBuiltIn": true, "PumpPercent": 100, "PowerMode": "Efficiency",
              "Curves": {
                "CPU Fan": { "Points": [ { "TempC": 41, "Percent": 33 }, { "TempC": 77, "Percent": 66 } ] },
                "System Fan #1": { "Points": [ { "TempC": 42, "Percent": 34 }, { "TempC": 78, "Percent": 67 }, { "TempC": 90, "Percent": 100 } ] }
              } }
          ],
          "ActiveProfile": "Sessiz"
        }
        """;

        var s = SettingsMigration.FromV1(json);

        Assert.Equal(new[] { (41.0, 33.0), (77.0, 66.0) },
            s.FanModes[FanMode.Quiet].Radiator.Points.Select(p => (p.TempC, p.Percent)));
        Assert.Equal(new[] { (42.0, 34.0), (78.0, 67.0), (90.0, 100.0) },
            s.FanModes[FanMode.Quiet].Case.Points.Select(p => (p.TempC, p.Percent)));
    }

    [Fact]
    public void Migrate_MalformedCurves_FallBackToDefaults()
    {
        const string json = """
        {
          "Profiles": [
            { "Name": "Sessiz", "Curves": {
                "CPU Fan": { "Points": [ { "TempC": 41, "Percent": 33 }, { "TempC": 77 } ] },
                "System Fan #1": { "Points": [] } } }
          ],
          "ActiveProfile": "Sessiz"
        }
        """;

        var s = SettingsMigration.FromV1(json);
        var d = BuiltInFanModes.Default(FanMode.Quiet);

        Assert.Equal(d.Radiator.Points, s.FanModes[FanMode.Quiet].Radiator.Points);
        Assert.Equal(d.Case.Points, s.FanModes[FanMode.Quiet].Case.Points);
    }
}
