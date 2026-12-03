# Kelvin — Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** MSI PRO B650M-A WIFI sistemi için sıcaklık takibi, fan eğrileri, CPU sıcaklığına göre RGB ve profilleri tek, hafif, Türkçe bir WPF uygulamasında sunmak ve `Kelvin-Kurulum.exe` olarak paketlemek.

**Architecture:** `Kelvin.Core` donanımdan bağımsız, birim testli tüm mantığı (eğri, yumuşatma, güvenlik, renk ölçeği, profiller, ayarlar, kontrol motoru) içerir ve donanımı arayüzler üzerinden görür. `Kelvin.Hardware` bu arayüzleri LibreHardwareMonitorLib, HidSharp ve powrprof.dll ile gerçekler. `Kelvin.App` WPF-UI arayüzü, tepsi ve 1 saniyelik arka plan döngüsüdür.

**Tech Stack:** .NET 10, WPF + WPF-UI (`WPF-UI`, `WPF-UI.Tray`), CommunityToolkit.Mvvm, LibreHardwareMonitorLib 0.9.6 (PawnIO), HidSharp 2.6.4, xUnit, Inno Setup 6.

**Spec:** `DonanimKontrol/docs/2026-12-03-donanim-kontrol-tasarim.md` — her görevde birlikte okunur. Donanım gerçekleri `DonanimKontrol/deneme/Program.cs` deneme kodunda doğrulandı.

**Çalışma adı:** "Kelvin" (kullanıcı henüz kesinleştirmedi; değişirse `Kelvin` → yeni ad bul-değiştir).

## Global Constraints

- Kök klasör: `C:\Users\HASAN\Desktop\claoud ortam\DonanimKontrol`. Kod `src/`, testler `tests/`, kurulum `installer/`. `deneme/` derlemeye dahil edilmez.
- Hedef: Core `net10.0`; Hardware ve App `net10.0-windows`; RID `win-x64`.
- Arayüz metinleri Türkçe. Ağ erişimi, telemetri, reklam yok.
- Boşta hedef: < %1 CPU, < 150 MB RAM.
- Alt sınırlar: radyatör fanları ≥ %20, kasa fanları ≥ %20, pompa ≥ %80 (pompa yalnızca 80 veya 100).
- Acil durum: CPU ≥ 95 °C veya GPU ≥ 88 °C art arda 3 sn → tüm fanlar ve pompa %100; CPU < 88 °C **ve** GPU < 80 °C olunca biter.
- Sensör kaybı: art arda 3 tur değer yok. CPU kaybı → tüm fanlar %100 + uyarı. Yalnızca GPU kaybı → kasa fanları yalnız CPU'yu izler, uyarı yok.
- Yumuşatma: sıcaklık 5 sn ortalama; hız değişimi ≤ %5/sn; düşüşte 3 °C gecikme payı.
- Renk ölçeği varsayılanı: 55 °C mavi (0,0,255), 70 °C sarı (255,180,0), 85 °C kırmızı (255,0,0); HSV ton geçişi; ton farkı ≥ 4° ise gönder.
- Fan kanal kimlikleri LHM kontrol adlarıdır: `CPU Fan`, `Pump Fan`, `System Fan #1` … `System Fan #6`. Varsayılan görünen adlar: "Radyatör Fanları", "Pompa", "Kasa Fanları".
- CPU sıcaklığı: CPU donanımındaki `Core (Tctl/Tdie)`; GPU sıcaklığı: `GPU Core`.
- Ayar dosyası: `%AppData%\Kelvin\ayarlar.json`; bozuksa `ayarlar.bozuk.json` olarak saklanıp varsayılanla devam. RGB yedeği: `%AppData%\Kelvin\rgb_yedek.bin`.
- Mystic Light: HID 1462:7D77, feature rapor `0x52`, 761 bayt; ana bölge ofset 74 (efekt 74, R 75, G 76, B 77, hız+parlaklık 78, R2 79-81, bayraklar 82, dolgu 83); `save_data` ofset 184 = 0; yazma: oku → aynen gönder → yeniyi gönder. Efekt: 0 kapalı, 1 statik, 2 nefes. Parlaklık ofset 78 bit 2–6 (0–10); bit 7 ve 0–1 korunur; ofset 82 korunur.
- Güç modu GUID'leri: verimlilik `961cc777-2547-4f9d-8174-7d86181b8a7a`, dengeli `00000000-0000-0000-0000-000000000000`, performans `ded574b5-45a0-4f42-8737-46345c09c238`.
- MSI servisleri: `MSI_Center_Service`, `Mystic_Light_Service`, `MSI_Case_Service` — yalnızca uyarı, dokunma.
- OpenRGB kodu kopyalanmaz (GPL); yalnızca protokol bilgisi.
- Her komut `C:\Users\HASAN\Desktop\claoud ortam\DonanimKontrol` içinde çalıştırılır. Test komutu: `dotnet test tests/Kelvin.Tests`.

