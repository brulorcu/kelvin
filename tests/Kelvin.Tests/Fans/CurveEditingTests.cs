using Kelvin.Core.Fans;

namespace Kelvin.Tests.Fans;

public class CurveEditingTests
{
    private static FanCurve Sample() => new([new(50, 25), new(65, 35), new(75, 55), new(85, 80), new(90, 100)]);

    [Fact]
    public void MovePoint_ClampsBetweenNeighbors()
    {
        var left = CurveEditing.MovePoint(Sample(), 2, 10, 55, 20);
        Assert.Equal(66, left.Points[2].TempC);
        var right = CurveEditing.MovePoint(Sample(), 2, 99, 55, 20);
        Assert.Equal(84, right.Points[2].TempC);
        var first = CurveEditing.MovePoint(Sample(), 0, 5, 25, 20);
        Assert.Equal(20, first.Points[0].TempC);
        var last = CurveEditing.MovePoint(Sample(), 4, 150, 100, 20);
        Assert.Equal(100, last.Points[4].TempC);
    }

    [Fact]
    public void MovePoint_ClampsPercentToFloor()
    {
        Assert.Equal(20, CurveEditing.MovePoint(Sample(), 1, 65, 5, 20).Points[1].Percent);
        Assert.Equal(100, CurveEditing.MovePoint(Sample(), 1, 65, 140, 20).Points[1].Percent);
    }

    [Fact]
    public void MovePoint_RoundsAndKeepsOtherPoints()
    {
        var c = CurveEditing.MovePoint(Sample(), 1, 66.4, 40.6, 20);
        Assert.Equal(new CurvePoint(66, 41), c.Points[1]);
        Assert.Equal(Sample().Points[0], c.Points[0]);
        Assert.Equal(Sample().Points[2], c.Points[2]);
    }

    [Fact]
    public void MovePoint_BadIndex_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CurveEditing.MovePoint(Sample(), 5, 50, 50, 20));

    [Fact]
    public void RemovePoint_KeepsAtLeastTwo()
    {
        var c = new FanCurve([new(50, 30), new(80, 90)]);
        Assert.Equal(c.Points, CurveEditing.RemovePoint(c, 0).Points);
        Assert.Equal(4, CurveEditing.RemovePoint(Sample(), 2).Points.Count);
    }

    [Fact]
    public void AddPoint_InsertsInOrderOnCurve()
    {
        var c = CurveEditing.AddPoint(Sample(), 57.5, 20);
        Assert.Equal(6, c.Points.Count);
        Assert.Equal(new CurvePoint(58, 30), c.Points[1]); // Evaluate(58) = 25 + 10*8/15 ~= 30.3
    }

    [Fact]
    public void AddPoint_MaxEight()
    {
        var c = Sample();
        c = CurveEditing.AddPoint(c, 55, 20);
        c = CurveEditing.AddPoint(c, 60, 20);
        c = CurveEditing.AddPoint(c, 70, 20);
        Assert.Equal(8, c.Points.Count);
        Assert.Equal(c.Points, CurveEditing.AddPoint(c, 80, 20).Points);
    }

    [Fact]
    public void AddPoint_TooCloseToExisting_Unchanged()
    {
        Assert.Equal(Sample().Points, CurveEditing.AddPoint(Sample(), 65.4, 20).Points);
        Assert.Equal(Sample().Points, CurveEditing.AddPoint(Sample(), 10, 20).Points);
    }
}
