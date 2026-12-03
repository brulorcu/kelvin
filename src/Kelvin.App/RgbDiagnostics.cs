using System.IO;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;
using Kelvin.Hardware;

namespace Kelvin.App;

/// <summary>Headless flicker test (<c>--rgb-tarama</c>): sweeps the hue for 30 s, restores the backup, writes %AppData%\Kelvin\rgb-tarama.txt.</summary>
public static class RgbDiagnostics
{
    private const int Steps = 30;

    public static void Run()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kelvin");
        Directory.CreateDirectory(dir);
        var resultPath = Path.Combine(dir, "rgb-tarama.txt");
        try
        {
            using var device = new MysticLightDevice(Path.Combine(dir, "rgb_yedek.bin"));
            if (!device.IsAvailable)
            {
                File.WriteAllText(resultPath, $"{DateTime.Now:s} Mystic Light cihazi bulunamadi (1462:7D77).");
                return;
            }
            try
            {
                for (int i = 0; i < Steps; i++)
                {
                    double hue = (((240 - 8.0 * i) % 360) + 360) % 360;
                    device.Apply(LightEffect.Static, Rgb.FromHsv(hue, 1, 1), 10);
                    Thread.Sleep(1000);
                }
            }
            finally
            {
                device.RestoreBackup();
            }
            File.WriteAllText(resultPath, $"{DateTime.Now:s} Tarama tamamlandi ({Steps} adim, 8 derece/sn); yedek geri yuklendi. Cihaz kullanilabilir: {device.IsAvailable}.");
        }
        catch (Exception ex)
        {
            File.WriteAllText(resultPath, "Tarama basarisiz: " + ex.Message);
        }
    }
}