## Review Focus

1. **Uykudan uyanma:** Uyanınca fan kontrolü yeniden alınmalı, etkin profil ve ışık yeniden uygulanmalı (Task 9 testi `Resume_ReappliesProfileAndLight`).
2. **Elle düzenlenmiş/bozuk ayar dosyası:** Sırasız noktalar veya alt sınır altı değerler çökme değil, düzeltme ile yüklenmeli (Task 5 testi `Load_SanitizesUnsortedAndBelowFloorCurves`).
3. **RGB denetleyicisi yok/meşgul:** Uygulama ışıksız çalışmaya devam etmeli, fan kontrolü etkilenmemeli (Task 9 testi `Tick_RgbFailure_DoesNotAffectFans`).
4. **Çalışırken yeni fan takılması / boş girişte devir görünmesi:** Devri > 0 olan kanal kasa eğrisinin kopyasıyla yönetime girmeli (Task 9 testi `Tick_NewSpinningChannel_GetsCaseCurve`).
5. **İkinci kopya açılması (otomatik başlatma + elle açma):** İkinci kopya hemen kapanıp ilkinin penceresini öne getirmeli (Task 10 elle doğrulama adımı 5).

---

### Task 1: Çözüm iskeleti ve fan eğrisi

**Files:**
- Create: `Kelvin.sln`, `.gitignore` (bin/, obj/, *.user, deneme/bin, deneme/obj), `Directory.Build.props` (Nullable enable, ImplicitUsings enable, LangVersion latest)
- Create: `src/Kelvin.Core/Kelvin.Core.csproj`, `src/Kelvin.Hardware/Kelvin.Hardware.csproj`, `src/Kelvin.App/Kelvin.App.csproj` (WPF, `net10.0-windows`), `tests/Kelvin.Tests/Kelvin.Tests.csproj` (xUnit, Core referansı)
- Create: `src/Kelvin.Core/Fans/FanCurve.cs`
- Test: `tests/Kelvin.Tests/Fans/FanCurveTests.cs`

**Interfaces:**
- Produces: `public sealed record CurvePoint(double TempC, double Percent);` · `public sealed record FanCurve(IReadOnlyList<CurvePoint> Points) { double Evaluate(double tempC); FanCurve Sanitized(double minPercent); }`

- [ ] **Step 1:** `git init`, iskeleti oluştur, `dotnet build` → 0 hata.
- [ ] **Step 2: Failing tests**

```csharp
var c = new FanCurve([new(50,25), new(65,35), new(75,55), new(85,80), new(90,100)]);
Assert.Equal(25, c.Evaluate(40));     // ilk noktanın altı → ilk değer
Assert.Equal(30, c.Evaluate(57.5), 3); // doğrusal ara değer
Assert.Equal(100, c.Evaluate(99));    // son noktanın üstü → son değer
// Sanitized: sıralar, yüzdeyi [min,100] aralığına kırpar, aynı sıcaklıktaki tekrarları atar
var s = new FanCurve([new(80,50), new(40,5), new(40,10)]).Sanitized(20);
Assert.Equal([new CurvePoint(40,20), new CurvePoint(80,50)], s.Points);
```
- [ ] **Step 3:** `dotnet test tests/Kelvin.Tests` → FAIL (tip yok).
- [ ] **Step 4:** `FanCurve.Evaluate` ve `Sanitized`'ı yaz. Tek noktalı eğri sabit değer döner; boş eğri `ArgumentException`.
- [ ] **Step 5:** Testler PASS.
- [ ] **Step 6:** Commit `feat: çözüm iskeleti ve fan eğrisi`.

### Task 2: Yumuşatma, gecikme payı, hız rampası

**Files:**
- Create: `src/Kelvin.Core/Fans/RollingAverage.cs`, `HysteresisFilter.cs`, `Ramp.cs`, `ChannelRegulator.cs`
- Test: `tests/Kelvin.Tests/Fans/RegulatorTests.cs`

**Interfaces:**
- Consumes: `FanCurve`
- Produces: `RollingAverage(int window) { double Add(double v); }` · `HysteresisFilter(double band = 3) { double Apply(double tempC); }` · `static class Ramp { double Step(double current, double target, double seconds, double maxPerSecond = 5); }` · `ChannelRegulator(FanCurve curve, double minPercent) { double Current {get;} double Update(double smoothedTempC, double seconds); void Reset(double percent); FanCurve Curve {get; set;} }`

