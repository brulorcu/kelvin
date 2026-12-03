using Kelvin.Core.Diagnostics;

namespace Kelvin.Tests.Diagnostics;

public class MsiServiceCheckTests
{
    [Fact]
    public void RunningConflicts_ReturnsOnlyRunningMsiServices()
    {
        var running = new HashSet<string> { "MSI_Center_Service", "MSI_Case_Service", "Unrelated" };

        var result = MsiServiceCheck.RunningConflicts(running.Contains);

        Assert.Equal(new[] { "MSI_Center_Service", "MSI_Case_Service" }, result);
    }

    [Fact]
    public void RunningConflicts_NoneRunning_ReturnsEmpty() =>
        Assert.Empty(MsiServiceCheck.RunningConflicts(_ => false));

    [Fact]
    public void RunningConflicts_ThrowingProbe_IsTreatedAsNotRunning() =>
        Assert.Empty(MsiServiceCheck.RunningConflicts(_ => throw new InvalidOperationException()));
}
