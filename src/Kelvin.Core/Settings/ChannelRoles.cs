using Kelvin.Core.Safety;

namespace Kelvin.Core.Settings;

public enum ChannelRole { Radiator, Pump, Case }

public static class ChannelRoles
{
    public static ChannelRole RoleOf(string channelId) => channelId switch
    {
        "CPU Fan" => ChannelRole.Radiator,
        "Pump Fan" => ChannelRole.Pump,
        _ => ChannelRole.Case,
    };

    public static double MinPercent(string channelId) => RoleOf(channelId) switch
    {
        ChannelRole.Radiator => SafetyLimits.RadiatorMin,
        ChannelRole.Pump => SafetyLimits.PumpMin,
        _ => SafetyLimits.CaseMin,
    };
}
