// DENEME (atılacak kod): Donanımın uygulamamızla kontrol edilip edilemeyeceğini sınar.
// Kullanım:  dotnet run -- hid        -> Mystic Light denetleyicisini inceler (yönetici gerekmez)
//            dotnet run -- sensors    -> Tüm sensörleri ve fan kontrollerini listeler (yönetici + PawnIO)
//            dotnet run -- fantest    -> Radyatör fanını kısa süre %60'a çekip geri BIOS'a bırakır
using HidSharp;
using LibreHardwareMonitor.Hardware;

var mode = args.Length > 0 ? args[0] : "hid";
switch (mode)
{
    case "hid": Hid(); break;
    case "sensors": Sensors(); break;
    case "fantest": FanTest(args.Length > 1 ? args[1] : null, args.Length > 2 && args[2] == "pompa-girisinde-fan-var"); break;
    case "rgbtest": RgbTest(); break;
    case "kayit": Kayit(args.Length > 1 ? int.Parse(args[1]) : 120, args.Length > 2 ? args[2] : "olcum.csv"); break;
    default: Console.WriteLine("Bilinmeyen mod"); break;
}

// SALT OKUMA: CPU/GPU sıcaklık + yük sensörlerini ve fan devirlerini saniyede bir CSV'ye yazar.
static void Kayit(int saniye, string dosya)
{
    var pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true };
    pc.Open();
    try
    {
        IEnumerable<IHardware> All(IHardware h) => new[] { h }.Concat(h.SubHardware.SelectMany(All));
        List<ISensor> Pick()
        {
            foreach (var h in pc.Hardware.SelectMany(All)) h.Update();
            return pc.Hardware.SelectMany(All).SelectMany(h => h.Sensors)
                .Where(s => (s.Hardware.HardwareType == HardwareType.Cpu && s.SensorType is SensorType.Temperature or SensorType.Load && (s.SensorType == SensorType.Temperature || s.Name == "CPU Total"))
                         || (s.Hardware.HardwareType is HardwareType.GpuNvidia && s.SensorType == SensorType.Temperature && s.Name == "GPU Core")
                         || (s.SensorType == SensorType.Fan && s.Name is "CPU Fan" or "Pump Fan" or "System Fan #1"))
                .ToList();
        }
        var sensors = Pick();
        using var w = new StreamWriter(dosya);
        w.WriteLine("zaman;" + string.Join(";", sensors.Select(s => $"{s.Hardware.HardwareType}:{s.SensorType}:{s.Name}")));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < saniye; i++)
        {
            foreach (var h in pc.Hardware.SelectMany(All)) h.Update();
            w.WriteLine($"{sw.Elapsed.TotalSeconds:F1};" + string.Join(";", sensors.Select(s => s.Value is float v ? v.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : "")));
            w.Flush();
            Console.Write($"\r{i + 1}/{saniye} sn");
            Thread.Sleep(1000);
        }
    }
    finally { pc.Close(); }
}

static void Hid()
{
    var devs = DeviceList.Local.GetHidDevices(0x1462).ToList();
    Console.WriteLine($"MSI HID arayüz sayısı: {devs.Count}");
    foreach (var d in devs)
    {
        Console.WriteLine($"\nPID {d.ProductID:X4}  {d.DevicePath}");
        Console.WriteLine($"  Max In/Out/Feature: {d.GetMaxInputReportLength()}/{d.GetMaxOutputReportLength()}/{d.GetMaxFeatureReportLength()}");
        try { Console.WriteLine($"  Ürün: {d.GetManufacturer()} / {d.GetProductName()}"); } catch { }
        try
        {
            var desc = d.GetReportDescriptor();
            foreach (var r in desc.FeatureReports) Console.WriteLine($"  Feature rapor ID 0x{r.ReportID:X2}, uzunluk {r.Length}");
            foreach (var r in desc.OutputReports) Console.WriteLine($"  Output rapor ID 0x{r.ReportID:X2}, uzunluk {r.Length}");
            foreach (var r in desc.InputReports) Console.WriteLine($"  Input rapor ID 0x{r.ReportID:X2}, uzunluk {r.Length}");
        }
        catch (Exception e) { Console.WriteLine("  Tanımlayıcı okunamadı: " + e.Message); }

        // Yalnızca OKUMA: mevcut ışık ayarlarını feature rapordan oku (cihazı değiştirmez)
        try
        {
            using var s = d.Open();
            foreach (var r in d.GetReportDescriptor().FeatureReports)
            {
                var buf = new byte[d.GetMaxFeatureReportLength()];
                buf[0] = (byte)r.ReportID;
                try
                {
                    s.GetFeature(buf);
                    Console.WriteLine($"  Okunan 0x{r.ReportID:X2} ilk 48 bayt: {Convert.ToHexString(buf.AsSpan(0, Math.Min(48, buf.Length)))}");
                }
                catch (Exception e) { Console.WriteLine($"  0x{r.ReportID:X2} okunamadı: {e.Message}"); }
            }
        }
        catch (Exception e) { Console.WriteLine("  Açılamadı: " + e.Message); }
    }
}

