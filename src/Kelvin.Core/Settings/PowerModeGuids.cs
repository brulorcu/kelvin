namespace Kelvin.Core.Settings;

/// <summary>Windows 11 power mode overlay scheme GUIDs.</summary>
public static class PowerModeGuids
{
    private static readonly Guid Efficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid Performance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    public static Guid For(PowerMode mode) => mode switch
    {
        PowerMode.Efficiency => Efficiency,
        PowerMode.Balanced => Guid.Empty,
        PowerMode.Performance => Performance,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };
}
