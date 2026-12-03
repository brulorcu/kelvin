using Kelvin.Core.Fans;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;
using Xunit;

namespace Kelvin.Tests.Settings;

public class ProfileOpsTests
{
    [Fact]
    public void UniqueName_ReturnsBaseWhenFree() =>
        Assert.Equal("Yeni profil", ProfileOps.UniqueName(["Sessiz"], "Yeni profil"));

    [Fact]
    public void UniqueName_AppendsNumberCaseInsensitive() =>
        Assert.Equal("Yeni profil 3", ProfileOps.UniqueName(["YENI PROFIL", "yeni profil 2"], "Yeni profil"));

    [Fact]
    public void CopyOf_IsDeepAndNotBuiltIn()
    {
        var source = BuiltInProfiles.Default(BuiltInProfiles.Quiet);
        var copy = ProfileOps.CopyOf(source, "Benim");

        Assert.Equal("Benim", copy.Name);
        Assert.False(copy.IsBuiltIn);
        Assert.Equal(source.PowerMode, copy.PowerMode);
        Assert.Equal(source.PumpPercent, copy.PumpPercent);
        Assert.Equal(source.Light, copy.Light);
        Assert.Equal(source.Curves.Keys, copy.Curves.Keys);
        Assert.NotSame(source.Curves, copy.Curves);
        Assert.NotSame(source.Curves["CPU Fan"], copy.Curves["CPU Fan"]);
        Assert.Equal(source.Curves["CPU Fan"].Points, copy.Curves["CPU Fan"].Points);

        copy.Curves["CPU Fan"] = new FanCurve([new CurvePoint(50, 50)]);
        Assert.NotEqual(source.Curves["CPU Fan"].Points.Count, copy.Curves["CPU Fan"].Points.Count);
    }

    private static AppSettings WithCustom()
    {
        var s = AppSettings.CreateDefault();
        s.Profiles.Add(ProfileOps.CopyOf(s.Profiles[0], "Özel"));
        s.Profiles.Add(ProfileOps.CopyOf(s.Profiles[0], "Başka"));
        return s;
    }

    [Fact]
    public void CanRename_AllowsFreeName() =>
        Assert.True(ProfileOps.CanRename(WithCustom(), "Özel", "Yeni ad"));

    [Fact]
    public void CanRename_AllowsSameNameDifferentCase() =>
        Assert.True(ProfileOps.CanRename(WithCustom(), "Özel", "ÖZEL"));

    [Theory]
    [InlineData("Sessiz", "Yeni")]   // built-in
    [InlineData("Özel", "")]
    [InlineData("Özel", "   ")]
    [InlineData("Özel", "başka")]    // used by other
    [InlineData("Özel", "Dengeli")]  // used by built-in
    [InlineData("Yok", "Yeni")]      // unknown
    public void CanRename_Rejects(string oldName, string newName) =>
        Assert.False(ProfileOps.CanRename(WithCustom(), oldName, newName));

    [Fact]
    public void Delete_RemovesCustom()
    {
        var s = WithCustom();
        ProfileOps.Delete(s, "Özel");
        Assert.DoesNotContain(s.Profiles, p => p.Name == "Özel");
        Assert.Equal(BuiltInProfiles.Balanced, s.ActiveProfile);
    }

    [Fact]
    public void Delete_ActiveFallsBackToBalanced()
    {
        var s = WithCustom();
        s.ActiveProfile = "Özel";
        ProfileOps.Delete(s, "Özel");
        Assert.Equal("Dengeli", s.ActiveProfile);
    }

    [Fact]
    public void Delete_KeepsOtherActive()
    {
        var s = WithCustom();
        s.ActiveProfile = "Başka";
        ProfileOps.Delete(s, "Özel");
        Assert.Equal("Başka", s.ActiveProfile);
    }

    [Fact]
    public void Delete_NoOpForBuiltInAndUnknown()
    {
        var s = WithCustom();
        int count = s.Profiles.Count;
        ProfileOps.Delete(s, "Sessiz");
        ProfileOps.Delete(s, "Yok");
        Assert.Equal(count, s.Profiles.Count);
    }
}
