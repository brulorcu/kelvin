using Kelvin.Core.Settings;

namespace Kelvin.Tests.Settings;

public sealed class LanguageSettingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kelvin-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "ayarlar.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private AppSettings LoadJson(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, json);
        return new SettingsStore(FilePath).Load();
    }

    [Fact]
    public void Default_FollowsWindows() => Assert.Null(AppSettings.CreateDefault().Language);

    [Fact]
    public void V2FileWithoutField_LoadsUnchanged_WithNullLanguage()
    {
        var s = LoadJson("""{"SchemaVersion":2,"FanMode":"Quiet","MinimizeToTray":false}""");

        Assert.Null(s.Language);
        Assert.Equal(FanMode.Quiet, s.FanMode);
        Assert.False(s.MinimizeToTray);
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.bozuk.json")));
    }

    [Theory]
    [InlineData("\"en\"", "en")]
    [InlineData("\"tr\"", "tr")]
    [InlineData("\"EN\"", "en")]
    [InlineData("\"fr\"", null)]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("5", null)]          // a wrong type must not make the whole file "bozuk"
    [InlineData("{\"x\":1}", null)]
    [InlineData("[\"en\"]", null)]
    public void Load_SanitizesLanguage(string value, string? expected)
    {
        var s = LoadJson($$"""{"SchemaVersion":2,"Language":{{value}},"FanMode":"Performance"}""");

        Assert.Equal(expected, s.Language);
        Assert.Equal(FanMode.Performance, s.FanMode); // the rest of the file still loads
        Assert.False(File.Exists(Path.Combine(_dir, "ayarlar.bozuk.json")));
    }

    [Fact]
    public void SaveThenLoad_KeepsLanguage()
    {
        var store = new SettingsStore(FilePath);
        var s = AppSettings.CreateDefault();
        s.Language = "en";
        store.Save(s);

        Assert.Contains("\"Language\": \"en\"", File.ReadAllText(FilePath));
        Assert.Equal("en", store.Load().Language);
    }

    [Fact]
    public void V1File_MigratesWithNullLanguage()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", "ayarlar_v1.json");
        Directory.CreateDirectory(_dir);
        File.Copy(fixture, FilePath);

        Assert.Null(new SettingsStore(FilePath).Load().Language);
    }
}