// RGB yazma testi: mevcut ayarı yedekler, ARGB/RGB bölgelerini sırayla mavi-sarı-kırmızı statik yapar, sonra yedeği geri yükler.
static void RgbTest()
{
    var d = DeviceList.Local.GetHidDevices(0x1462, 0x7D77).First();
    using var s = d.Open();
    var original = new byte[761]; original[0] = 0x52; s.GetFeature(original);
    File.WriteAllBytes("rgb_yedek.bin", original);

    // 185 düzeni: on_board_led=74. Senkron modunda (bayraklar 0xA8/0x87) tüm girişler bu bölgeyi izler.
    int[] zones = { 74 };
    Console.WriteLine($"Ana bölge şu an: {Convert.ToHexString(original, 74, 10)}");
    (string ad, byte r, byte g, byte b)[] colors = { ("MAVİ", 0, 0, 255), ("SARI", 255, 180, 0), ("KIRMIZI", 255, 0, 0) };
    try
    {
        Thread.Sleep(5000);
        foreach (var c in colors)
        {
            var p = (byte[])original.Clone();
            foreach (var z in zones) { p[z] = 0x01; p[z + 1] = c.r; p[z + 2] = c.g; p[z + 3] = c.b; }
            // Referans (OpenRGB/MSI): önce mevcut durumu, ardından yeni durumu arka arkaya gönder
            var cur = new byte[761]; cur[0] = 0x52; s.GetFeature(cur);
            s.SetFeature(cur);
            s.SetFeature(p);
            Thread.Sleep(300);
            var back = new byte[761]; back[0] = 0x52; s.GetFeature(back);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} {c.ad} gönderildi; geri okunan ana bölge: {Convert.ToHexString(back, 74, 10)}");
            for (int i = 0; i < 10; i++)
            {
                Thread.Sleep(1000);
                var chk = new byte[761]; chk[0] = 0x52; s.GetFeature(chk);
                if (chk[74] != 0x01 || chk[75] != c.r) { Console.WriteLine($"  !! {i + 1}. saniyede başka bir program ayarı değiştirdi: {Convert.ToHexString(chk, 74, 10)}"); break; }
            }
        }
    }
    finally
    {
        var cur = new byte[761]; cur[0] = 0x52; s.GetFeature(cur);
        s.SetFeature(cur);
        s.SetFeature(original);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} Orijinal ayar geri yüklendi.");
    }
}

static Computer Open()
{
    var c = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true, IsControllerEnabled = true };
    c.Open();
    c.Accept(new Updater());
    return c;
}

static void Sensors()
{
    var c = Open();
    foreach (var hw in All(c.Hardware))
    {
        Console.WriteLine($"\n[{hw.HardwareType}] {hw.Name}");
        foreach (var s in hw.Sensors)
            if (s.SensorType is SensorType.Temperature or SensorType.Fan or SensorType.Control or SensorType.Load)
                Console.WriteLine($"  {s.SensorType,-12} {s.Name,-28} {s.Value,8:0.0}  {(s.Control != null ? "KONTROL EDİLEBİLİR" : "")}");
    }
    c.Close();
}

static void FanTest(string? name, bool pumpHeaderHoldsFans = false)
{
    var c = Open();
    var controls = All(c.Hardware).SelectMany(h => h.Sensors).Where(s => s.Control != null).ToList();
    var target = controls.FirstOrDefault(s => name != null && s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    if (target == null) { Console.WriteLine("Fan adı verin. Kontroller: " + string.Join(", ", controls.Select(x => x.Name))); c.Close(); return; }
    if (target.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase) && !pumpHeaderHoldsFans) { Console.WriteLine("Pompa test edilmez."); c.Close(); return; }

    var rpm = () => { c.Accept(new Updater()); return target.Hardware.Sensors.Where(s => s.SensorType == SensorType.Fan).Select(s => $"{s.Name}={s.Value:0}").ToArray(); };
    try
    {
        Console.WriteLine("Önce: " + string.Join(" ", rpm()));
        target.Control.SetSoftware(60);
        for (int i = 0; i < 6; i++) { Thread.Sleep(1000); Console.WriteLine($"%60 ({i + 1}s): " + string.Join(" ", rpm())); }
    }
    finally
    {
        target.Control.SetDefault(); // kontrolü BIOS'a geri ver
        Thread.Sleep(3000);
        Console.WriteLine("BIOS'a geri verildi: " + string.Join(" ", rpm()));
        c.Close();
    }
}

static IEnumerable<IHardware> All(IEnumerable<IHardware> hws)
{
    foreach (var h in hws) { yield return h; foreach (var s in All(h.SubHardware)) yield return s; }
}

class Updater : IVisitor
{
    public void VisitComputer(IComputer c) => c.Traverse(this);
    public void VisitHardware(IHardware h) { h.Update(); foreach (var s in h.SubHardware) s.Accept(this); }
    public void VisitSensor(ISensor s) { }
    public void VisitParameter(IParameter p) { }
}
