using System.Diagnostics;
using Kelvin.Core.Settings;

namespace Kelvin.App.Services;

/// <summary>Runs schtasks.exe hidden and returns its exit code (-1 on failure or timeout).</summary>
public static class SchtasksRunner
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Creates the logon task for the current user (also used by the installer via --baslangic-ac).</summary>
    public static void EnableStartup() =>
        StartupTask.Enable(Environment.ProcessPath ?? "", System.Security.Principal.WindowsIdentity.GetCurrent().Name, Run);

    public static int Run(string[] args)
    {
        try
        {
            var info = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var a in args) info.ArgumentList.Add(a);

            using var process = Process.Start(info);
            if (process == null) return -1;
            // Drain output so a full pipe can never block the child.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (process.WaitForExit(Timeout)) return process.ExitCode;
            try { process.Kill(); } catch { }
            return -1;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "schtasks çalıştırılamadı");
            return -1;
        }
    }
}