- [ ] **Step 1: Failing tests**

```csharp
var avg = new RollingAverage(5);
foreach (var v in new[]{60,60,60,60.0}) avg.Add(v);
Assert.Equal(62, avg.Add(70), 3);                // (60,60,60,60,70)
Assert.Equal(64, avg.Add(70), 3);                // pencere kayar: (60,60,60,70,70)
var h = new HysteresisFilter(3);
Assert.Equal(70, h.Apply(70));
Assert.Equal(70, h.Apply(68));                   // 3 °C pay içinde: değişmez
Assert.Equal(69, h.Apply(66));                   // payı aştı: 66 + 3
Assert.Equal(55, Ramp.Step(50, 80, 1));          // en fazla +5/sn
Assert.Equal(80, Ramp.Step(78, 80, 1));
var r = new ChannelRegulator(new FanCurve([new(50,20), new(90,100)]), 20);
r.Reset(20); Assert.Equal(25, r.Update(90, 1));  // rampa ile
```
Gecikme payı algoritması:
```
if t >= eff: eff = t
else if t < eff - band: eff = t + band
return eff
```
- [ ] **Step 2:** FAIL doğrula. **Step 3:** Uygula. `ChannelRegulator.Update` = hysteresis → curve → max(min) → ramp. **Step 4:** PASS. **Step 5:** Commit `feat: fan yumuşatma ve rampa`.

### Task 3: Güvenlik izleyicisi

**Files:**
- Create: `src/Kelvin.Core/Safety/SafetyMonitor.cs`, `src/Kelvin.Core/Safety/SafetyLimits.cs` (sabitler: `RadiatorMin=20`, `CaseMin=20`, `PumpMin=80`, `CpuEmergency=95`, `GpuEmergency=88`, `CpuRelease=88`, `GpuRelease=80`, `EmergencySeconds=3`, `LostTicks=3`)
- Test: `tests/Kelvin.Tests/Safety/SafetyMonitorTests.cs`

**Interfaces:**
- Produces: `public sealed record SafetyState(bool Emergency, bool CpuLost, bool GpuLost);` · `SafetyMonitor { SafetyState Update(double? cpuC, double? gpuC, double seconds); }` (NaN = null)

- [ ] **Step 1: Failing tests** — adları ve iddiaları:
  - `Cpu95For3Seconds_TriggersEmergency`: 95,95 → false; üçüncü 95 → `Emergency == true`.
  - `Cpu95BriefSpike_DoesNotTrigger`: 95,95,90,95 → hep false.
  - `Emergency_ReleasesOnlyBelowBothReleaseTemps`: acil durumdayken (90, 70) → true; (87, 81) → true; (87, 79) → false.
  - `Gpu88For3Seconds_TriggersEmergency`.
  - `CpuMissing3Ticks_SetsCpuLost`: null,null → false; üçüncü null → `CpuLost`; değer gelince false.
  - `GpuMissing3Ticks_SetsGpuLostOnly`: `GpuLost == true`, `Emergency == false`.
- [ ] **Step 2:** FAIL. **Step 3:** Uygula. **Step 4:** PASS. **Step 5:** Commit `feat: güvenlik kuralları`.

### Task 4: Sıcaklık → renk ölçeği

**Files:**
- Create: `src/Kelvin.Core/Lighting/Rgb.cs`, `ColorStop.cs`, `TemperatureColorScale.cs`
- Test: `tests/Kelvin.Tests/Lighting/ColorScaleTests.cs`

**Interfaces:**
- Produces: `public readonly record struct Rgb(byte R, byte G, byte B) { double Hue {get;} }` · `public sealed record ColorStop(double TempC, Rgb Color);` · `TemperatureColorScale(IReadOnlyList<ColorStop> stops) { Rgb Evaluate(double tempC); static IReadOnlyList<ColorStop> Default {get;} static bool ShouldSend(Rgb last, Rgb next, double minHueDelta = 4); }`

- [ ] **Step 1: Failing tests**

```csharp
var s = new TemperatureColorScale(TemperatureColorScale.Default);
Assert.Equal(new Rgb(0,0,255), s.Evaluate(40));
Assert.Equal(new Rgb(255,180,0), s.Evaluate(70));
Assert.Equal(new Rgb(255,0,0), s.Evaluate(95));
Assert.InRange(s.Evaluate(62.5).Hue, 139, 143);   // mavi(240) ile sarı(~42) arası ortası ≈141
Assert.False(TemperatureColorScale.ShouldSend(new(0,0,255), new(0,10,255)));
Assert.True(TemperatureColorScale.ShouldSend(new(0,0,255), new(0,128,255)));
```
- [ ] **Step 2:** FAIL. **Step 3:** HSV'ye çevir; iki durak arası ton, doygunluk, parlaklık doğrusal (ton sarmalanmaz); geri RGB. **Step 4:** PASS. **Step 5:** Commit `feat: sıcaklık renk ölçeği`.

