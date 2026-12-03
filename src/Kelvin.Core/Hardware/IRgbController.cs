using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Hardware;

public interface IRgbController
{
    bool IsAvailable { get; }
    void Apply(LightEffect effect, Rgb color, int brightness);
    void RestoreBackup();
}
