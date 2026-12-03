namespace Kelvin.Core.Settings;

/// <summary>Logon scheduled task ("Kelvin") that starts the app elevated in the tray without a UAC prompt. <c>run</c> executes schtasks.exe and returns its exit code.</summary>
public static class StartupTask
{
    private const string TaskName = "Kelvin";

    public static string[] CreateArgs(string exePath) =>
        ["/Create", "/TN", TaskName, "/TR", $"\"{exePath}\" --tray", "/SC", "ONLOGON", "/RL", "HIGHEST", "/DELAY", "0000:10", "/F"];

    public static string[] DeleteArgs() => ["/Delete", "/TN", TaskName, "/F"];

    public static bool IsEnabled(Func<string[], int> run) => run(["/Query", "/TN", TaskName]) == 0;

    public static void Enable(string exePath, Func<string[], int> run) =>
        Check(run(CreateArgs(exePath)), "Başlangıç görevi oluşturulamadı");

    public static void Disable(Func<string[], int> run) =>
        Check(run(DeleteArgs()), "Başlangıç görevi silinemedi");

    private static void Check(int exitCode, string message)
    {
        if (exitCode != 0) throw new InvalidOperationException($"{message} (çıkış kodu {exitCode}).");
    }
}
