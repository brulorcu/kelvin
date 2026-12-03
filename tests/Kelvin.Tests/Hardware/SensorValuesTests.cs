using Kelvin.Core.Hardware;
using Xunit;

namespace Kelvin.Tests.Hardware;

public class SensorValuesTests
{
    [Theory]
    [InlineData(54.9f)]
    [InlineData(0.5f)]
    public void Temperature_ValidValue_IsReturned(float raw) =>
        Assert.Equal(raw, SensorValues.Temperature(raw));

    [Fact]
    public void Temperature_Zero_IsNull() => Assert.Null(SensorValues.Temperature(0f));

    [Fact]
    public void Temperature_Negative_IsNull() => Assert.Null(SensorValues.Temperature(-3f));

    [Fact]
    public void Temperature_Null_IsNull() => Assert.Null(SensorValues.Temperature(null));

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Temperature_NonFinite_IsNull(float raw) => Assert.Null(SensorValues.Temperature(raw));
}
