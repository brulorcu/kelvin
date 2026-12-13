using Kelvin.Core.Localization;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Wiring;

/// <summary>Which roles the user may pick for a header, given what the last probe saw on it.</summary>
public static class ManualRoleRules
{
    private static readonly ChannelRole[] PumpOnly = [ChannelRole.Pump];

    private static readonly ChannelRole[] AllRoles =
        [ChannelRole.Radiator, ChannelRole.Pump, ChannelRole.Case, ChannelRole.Empty];

    public static IReadOnlyList<ChannelRole> Allowed(ProbeClass probe) =>
        probe == ProbeClass.PumpLike ? PumpOnly : AllRoles;

    public static Phrase? Reason(ProbeClass probe) =>
        probe == ProbeClass.PumpLike ? Phrase.Of("wiring_pump_reason") : null;
}
