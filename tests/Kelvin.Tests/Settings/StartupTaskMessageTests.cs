using Kelvin.Core.Localization;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Settings;

public class StartupTaskMessageTests
{
    [Fact]
    public void Failure_CarriesTheMessageInBothLanguages()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Disable(_ => 7));

        Assert.Equal("Başlangıç görevi silinemedi (çıkış kodu 7).", ex.Message); // unchanged Turkish text
        Assert.Equal("Couldn't remove the startup task (exit code 7).", StartupTask.MessageOf(ex)?.Render(Lang.En));
        Assert.Null(StartupTask.MessageOf(new InvalidOperationException("x")));
    }

    [Fact]
    public void CreateFailure_English()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => StartupTask.Enable("k.exe", "u", _ => 5));
        Assert.Equal("Başlangıç görevi oluşturulamadı (çıkış kodu 5).", ex.Message);
        Assert.Equal("Couldn't create the startup task (exit code 5).", StartupTask.MessageOf(ex)?.Render(Lang.En));
    }
}
