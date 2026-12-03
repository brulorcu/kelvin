using System.Runtime.InteropServices;
using Kelvin.Core.Hardware;
using Kelvin.Core.Settings;

namespace Kelvin.Hardware;

/// <summary>Sets the Windows 11 power mode overlay via powrprof.dll.</summary>
public sealed class PowerModeService : IPowerModeService
{
    [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
    private static extern uint PowerSetActiveOverlayScheme(Guid overlaySchemeGuid);

    public bool TrySet(PowerMode mode)
    {
        try
        {
            return PowerSetActiveOverlayScheme(PowerModeGuids.For(mode)) == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