### Task 5: Profiller ve ayar deposu

**Files:**
- Create: `src/Kelvin.Core/Settings/Profile.cs`, `LightSettings.cs`, `AppSettings.cs`, `BuiltInProfiles.cs`, `SettingsStore.cs`, `ChannelRoles.cs`
- Test: `tests/Kelvin.Tests/Settings/SettingsTests.cs`

**Interfaces:**
- Consumes: `FanCurve`, `ColorStop`, `Rgb`
- Produces:
  - `enum PowerMode { Efficiency, Balanced, Performance }` · `enum LightEffect { TemperatureGauge, Static, Breathing, Off }` · `enum CaseFanSource { MaxCpuGpu, CpuOnly }` · `enum ChannelRole { Radiator, Pump, Case }`
  - `record LightSettings(LightEffect Effect, Rgb Color, int Brightness)` (varsayılan: Gauge, (0,120,255), 10)
  - `class Profile { string Name; bool IsBuiltIn; Dictionary<string,FanCurve> Curves; int PumpPercent; PowerMode PowerMode; LightSettings Light; }`
  - `class AppSettings { List<Profile> Profiles; string ActiveProfile; List<ColorStop> ColorStops; Dictionary<string,string> ChannelNames; CaseFanSource CaseFanSource; bool StartWithWindows; bool MinimizeToTray; }`
  - `static class ChannelRoles { ChannelRole RoleOf(string channelId); double MinPercent(string channelId); }` (`CPU Fan`→Radiator, `Pump Fan`→Pump, diğerleri→Case)
  - `static class BuiltInProfiles { IReadOnlyList<Profile> Create(); Profile Default(string name); }` — tasarım §8 tablosundaki değerler aynen; `CPU Fan` radyatör eğrisi, `System Fan #1` kasa eğrisi, Pompa 100.
  - `SettingsStore(string path) { AppSettings Load(); void Save(AppSettings s); }` (System.Text.Json, girintili, enum'lar metin)

- [ ] **Step 1: Failing tests**
  - `BuiltIns_HaveSpecValues`: Sessiz `CPU Fan` noktaları = (50,20),(70,30),(80,50),(87,80),(92,100); Performans güç modu `Performance`; üçünün de `PumpPercent == 100`.
  - `Load_MissingFile_ReturnsDefaultsWithDengeliActive`.
  - `Save_ThenLoad_RoundTrips`.
  - `Load_CorruptJson_RenamesToBozukAndReturnsDefaults`: dosyaya `"{bozuk"` yaz → `ayarlar.bozuk.json` var, sonuç varsayılan.
  - `Load_SanitizesUnsortedAndBelowFloorCurves`: `CPU Fan` eğrisi (80,50),(40,5) → yüklenince (40,20),(80,50); `PumpPercent` 50 → 80.
- [ ] **Step 2:** FAIL. **Step 3:** Uygula (yüklemede her eğri `Sanitized(ChannelRoles.MinPercent(id))`, pompa 80/100'e yuvarlanır, eksik hazır profiller eklenir). **Step 4:** PASS. **Step 5:** Commit `feat: profiller ve ayarlar`.

### Task 6: Donanım arayüzleri ve LibreHardwareMonitor uygulaması

**Files:**
- Create: `src/Kelvin.Core/Hardware/ISensorSource.cs`, `IFanController.cs`, `IRgbController.cs`, `IPowerModeService.cs`, `SensorSnapshot.cs`
- Create: `src/Kelvin.Hardware/LhmHardware.cs`
- Modify: `src/Kelvin.Hardware/Kelvin.Hardware.csproj` (LibreHardwareMonitorLib 0.9.6, Core referansı)

**Interfaces:**
- Produces:
  - `record FanReading(string ChannelId, double? Rpm, double? Percent);`
  - `record SensorSnapshot(double? CpuTempC, double? GpuTempC, double? CpuLoad, double? GpuLoad, IReadOnlyList<FanReading> Fans, IReadOnlyList<FanReading> GpuFans);`
  - `interface ISensorSource { SensorSnapshot Read(); }`
  - `interface IFanController { IReadOnlyList<string> Channels {get;} void Set(string channelId, double percent); void ReleaseAll(); }`
  - `interface IRgbController { bool IsAvailable {get;} void Apply(LightEffect effect, Rgb color, int brightness); void RestoreBackup(); }`
  - `interface IPowerModeService { bool TrySet(PowerMode mode); }`
  - `sealed class LhmHardware : ISensorSource, IFanController, IDisposable` — tek `Computer` (CPU, GPU, Motherboard açık); `Read()` her çağrıda `Update`; fanlar NCT6687D alt donanımındaki `Fan`/`Control` sensörleri; `Set` → `Control.SetSoftware`; `ReleaseAll` → her kontrolde `SetDefault`.

- [ ] **Step 1:** Uygula; derle → 0 hata.
- [ ] **Step 2: Elle doğrulama** — `Kelvin.App`'e geçici olmayan bir tanı argümanı ekle: `Kelvin.exe --tani` sonuçları `%AppData%\Kelvin\tani.txt`'ye yazar (anlık görüntü + kanallar). Yönetici olarak çalıştır; beklenen: CPU sıcaklığı sayı, `CPU Fan`/`Pump Fan`/`System Fan #1` devirleri > 0, 8 kanal listeli.
- [ ] **Step 3:** Commit `feat: LibreHardwareMonitor donanım katmanı`.

### Task 7: Mystic Light RGB

**Files:**
- Create: `src/Kelvin.Core/Lighting/MysticLightPacket.cs`
- Create: `src/Kelvin.Hardware/MysticLightDevice.cs` (HidSharp 2.6.4)
- Create: `tests/Kelvin.Tests/Lighting/Fixtures/rapor52.bin` (kaynak: `deneme/rgb_yedek.bin`)
- Test: `tests/Kelvin.Tests/Lighting/MysticLightPacketTests.cs`

**Interfaces:**
- Consumes: `IRgbController`, `LightEffect`, `Rgb`
- Produces: `static class MysticLightPacket { const int Length = 761; const int MainZone = 74; byte[] WithMainZone(byte[] current, LightEffect effect, Rgb color, int brightness); }` · `sealed class MysticLightDevice : IRgbController, IDisposable { MysticLightDevice(string backupPath); }`

- [ ] **Step 1: Failing tests** (fixture ile):
  - `Static_WritesEffectColorAndKeepsSyncFlags`: sonuç[74]=1, [75..77]=(10,20,30), [78] & 0x83 == fixture[78] & 0x83, [82] == fixture[82] (0x87), diğer tüm baytlar fixture ile aynı.
  - `Brightness_IsEncodedInBits2To6`: brightness 5 → `(r[78] >> 2) & 0x1F == 5`.
  - `Gauge_WritesStaticEffect` (Gauge statik olarak yazılır), `Off_WritesEffectZero`, `Breathing_WritesEffectTwo`.
  - `SaveDataByte_IsZero`: r[184]==0.
  - `WrongLength_Throws`.
- [ ] **Step 2:** FAIL. **Step 3:** `WithMainZone`'u yaz; `MysticLightDevice`: cihaz yoksa `IsAvailable=false` ve çağrılar no-op; ilk açılışta yedek dosyası yoksa okunan raporu yedek olarak yaz; `Apply` = oku → aynen gönder → yeniyi gönder; HID istisnası yakalanır, `IsAvailable=false` olur ve bir sonraki `Apply`'da yeniden açmayı dener. **Step 4:** PASS.
- [ ] **Step 5: Titreme denemesi (elle)** — `Kelvin.exe --rgb-tarama`: 30 sn boyunca tonu her saniye 8° kaydırarak `Apply` çağırır, sonra yedeği geri yükler. Kullanıcıya sorulur: "Geçişlerde ışık sönüp yanıyor mu?" Evet ise `Kelvin.Core` içindeki `LightingTiming.MinIntervalSeconds` = 5 ve `MinHueDelta` = 10; hayır ise 1 ve 4. Sonucu commit mesajına yaz.
- [ ] **Step 6:** Commit `feat: Mystic Light RGB denetimi`.

### Task 8: Windows güç modu

**Files:**
- Create: `src/Kelvin.Hardware/PowerModeService.cs`, `src/Kelvin.Core/Settings/PowerModeGuids.cs`
- Test: `tests/Kelvin.Tests/Settings/PowerModeGuidsTests.cs`

**Interfaces:**
- Produces: `static class PowerModeGuids { Guid For(PowerMode m); }` · `sealed class PowerModeService : IPowerModeService` (`[DllImport("powrprof.dll")] uint PowerSetActiveOverlayScheme(Guid g)`; 0 → true; istisna/≠0 → false)

- [ ] **Step 1:** Test `Guids_MatchSpec` — üç GUID Global Constraints'teki değerlerle aynı. **Step 2:** FAIL. **Step 3:** Uygula. **Step 4:** PASS. **Step 5: Elle:** `--tani` çıktısına performans → dengeli geçişini ekle; Windows Ayarlar > Güç'te modun değiştiği görülür. **Step 6:** Commit `feat: Windows güç modu`.

### Task 9: Kontrol motoru

**Files:**
- Create: `src/Kelvin.Core/Engine/ControlEngine.cs`, `EngineState.cs`, `LightingTiming.cs`
- Test: `tests/Kelvin.Tests/Engine/ControlEngineTests.cs` (+ `Fakes.cs`: `FakeSensors`, `FakeFans`, `FakeRgb`, `FakePower`)

**Interfaces:**
- Consumes: Task 2–8'in tümü
- Produces:
  - `record ChannelState(string Id, string DisplayName, ChannelRole Role, double? Rpm, double TargetPercent);`
  - `record EngineState(SensorSnapshot Sensors, double? CpuAvgC, double? GpuAvgC, SafetyState Safety, IReadOnlyList<ChannelState> Channels, Rgb? LightColor, string ActiveProfile, bool RgbAvailable);`
  - `sealed class ControlEngine(ISensorSource s, IFanController f, IRgbController rgb, IPowerModeService power, Func<AppSettings> settings) { EngineState Tick(double seconds); void ApplyActiveProfile(); void OnResume(); void Shutdown(); event Action<EngineState>? Updated; }`

Kurallar (tasarım §8–9): CPU/GPU 5 sn ortalama; `Radiator` kaynak CPU; `Case` kaynak `MaxCpuGpu` ise max(CPU,GPU), GPU kaybı veya `CpuOnly` ise CPU; pompa = profil `PumpPercent`; acil durum veya CPU kaybı → tüm kanallar 100 ve regülatörler 100'e `Reset`; Gauge'da renk `ShouldSend` ve `LightingTiming.MinIntervalSeconds` koşuluyla; diğer efektler yalnızca profil uygulanınca bir kez gönderilir.

- [ ] **Step 1: Failing tests**
  - `Tick_Normal_SetsRadiatorFromCurve`: CPU 75 sabit, yeterli tur → `CPU Fan` hedefi Dengeli eğrisinde 55'e yakınsar.
  - `Tick_PumpAlwaysProfileValue`: pompa her turda 100 (Sessiz'de de).
  - `Tick_Emergency_AllChannels100Immediately`: CPU 96 üç tur → aynı turda tüm `Set` çağrıları 100.
  - `Tick_CpuLost_AllChannels100`.
  - `Tick_GpuLost_CaseFollowsCpu`: CPU 60, GPU null → kasa hedefi CPU'ya göre.
  - `Tick_NewSpinningChannel_GetsCaseCurve`: `System Fan #2` devri 0 → 900 olunca yönetilmeye başlar, etkin profile kasa eğrisi kopyası eklenir.
  - `Tick_GaugeSendsColorOnlyOnChange`: aynı sıcaklıkta ikinci turda `FakeRgb.ApplyCount` artmaz.
  - `Tick_RgbFailure_DoesNotAffectFans`: `FakeRgb` istisna atar → fan `Set` çağrıları yine yapılır, `RgbAvailable == false`.
  - `ApplyActiveProfile_SetsPowerModeAndLight`.
  - `Resume_ReappliesProfileAndLight`.
  - `Shutdown_ReleasesFansAndRestoresLights`: `ReleaseAll` ve `RestoreBackup` birer kez.
- [ ] **Step 2:** FAIL. **Step 3:** Uygula. **Step 4:** PASS. **Step 5:** Commit `feat: kontrol motoru`.

### Task 10: Uygulama kabuğu (pencere, tepsi, döngü, yaşam döngüsü)

**Files:**
- Modify: `src/Kelvin.App/Kelvin.App.csproj` (WPF-UI, WPF-UI.Tray, CommunityToolkit.Mvvm; Hardware referansı; `app.manifest` `requireAdministrator`; `ApplicationIcon`)
- Create: `src/Kelvin.App/App.xaml(.cs)`, `MainWindow.xaml(.cs)`, `Services/EngineHost.cs`, `Services/SingleInstance.cs`, `Services/MsiServiceCheck.cs`, `Assets/kelvin.ico`
- Test: `tests/Kelvin.Tests/App/MsiServiceCheckTests.cs` (Tests projesine App referansı, `net10.0-windows`)

**Interfaces:**
- Consumes: `ControlEngine`, `SettingsStore`, `LhmHardware`, `MysticLightDevice`, `PowerModeService`
- Produces: `EngineHost { EngineState? Latest {get;} event Action<EngineState> Updated; void Start(); Task StopAsync(); void ApplyProfile(string name); AppSettings Settings {get;} void SaveSettings(); }` (arka plan iş parçacığında `PeriodicTimer(1 sn)`; `Updated` UI'ye `Dispatcher` ile aktarılır) · `static class MsiServiceCheck { IReadOnlyList<string> RunningConflicts(Func<string,bool> isRunning); }`

- [ ] **Step 1:** Test `RunningConflicts_ReturnsOnlyRunningMsiServices` (sahte `isRunning` ile üç addan ikisi çalışıyor → ikisi döner). FAIL → uygula → PASS.
- [ ] **Step 2:** Kabuğu uygula: `FluentWindow` + Mica + sistem teması; `NavigationView` 4 öğe (Ana Sayfa, Fanlar, Aydınlatma, Ayarlar); `--tray` ile gizli başla; kapatınca (`MinimizeToTray`) tepsiye; tepsi menüsü: profiller (işaretli), Aç, Çıkış; ipucu `"Kelvin · CPU 65 °C · Dengeli"`; `SystemEvents.PowerModeChanged` Resume → `OnResume`; `SessionEnding`, `Exit`, `DispatcherUnhandledException`, `AppDomain.UnhandledException` → `Shutdown()`; named mutex `Global\Kelvin` + ikinci kopya ilkine "göster" mesajı (named EventWaitHandle) gönderip çıkar.
- [ ] **Step 3: Elle doğrulama:** (1) Uygulama UAC ile açılır, pencere Mica'lı; (2) kapatınca tepside kalır, fanlar yönetilmeye devam eder (`--tani` ile değil, Ana Sayfa'da devirler); (3) tepsiden profil değişir; (4) Çıkış → fanlar BIOS'a döner, ışık yedeğe döner; (5) ikinci kez açınca yeni pencere açılmaz, mevcut öne gelir; (6) MSI servisleri çalışırken uyarı görünür.
- [ ] **Step 4:** Commit `feat: uygulama kabuğu ve tepsi`.

### Task 11: Ana Sayfa

**Files:**
- Create: `src/Kelvin.App/Pages/DashboardPage.xaml(.cs)`, `ViewModels/DashboardViewModel.cs`, `Controls/Sparkline.cs`
- Create: `src/Kelvin.Core/Engine/History.cs`; Test: `tests/Kelvin.Tests/Engine/HistoryTests.cs`

**Interfaces:**
- Produces: `History(int capacity = 60) { void Add(double v); IReadOnlyList<double> Values {get;} }` · `Sparkline : FrameworkElement` (`Values` bağımlılık özelliği, `OnRender` ile çizgi)

- [ ] **Step 1:** Test `History_KeepsLast60InOrder` (65 ekle → ilk 5 düşer). FAIL → uygula → PASS.
- [ ] **Step 2:** Sayfa: CPU kartı (sıcaklık, yük, sparkline), GPU kartı (aynı), fan satırı (görünen ad + RPM; GPU fanları yalnızca okuma), profil düğmeleri (etkin olan vurgulu), ışık önizleme dairesi (`LightColor`), MSI uyarı bilgi çubuğu, CPU kaybında kırmızı uyarı çubuğu.
- [ ] **Step 3: Elle:** değerler her saniye güncellenir; profil düğmesi tepsi menüsüyle eşzamanlı.
- [ ] **Step 4:** Commit `feat: ana sayfa`.

### Task 12: Fanlar sayfası ve eğri editörü

**Files:**
- Create: `src/Kelvin.App/Pages/FansPage.xaml(.cs)`, `ViewModels/FansViewModel.cs`, `Controls/CurveEditor.cs`
- Create: `src/Kelvin.Core/Fans/CurveEditing.cs`; Test: `tests/Kelvin.Tests/Fans/CurveEditingTests.cs`

**Interfaces:**
- Produces: `static class CurveEditing { FanCurve MovePoint(FanCurve c, int index, double tempC, double percent, double minPercent); FanCurve AddPoint(FanCurve c, double tempC, double minPercent); FanCurve RemovePoint(FanCurve c, int index); }` (en az 2, en fazla 8 nokta; sıcaklık komşuların 1 °C içinde kalır; aralık 20–100 °C; yüzde [min,100])

- [ ] **Step 1: Failing tests:** `MovePoint_ClampsBetweenNeighbors`, `MovePoint_ClampsPercentToFloor` (radyatörde 5 → 20), `RemovePoint_KeepsAtLeastTwo`, `AddPoint_MaxEight`.
- [ ] **Step 2:** FAIL → uygula → PASS.
- [ ] **Step 3:** Sayfa: üstte "Düzenlenen profil: X"; kanal kartları (görünen ad yeniden adlandırılabilir, RPM, hedef %); seçili kanal için `CurveEditor` (noktalar sürüklenir, çift tık ekler, sağ tık siler, anlık sıcaklık dikey çizgi); pompa kartında %80/%100 seçimi; kasa kaynağı seçimi (CPU ve GPU'nun büyüğü / yalnız CPU); "Varsayılana dön" (yalnız hazır profilde). Her değişiklik etkin profile yazılır ve `SaveSettings` (500 ms gecikmeli toplu kayıt).
- [ ] **Step 4: Elle:** eğri değişince fan hedefi 1–2 sn içinde değişir; yeniden başlatınca kalır.
- [ ] **Step 5:** Commit `feat: fanlar sayfası`.

### Task 13: Aydınlatma ve Ayarlar sayfaları

**Files:**
- Create: `src/Kelvin.App/Pages/LightingPage.xaml(.cs)`, `SettingsPage.xaml(.cs)`, `ViewModels/LightingViewModel.cs`, `SettingsViewModel.cs`
- Create: `src/Kelvin.Core/Settings/StartupTask.cs`; Test: `tests/Kelvin.Tests/Settings/StartupTaskTests.cs`

**Interfaces:**
- Produces: `static class StartupTask { string[] CreateArgs(string exePath); string[] DeleteArgs(); bool IsEnabled(Func<string[],int> run); void Enable(string exePath, Func<string[],int> run); void Disable(Func<string[],int> run); }` (`run` = `schtasks.exe` çalıştırıcı, çıkış kodu döner)

- [ ] **Step 1: Failing test** `CreateArgs_MatchesSpec`:
```csharp
Assert.Equal(["/Create","/TN","Kelvin","/TR","\"C:\\P\\Kelvin.exe\" --tray","/SC","ONLOGON","/RL","HIGHEST","/DELAY","0000:10","/F"],
             StartupTask.CreateArgs(@"C:\P\Kelvin.exe"));
```
- [ ] **Step 2:** FAIL → uygula → PASS.
- [ ] **Step 3:** Aydınlatma: efekt seçimi (Sıcaklık Göstergesi / Statik / Nefes / Kapalı), renk seçimi (12 hazır renk + HEX kutusu), parlaklık 0–10, üç eşik için sıcaklık ve renk, "Varsayılana dön", denetleyici yoksa "RGB denetleyicisi bulunamadı" bilgi çubuğu. Ayarlar: Windows ile başlat (StartupTask), kapatınca tepsiye küçült, profil ekle (etkin profilin kopyası) / yeniden adlandır / sil (hazırlar silinemez), "Işıkları ilk hâline döndür" (`RestoreBackup`), Hakkında (sürüm).
- [ ] **Step 4: Elle:** efekt değişimi anında; eşik değişince renk güncellenir; "Windows ile başlat" açıkken oturum kapatıp açınca UAC sormadan tepside başlar.
- [ ] **Step 5:** Commit `feat: aydınlatma ve ayarlar sayfaları`.

### Task 14: Kurulum dosyası

**Files:**
- Create: `src/Kelvin.App/Properties/PublishProfiles/win-x64.pubxml` (self-contained, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, Release)
- Create: `installer/Kelvin.iss`, `installer/build.ps1`, `installer/README.md` (PawnIO dağıtım lisansı notu)

- [ ] **Step 1:** Kullanıcıdan onay alarak Inno Setup'ı kur (`winget install JRSoftware.InnoSetup`) ve resmi `PawnIO_setup.exe` 2.2.0'ı `https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe` adresinden `installer/redist/`'e indir; sessiz kurulum bayrağını `PawnIO_setup.exe -help` ile doğrula ve README'ye yaz.
- [ ] **Step 2:** `Kelvin.iss`: `{autopf}\Kelvin`, `PrivilegesRequired=admin`, Türkçe dil, Başlat menüsü kısayolu, isteğe bağlı masaüstü kısayolu; `[Run]`: PawnIO kayıt defteri anahtarı (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO`) yoksa sessiz kurulum; `schtasks` ile başlangıç görevi (StartupTask ile aynı argümanlar); kurulum sonunda uygulamayı başlat. `[UninstallRun]`: çalışan Kelvin'i kapat, `schtasks /Delete /TN Kelvin /F`. PawnIO kaldırılmaz.
- [ ] **Step 3:** `installer/build.ps1`: `dotnet test` → `dotnet publish -p:PublishProfile=win-x64` → `ISCC installer\Kelvin.iss` → `installer\Output\Kelvin-Kurulum.exe`.
- [ ] **Step 4: Elle doğrulama:** kurulumu çalıştır → uygulama açılır; yeniden başlatınca tepside UAC'sız başlar; boşta Görev Yöneticisi'nde CPU < %1, bellek < 150 MB; kaldırınca görev ve dosyalar gider.
- [ ] **Step 5:** Commit `feat: Inno Setup kurulum dosyası`.
