using System.Globalization;
using System.Security;
using System.Text;
using Kelvin.Core.Localization;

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
            int code = run(CreateArgs(path));
            if (code != 0) throw Failure(Phrase.Of("startup_create_failed", Code(code)));
        }
        finally
        {
            try { File.Delete(path); } catch { /* temp file, best effort */ }
        }
    }

    public static void Disable(Func<string[], int> run)
    {
        int code = run(DeleteArgs());
        if (code != 0) throw Failure(Phrase.Of("startup_delete_failed", Code(code)));
    }

    /// <summary>The text to show for a failure thrown here; null for any other exception.</summary>
    public static Phrase? MessageOf(Exception ex) => ex.Data[PhraseKey] as Phrase;

    private const string PhraseKey = "Kelvin.Phrase";

    private static string Code(int exitCode) => exitCode.ToString(CultureInfo.InvariantCulture);

    /// <summary>An <see cref="InvalidOperationException"/> whose message is the Turkish text; the phrase rides along for the UI.</summary>
    private static InvalidOperationException Failure(Phrase text)
    {
        var ex = new InvalidOperationException(text.ToString());
        ex.Data[PhraseKey] = text;
        return ex;
    }
}
