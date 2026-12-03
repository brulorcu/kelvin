namespace Kelvin.Core.Hardware;

public record FanReading(string ChannelId, double? Rpm, double? Percent);

public record SensorSnapshot(
    double? CpuTempC,
    double? GpuTempC,
    double? CpuLoad,
    double? GpuLoad,
    IReadOnlyList<FanReading> Fans,
    IReadOnlyList<FanReading> GpuFans);
