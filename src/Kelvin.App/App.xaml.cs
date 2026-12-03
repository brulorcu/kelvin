using System.Windows;

namespace Kelvin.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("--tani"))
        {
            Diagnostics.Run();
            Shutdown(0);
            return;
        }
        if (e.Args.Contains("--rgb-tarama"))
        {
            RgbDiagnostics.Run();
            Shutdown(0);
            return;
        }
        base.OnStartup(e);
    }
}
