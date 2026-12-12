using Kelvin.Core.Safety;

namespace Kelvin.Core.Settings;

public enum ChannelRole { Radiator, Pump, Case, Empty }

public static class ChannelRoles
{
    public static double MinPercent(ChannelRole role) => role switch
    {
        ChannelRole.Radiator => SafetyLimits.RadiatorMin,
        ChannelRole.Pump => SafetyLimits.PumpMin,
        ChannelRole.Case => SafetyLimits.CaseMin,
        _ => 0,
    };

    /// <summary>The fixed 1.0 header-to-role mapping, used for migration and until the user's wiring is saved.</summary>
    public static ChannelRole LegacyRoleOf(string channelId) => channelId switch
    {
        "CPU Fan" => ChannelRole.Radiator,
        "Pump Fan" => ChannelRole.Pump,
        _ => ChannelRole.Case,
    };

    public static string DisplayName(ChannelRole role) => role switch
    {
        ChannelRole.Radiator => "Radyatör fanları",
        ChannelRole.Pump => "Pompa",
        ChannelRole.Case => "Kasa fanları",
        _ => "Boş",
    };
}
