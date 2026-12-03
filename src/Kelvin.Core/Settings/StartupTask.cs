using System.Security;
using System.Text;

namespace Kelvin.Core.Settings;

/// <summary>
/// Logon scheduled task ("Kelvin") that starts the app elevated in the tray without a UAC prompt.
/// Created from XML so it has no execution time limit and keeps running on battery.
/// <c>run</c> executes schtasks.exe and returns its exit code.
/// </summary>
public static class StartupTask
{
    private const string TaskName = "Kelvin";

    public static string[] CreateArgs(string xmlPath) => ["/Create", "/TN", TaskName, "/XML", xmlPath, "/F"];

    public static string[] DeleteArgs() => ["/Delete", "/TN", TaskName, "/F"];

    public static string CreateXml(string exePath, string userId)
    {
        string exe = SecurityElement.Escape(exePath);
        string user = SecurityElement.Escape(userId);
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Kelvin donanım kontrolü</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                  <Delay>PT10S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <Enabled>true</Enabled>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{exe}</Command>
                  <Arguments>--tray</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    public static bool IsEnabled(Func<string[], int> run) => run(["/Query", "/TN", TaskName]) == 0;

    public static void Enable(string exePath, string userId, Func<string[], int> run)
    {
        string path = Path.Combine(Path.GetTempPath(), $"kelvin-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(path, CreateXml(exePath, userId), Encoding.Unicode);
            Check(run(CreateArgs(path)), "Başlangıç görevi oluşturulamadı");
        }
        finally
        {
            try { File.Delete(path); } catch { /* temp file, best effort */ }
        }
    }

    public static void Disable(Func<string[], int> run) =>
        Check(run(DeleteArgs()), "Başlangıç görevi silinemedi");

    private static void Check(int exitCode, string message)
    {
        if (exitCode != 0) throw new InvalidOperationException($"{message} (çıkış kodu {exitCode}).");
    }
}
