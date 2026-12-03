namespace Kelvin.Core.Hardware;

public interface ISensorSource
{
    SensorSnapshot Read();
}
