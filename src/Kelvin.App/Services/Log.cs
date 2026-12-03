using System.IO;

namespace Kelvin.App.Services;

/// <summary>Tiny file logger: %AppData%\Kelvin\kelvin.log, never throws, truncated above 1 MB.</summary>
public static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();
    private static readonly string Path_ = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kelvin", "kelvin.log");

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                var info = new FileInfo(Path_);
                if (info.Exists && info.Length > MaxBytes) File.WriteAllText(Path_, "");
                File.AppendAllText(Path_, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
        }
        catch { /* logging must never break the app */ }
    }

    public static void Error(Exception ex, string context) => Write($"{context}: {ex}");
}
