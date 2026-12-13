using System.Globalization;
using System.Text.RegularExpressions;
using Kelvin.Core.Localization;

namespace Kelvin.Tests.Localization;

public class LocalizationTests
{
    private static readonly Regex Placeholder = new(@"\{(\d+)(?:[,:][^}]*)?\}", RegexOptions.Compiled);

    [Fact]
    public void EveryKey_HasNonEmptyText_InBothLanguages()
    {
        var tr = Strings.Table(Lang.Tr);
        var en = Strings.Table(Lang.En);

        Assert.NotEmpty(tr);
        Assert.Equal(tr.Keys.OrderBy(k => k, StringComparer.Ordinal), en.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var key in tr.Keys)
        {
            Assert.False(string.IsNullOrWhiteSpace(tr[key]), $"Turkish text missing: {key}");
            Assert.False(string.IsNullOrWhiteSpace(en[key]), $"English text missing: {key}");
        }
    }

    [Fact]
    public void FormatPlaceholders_MatchBetweenLanguages()
    {
        var tr = Strings.Table(Lang.Tr);
        var en = Strings.Table(Lang.En);
        foreach (var key in tr.Keys)
        {
            Assert.True(Indexes(tr[key]).SetEquals(Indexes(en[key])), $"Placeholders differ: {key}");
            // Every text must survive string.Format with its own placeholder count (no stray braces).
            var args = Enumerable.Range(0, Indexes(tr[key]).DefaultIfEmpty(-1).Max() + 1).Select(i => (object)"x").ToArray();
            _ = string.Format(CultureInfo.InvariantCulture, tr[key], args);
            _ = string.Format(CultureInfo.InvariantCulture, en[key], args);
        }
    }

    [Fact]
    public void Get_And_Format()
    {
        Assert.Equal("Pompa", Strings.Get(Lang.Tr, "role_pump"));
        Assert.Equal("Pump", Strings.Get(Lang.En, "role_pump"));
        Assert.Equal("%48", Strings.Format(Lang.Tr, "percent", "48"));
        Assert.Equal("48%", Strings.Format(Lang.En, "percent", "48"));
        Assert.Equal("no_such_key", Strings.Get(Lang.En, "no_such_key")); // a missing key shows itself, never throws
    }

    [Fact]
    public void Phrase_RendersPerLanguage_AndComparesByValue()
    {
        var a = Phrase.Of("wiring_mismatch", "CPU Fan");
        var b = Phrase.Of("wiring_mismatch", "CPU Fan");

        Assert.Equal("Kablolar değişmiş görünüyor: pompa artık CPU Fan girişinde.", a.Render(Lang.Tr));
        Assert.Equal("Cables appear swapped: the pump is now on the CPU Fan header.", a.Render(Lang.En));
        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, Phrase.Of("wiring_mismatch", "Pump Fan"));
        Assert.True(Phrase.Empty.IsEmpty);
        Assert.Equal("", Phrase.Empty.Render(Lang.En));
    }

    [Theory]
    [InlineData("tr", "en-US", Lang.Tr)]
    [InlineData("en", "tr-TR", Lang.En)]
    [InlineData("EN", "tr-TR", Lang.En)]
    [InlineData(null, "tr-TR", Lang.Tr)]
    [InlineData(null, "en-US", Lang.En)]
    [InlineData(null, "de-DE", Lang.En)]
    [InlineData("fr", "tr-TR", Lang.Tr)] // unknown value: follows Windows
    public void Resolve_SettingOrWindowsLanguage(string? setting, string ui, Lang expected) =>
        Assert.Equal(expected, Languages.Resolve(setting, CultureInfo.GetCultureInfo(ui)));

    [Theory]
    [InlineData("tr", "tr")]
    [InlineData(" EN ", "en")]
    [InlineData("fr", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Normalize_KnownCodesOnly(string? value, string? expected) =>
        Assert.Equal(expected, Languages.Normalize(value));

    /// <summary>Every key the sources look up (C# and XAML) exists in the tables, and every table key is used.</summary>
    [Fact]
    public void SourceKeys_AllExist_AndNoKeyIsUnused()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var csUse = new Regex(@"(?:Strings\.(?:Get|Format)\(\s*\w+\s*,\s*|Phrase\.Of\(\s*|Loc\.[TF]\(\s*)""([^""]+)""");
        var xamlUse = new Regex(@"\{l:Loc\s+(\w+)\s*\}");

        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var regex = file.EndsWith(".cs", StringComparison.Ordinal) ? csUse
                : file.EndsWith(".xaml", StringComparison.Ordinal) ? xamlUse : null;
            if (regex is null) continue;
            foreach (Match m in regex.Matches(File.ReadAllText(file))) used.Add(m.Groups[1].Value);
        }

        var table = Strings.Table(Lang.Tr);
        var missing = used.Where(k => !table.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
        var unused = table.Keys.Where(k => !used.Contains(k)).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "Missing keys: " + string.Join(", ", missing));
        Assert.True(unused.Count == 0, "Unused keys: " + string.Join(", ", unused));
    }

    private static HashSet<int> Indexes(string text) =>
        Placeholder.Matches(text).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Kelvin.Core"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
