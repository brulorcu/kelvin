using Kelvin.Core.Settings;
using Xunit;

namespace Kelvin.Tests.Settings;

public class StartupTaskTests
{
    [Fact]
    public void CreateArgs_MatchesSpec()
    {
        Assert.Equal(
            ["/Create", "/TN", "Kelvin", "/TR", "\"C:\\P\\Kelvin.exe\" --tray", "/SC", "ONLOGON", "/RL", "HIGHEST", "/DELAY", "0000:10", "/F"],
            StartupTask.CreateArgs(@"C:\P\Kelvin.exe"));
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
    public void Enable_RunsCreateArgs()
    {
        string[]? seen = null;
        StartupTask.Enable(@"C:\P\Kelvin.exe", a => { seen = a; return 0; });
        Assert.Equal(StartupTask.CreateArgs(@"C:\P\Kelvin.exe"), seen);
    }

    [Fact]
    public void Enable_NonZeroExit_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Enable(@"C:\P\Kelvin.exe", _ => 5));
        Assert.Contains("5", ex.Message);
    }

    [Fact]
    public void Disable_NonZeroExit_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Disable(_ => 7));
        Assert.Contains("7", ex.Message);
    }
}
