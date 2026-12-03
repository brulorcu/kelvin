using Kelvin.Core.Fans;

namespace Kelvin.Tests.Fans;

public class FanCurveTests
{
    private static FanCurve Sample() =>
        new([new(50, 25), new(65, 35), new(75, 55), new(85, 80), new(90, 100)]);

    [Fact]
    public void Evaluate_BelowFirstPoint_ReturnsFirstValue() => Assert.Equal(25, Sample().Evaluate(40));

    [Fact]
    public void Evaluate_Between_Interpolates() => Assert.Equal(30, Sample().Evaluate(57.5), 3);

    [Fact]
    public void Evaluate_AboveLastPoint_ReturnsLastValue() => Assert.Equal(100, Sample().Evaluate(99));

    [Fact]
    public void Evaluate_ExactPoint_ReturnsPointValue() => Assert.Equal(55, Sample().Evaluate(75), 3);

    [Fact]
    public void Evaluate_SinglePoint_ReturnsConstant()
    {
        var c = new FanCurve([new(60, 40)]);
        Assert.Equal(40, c.Evaluate(10));
        Assert.Equal(40, c.Evaluate(100));
    }

    [Fact]
    public void Evaluate_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new FanCurve([]).Evaluate(50));

    [Fact]
    public void Sanitized_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new FanCurve([]).Sanitized(20));

    [Fact]
    public void Sanitized_SortsClampsAndDropsDuplicates()
    {
        var s = new FanCurve([new(80, 50), new(40, 5), new(40, 10)]).Sanitized(20);
        Assert.Equal([new CurvePoint(40, 20), new CurvePoint(80, 50)], s.Points);
    }

    [Fact]
    public void Sanitized_ClampsAbove100()
    {
        var s = new FanCurve([new(40, 30), new(90, 130)]).Sanitized(20);
        Assert.Equal([new CurvePoint(40, 30), new CurvePoint(90, 100)], s.Points);
    }
}
