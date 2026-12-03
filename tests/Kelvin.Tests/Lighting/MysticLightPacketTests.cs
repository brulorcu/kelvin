using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Lighting;

public class MysticLightPacketTests
{
    private static byte[] Fixture() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Lighting", "Fixtures", "rapor52.bin"));

    [Fact]
    public void Static_WritesEffectColorAndKeepsSyncFlags()
    {
        var f = Fixture();
        var r = MysticLightPacket.WithMainZone(f, LightEffect.Static, new Rgb(10, 20, 30), 5);
        Assert.Equal(1, r[74]);
        Assert.Equal(10, r[75]); Assert.Equal(20, r[76]); Assert.Equal(30, r[77]);
        Assert.Equal(f[78] & 0x83, r[78] & 0x83);
        Assert.Equal(f[82], r[82]);
        Assert.Equal(0x87, r[82]);
        for (int i = 0; i < f.Length; i++)
        {
            if (i is >= 74 and <= 78 or 184) continue;
            Assert.Equal(f[i], r[i]);
        }
    }

    [Fact]
    public void Brightness_IsEncodedInBits2To6()
    {
        var r = MysticLightPacket.WithMainZone(Fixture(), LightEffect.Static, new Rgb(1, 2, 3), 5);
        Assert.Equal(5, (r[78] >> 2) & 0x1F);
    }

    [Fact]
    public void Brightness_IsClampedTo0To10()
    {
        Assert.Equal(10, (MysticLightPacket.WithMainZone(Fixture(), LightEffect.Static, default, 99)[78] >> 2) & 0x1F);
        Assert.Equal(0, (MysticLightPacket.WithMainZone(Fixture(), LightEffect.Static, default, -4)[78] >> 2) & 0x1F);
    }

    [Fact]
    public void Gauge_WritesStaticEffect() =>
        Assert.Equal(1, MysticLightPacket.WithMainZone(Fixture(), LightEffect.TemperatureGauge, new Rgb(1, 2, 3), 5)[74]);

    [Fact]
    public void Off_WritesEffectZero()
    {
        var f = Fixture();
        var r = MysticLightPacket.WithMainZone(f, LightEffect.Off, new Rgb(9, 9, 9), 5);
        Assert.Equal(0, r[74]);
        Assert.Equal(9, r[75]);
    }

    [Fact]
    public void Breathing_WritesEffectTwo() =>
        Assert.Equal(2, MysticLightPacket.WithMainZone(Fixture(), LightEffect.Breathing, new Rgb(1, 2, 3), 5)[74]);

    [Fact]
    public void SaveDataByte_IsZero()
    {
        var f = Fixture();
        f[184] = 1;
        Assert.Equal(0, MysticLightPacket.WithMainZone(f, LightEffect.Static, default, 5)[184]);
    }

    [Fact]
    public void DoesNotMutateInput()
    {
        var f = Fixture();
        var copy = (byte[])f.Clone();
        MysticLightPacket.WithMainZone(f, LightEffect.Static, new Rgb(1, 2, 3), 7);
        Assert.Equal(copy, f);
    }

    [Fact]
    public void WrongLength_Throws() =>
        Assert.Throws<ArgumentException>(() => MysticLightPacket.WithMainZone(new byte[10], LightEffect.Static, default, 5));

    [Fact]
    public void WrongReportId_Throws()
    {
        var f = Fixture();
        f[0] = 0x51;
        Assert.Throws<ArgumentException>(() => MysticLightPacket.WithMainZone(f, LightEffect.Static, default, 5));
    }
}
