using Kelvin.Core.Settings;
using Xunit;

namespace Kelvin.Tests.Settings;

public class PowerModeGuidsTests
{
    [Fact]
    public void Guids_MatchSpec()
    {
        Assert.Equal(Guid.Parse("961cc777-2547-4f9d-8174-7d86181b8a7a"), PowerModeGuids.For(PowerMode.Efficiency));
        Assert.Equal(Guid.Empty, PowerModeGuids.For(PowerMode.Balanced));
        Assert.Equal(Guid.Parse("ded574b5-45a0-4f42-8737-46345c09c238"), PowerModeGuids.For(PowerMode.Performance));
    }
}
