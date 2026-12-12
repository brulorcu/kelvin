namespace Kelvin.Core.Settings;

public enum ResponseSpeed { Calm, Normal, Fast }

public static class ResponseSpeeds
{
    /// <summary>Fan EMA time constant in seconds: Sakin 30, Normal 15, Hızlı 6.</summary>
    public static double TimeConstantSeconds(ResponseSpeed speed) => speed switch
    {
        ResponseSpeed.Calm => 30,
        ResponseSpeed.Normal => 15,
        ResponseSpeed.Fast => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(speed)),
    };
}
