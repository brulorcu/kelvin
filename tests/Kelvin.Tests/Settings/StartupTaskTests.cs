using System.Text;
using System.Xml.Linq;
using Kelvin.Core.Settings;
using Xunit;

namespace Kelvin.Tests.Settings;

public class StartupTaskTests
{
    private const string Exe = @"C:\P\Kelvin.exe";
    private const string User = @"PC\user";

    [Fact]
    public void CreateArgs_UsesXml() =>
        Assert.Equal(["/Create", "/TN", "Kelvin", "/XML", @"C:\T\k.xml", "/F"], StartupTask.CreateArgs(@"C:\T\k.xml"));

    private static XElement Parse(string xml) => XDocument.Parse(xml).Root!;

    private static string Val(XElement root, params string[] path)
    {
        XNamespace ns = root.Name.Namespace;
        XElement e = root;
        foreach (var n in path) e = e.Element(ns + n)!;
        return e.Value;
    }

    [Fact]
    public void CreateXml_HasSafeSettings()
    {
        var xml = StartupTask.CreateXml(Exe, User);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", xml);
        var r = Parse(xml);
        Assert.Equal("PT0S", Val(r, "Settings", "ExecutionTimeLimit"));
        Assert.Equal("false", Val(r, "Settings", "DisallowStartIfOnBatteries"));
        Assert.Equal("false", Val(r, "Settings", "StopIfGoingOnBatteries"));
        Assert.Equal("IgnoreNew", Val(r, "Settings", "MultipleInstancesPolicy"));
        Assert.Equal("HighestAvailable", Val(r, "Principals", "Principal", "RunLevel"));
        Assert.Equal("InteractiveToken", Val(r, "Principals", "Principal", "LogonType"));
        Assert.Equal(User, Val(r, "Principals", "Principal", "UserId"));
        Assert.Equal(User, Val(r, "Triggers", "LogonTrigger", "UserId"));
        Assert.Equal("PT10S", Val(r, "Triggers", "LogonTrigger", "Delay"));
        Assert.Equal("--tray", Val(r, "Actions", "Exec", "Arguments"));
        Assert.Equal(Exe, Val(r, "Actions", "Exec", "Command"));
    }

    [Fact]
    public void CreateXml_EscapesPathAndUser()
    {
        const string path = @"C:\Program Files\A & B\Kelvin.exe";
        const string user = @"DOM\a<b>";
        var r = Parse(StartupTask.CreateXml(path, user));
        Assert.Equal(path, Val(r, "Actions", "Exec", "Command"));
        Assert.Equal(user, Val(r, "Principals", "Principal", "UserId"));
    }

    [Fact]
    public void DeleteArgs_MatchesSpec() =>
        Assert.Equal(["/Delete", "/TN", "Kelvin", "/F"], StartupTask.DeleteArgs());

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void IsEnabled_UsesQueryExitCode(int exit, bool expected)
    {
        string[]? seen = null;
        bool result = StartupTask.IsEnabled(a => { seen = a; return exit; });
        Assert.Equal(expected, result);
        Assert.Equal(["/Query", "/TN", "Kelvin"], seen!);
    }

    [Fact]
    public void Enable_WritesUtf16XmlRunsCreateAndDeletesTemp()
    {
        string? path = null, content = null;
        StartupTask.Enable(Exe, User, a =>
        {
            path = a[4];
            Assert.Equal(StartupTask.CreateArgs(path), a);
            content = File.ReadAllText(path, Encoding.Unicode);
            return 0;
        });
        Assert.Equal(StartupTask.CreateXml(Exe, User), content);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Enable_NonZeroExit_ThrowsAndDeletesTemp()
    {
        string? path = null;
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Enable(Exe, User, a => { path = a[4]; return 5; }));
        Assert.Contains("5", ex.Message);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Disable_NonZeroExit_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Disable(_ => 7));
        Assert.Contains("7", ex.Message);
    }
}
