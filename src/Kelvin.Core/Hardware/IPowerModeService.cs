using Kelvin.Core.Settings;

namespace Kelvin.Core.Hardware;

public interface IPowerModeService
{
    bool TrySet(PowerMode mode);
}
