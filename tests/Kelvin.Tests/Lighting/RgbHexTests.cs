using Kelvin.Core.Lighting;
using Xunit;

namespace Kelvin.Tests.Lighting;

public class RgbHexTests
{
    [Fact]
    public void ToHex_FormatsUpperCase() => Assert.Equal("#00AAFF", RgbHex.ToHex(new Rgb(0, 170, 255)));

    [Theory]
    [InlineData("#FF8000", 255, 128, 0)]
    [InlineData("ff8000", 255, 128, 0)]
    [InlineData("  #0a0B0c ", 10, 11, 12)]
    public void TryParse_Accepts(string text, byte r, byte g, byte b)
    {
        Assert.True(RgbHex.TryParse(text, out var rgb));
        Assert.Equal(new Rgb(r, g, b), rgb);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("#FFF")]
    [InlineData("#GG0000")]
    [InlineData("#FF00000")]
    [InlineData("#+F0000")]
    public void TryParse_Rejects(string? text) => Assert.False(RgbHex.TryParse(text, out _));
}
