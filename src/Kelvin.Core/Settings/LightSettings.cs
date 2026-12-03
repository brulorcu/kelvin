using Kelvin.Core.Lighting;

namespace Kelvin.Core.Settings;

public enum LightEffect { TemperatureGauge, Static, Breathing, Off }

public sealed record LightSettings(LightEffect Effect, Rgb Color, int Brightness)
{
    public LightSettings() : this(LightEffect.TemperatureGauge, new Rgb(0, 120, 255), 10) { }
}
