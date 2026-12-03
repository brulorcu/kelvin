using System.IO;
using System.Text;
using Kelvin.Core.Hardware;
using Kelvin.Hardware;

namespace Kelvin.App;

/// <summary>Headless hardware diagnostic (<c>--tani</c>): writes sensors and fan channels to %AppData%\Kelvin\tani.txt.</summary>
public static class Diagnostics
{
    public static void Run()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kelvin");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "tani.txt");
        try
        {
            using var hw = new LhmHardware();
            var snap = hw.Read();
            Thread.Sleep(1000);
            snap = hw.Read(); // second pass so rate-based sensors settle

            var sb = new StringBuilder();
            sb.AppendLine($"Kelvin tani - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            sb.AppendLine($"CPU sicakligi (C): {Fmt(snap.CpuTempC)}");
            sb.AppendLine($"GPU sicakligi (C): {Fmt(snap.GpuTempC)}");
            sb.AppendLine($"CPU yuku (%):      {Fmt(snap.CpuLoad)}");
            sb.AppendLine($"GPU yuku (%):      {Fmt(snap.GpuLoad)}");
            sb.AppendLine();
            sb.AppendLine($"Kanallar ({hw.Channels.Count}): {string.Join(", ", hw.Channels)}");
            sb.AppendLine();
            sb.AppendLine("Kasa/radyator/pompa fanlari:");
            foreach (var f in snap.Fans) sb.AppendLine($"  {f.ChannelId,-16} devir={Fmt(f.Rpm)} rpm  hiz={Fmt(f.Percent)} %");
            sb.AppendLine("GPU fanlari (salt okunur):");
            foreach (var f in snap.GpuFans) sb.AppendLine($"  {f.ChannelId,-16} devir={Fmt(f.Rpm)} rpm  hiz={Fmt(f.Percent)} %");
            File.WriteAllText(path, sb.ToString());
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, "Tani basarisiz:" + Environment.NewLine + ex);
        }
    }

    private static string Fmt(double? v) => v is { } d ? d.ToString("0.#") : "yok";
}
