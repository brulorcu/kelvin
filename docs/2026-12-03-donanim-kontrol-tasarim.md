# DonanımKontrol — Tasarım Belgesi

Tarih: 2026-12-03 · Durum: onay bekliyor

## 1. Amaç ve neden

MSI Center'ın kullanıcının gerçekten kullandığı kısımlarını (sıcaklık takibi, fan eğrileri, RGB, tek tıkla mod) **reklamsız, hafif, sade ve Windows 11 görünümünde** sunan, `Kurulum.exe` ile kurulan bir masaüstü uygulaması. MSI Center ağır, kalabalık ve reklamlı; kullanıcı yalnızca birkaç özelliğini kullanıyor.

Öne çıkan istek: **RGB ışığı CPU sıcaklığını göstersin** (soğukken mavi, ılıkken sarı, sıcakken kırmızı).

Kullanıcı: uygulamayı kendi bilgisayarında kullanacak tek kişi; arayüz Türkçe.

## 2. Hedef donanım (deneme programıyla doğrulandı)

| Parça | Bilgi |
|---|---|
| Anakart | MSI PRO B650M-A WIFI (MS-7D77) |
| İşlemci | AMD Ryzen 5 7500F — sıcaklık sensörü `Core (Tctl/Tdie)`; düşük yükte ~65 °C |
| Ekran kartı | Palit RTX 4070 SUPER (PCI alt sistem 1569:F302) |
| Fan çipi | Nuvoton NCT6687D — 8 fan girişinin hepsi LibreHardwareMonitor ile kontrol edilebiliyor |
| RGB denetleyici | MSI Mystic Light USB HID, VID 1462 / PID 7D77 |

Fan girişleri:

| Giriş (LHM adı) | Bağlı olan | Not |
|---|---|---|
| `CPU Fan` | Sıvı soğutucunun radyatör fanları | %60'ta 676 → 1305 RPM doğrulandı |
| `Pump Fan` | Sıvı soğutucu pompası | %100'de ~3900 RPM; **asla düşürülmez** |
| `System Fan #1` | Kasadaki 3 fan (hızları anakarttan; RGB'leri kasa düğmesinden) | ~1200 RPM |
| `System Fan #2–#6` | Boş | İleride takılırsa otomatik görünür |

RGB: Soğutucunun ışığı anakarta bağlı. Kasa fanlarının ve LED şeridin ışığı kasa düğmesinden yönetiliyor (uygulama dışında). Ekran kartının ışığı uygulama dışında.

## 3. Hedefler

1. **Ana Sayfa:** CPU ve GPU sıcaklığı, kullanım yüzdesi, fan devirleri; son 60 saniyelik küçük grafik; profil düğmeleri.
2. **Fan kontrolü:** Radyatör fanları ve kasa fanları için sürükle-bırak noktalı fan eğrisi. Pompa sabit hızda.
3. **RGB:** Varsayılan efekt "Sıcaklık Göstergesi"; ayrıca Statik renk, Nefes alma, Kapalı.
4. **Profiller:** Hazır *Sessiz / Dengeli / Performans* + kullanıcı profilleri. Profil = fan eğrileri + Windows güç modu + RGB ayarı. Tek tıkla geçiş (uygulamadan ve tepsi menüsünden).
5. **Arka plan:** Pencere kapatılınca tepsiye küçülür, çalışmaya devam eder. Windows açılışında yönetici olarak, UAC sormadan sessizce başlar.
6. **Kurulum:** Tek `Kurulum.exe`; .NET ve PawnIO sürücüsü dahil; kaldırıcı var.

## 4. Kapsam dışı (ilk sürüm)

- Ekran kartının RGB ışığı (açık kaynakta bu model için protokol yok; ekran kartındaki çipe denenmemiş komut göndermek riskli).
- Ekran kartı fanları (sürücü yönetir; yalnızca devirleri okunur).
- Kasa fanları ve LED şeridin RGB'si (kasa düğmesinde). İleride anakarttaki boş JRAINBOW girişine bağlanırsa senkron modu sayesinde sıcaklık rengi onlara da kendiliğinden yansır; kod değişikliği gerekmez.
- Hız aşırtma, voltaj ayarı, LED başına efektler, başka marka anakartlar, çoklu dil.

## 5. Kesinlikle olmaması gerekenler

- Reklam, telemetri, hesap, internet bağlantısı.
- Fanların düşük hızda takılı kalması ya da pompanın yavaşlaması (CPU'nun aşırı ısınması).
- Belirgin kaynak tüketimi: hedef boşta < %1 CPU, < 150 MB RAM.
- Işığın titremesi / sürekli gidip gelmesi.
- Kalabalık arayüz: en fazla 4 sayfa.

## 6. Yaklaşımlar

| Yaklaşım | Artı | Eksi | Karar |
|---|---|---|---|
| **A) Tek WPF uygulaması, donanıma doğrudan erişim** | Tek program, harici bağımlılık yok, hafif | RGB protokolünü kendimiz yazmak gerekti | **Seçildi** — deneme programı RGB, fan ve sensörlerin çalıştığını kanıtladı |
| B) RGB için OpenRGB'yi arka planda çalıştırmak | Daha az RGB kodu | İkinci program; Palit kartı yine desteklemiyor | Gerek kalmadı |
| C) Donanım işi Windows servisinde, arayüz ayrı | Daha sağlam ayrım | İki parça, IPC; "sade" hedefine fazla | Reddedildi |

Arayüz çatısı: **WPF + WPF-UI** (Mica, Fluent, koyu/açık tema, hazır tepsi desteği). WinUI 3'te tepsi ve paketlenmemiş dağıtım daha zahmetli olduğu için tercih edilmedi.

## 7. Mimari

.NET 10, `win-x64`, tek çözüm (`DonanimKontrol.sln`):

- **DonanimKontrol.Core** — donanımdan bağımsız mantık: fan eğrisi hesaplama, sıcaklık → renk eşlemesi, güvenlik kuralları, profil modelleri, ayar okuma/yazma. Arayüzler: `ISensorSource`, `IFanController`, `IRgbController`, `IPowerModeService`.
- **DonanimKontrol.Hardware** — gerçek uygulamalar: LibreHardwareMonitorLib (sensör + fan), HidSharp ile Mystic Light, Windows güç modu.
- **DonanimKontrol.App** — WPF arayüzü, tepsi, arka plan döngüsü.
- **DonanimKontrol.Tests** — Core için birim testleri (xUnit), sahte donanımla.

Arka plan döngüsü: `PeriodicTimer`, 1 saniye. Her turda: sensörleri oku → güvenlik kontrolü → fan hızlarını hesapla/uygula → gerekiyorsa RGB rengini güncelle → arayüze yayınla. Arayüz yalnızca okur; donanıma yalnızca döngü yazar.

Tek örnek: aynı anda yalnızca bir kopya çalışır (named mutex); ikinci açılış mevcut pencereyi öne getirir.

## 8. Fan kontrolü

**Sıcaklık kaynağı:**
- Radyatör fanları (`CPU Fan`): CPU `Core (Tctl/Tdie)`.
- Kasa fanları (`System Fan #1`): CPU ve GPU sıcaklığının büyüğü (ekran kartının ısısı kasaya yayıldığı için). *(Benim kararım)*

**Eğri:** 4–6 nokta (sıcaklık °C → hız %), noktalar arasında doğrusal geçiş. Fan Eğrisi ekranında noktalar sürüklenir; eğri üzerinde anlık sıcaklık bir işaretle gösterilir.

**Yumuşatma:** Sıcaklık son 5 saniyenin ortalaması alınarak kullanılır. Hız değişimi saniyede en fazla %5 (ani uğultu olmasın). Düşüşte 3 °C gecikme payı (eşik çevresinde fan sürekli inip çıkmasın).

**Hazır eğriler** *(benim kararım; Ryzen 7000 sıcak çalıştığı için yüksek tutuldu)*:

| Profil | Radyatör fanları (CPU °C → %) | Kasa fanları (°C → %) | Windows güç modu |
|---|---|---|---|
| Sessiz | 50→20, 70→30, 80→50, 87→80, 92→100 | 50→20, 70→30, 80→55, 90→100 | En iyi güç verimliliği |
| Dengeli | 50→25, 65→35, 75→55, 85→80, 90→100 | 50→30, 65→40, 75→60, 85→100 | Dengeli |
| Performans | 45→35, 60→50, 70→70, 80→90, 85→100 | 45→40, 60→55, 70→75, 80→100 | En iyi performans |

**Pompa:** Fan eğrisi yok; sabit hız seçimi: %100 (varsayılan) veya %80. Bu iki değer dışında ayar yok.

**Güvenlik kuralları (Core'da, testli):**
1. Alt sınırlar: radyatör fanları ≥ %20, kasa fanları ≥ %20, pompa ≥ %80. Eğri editörü bunların altına izin vermez.
2. Acil durum: CPU ≥ 95 °C (Ryzen 7000'in sınırı; ağır yükte 85–95 °C normaldir ve eğrilere bırakılır) veya GPU ≥ 88 °C, **art arda 3 saniye** sürerse → bütün fanlar ve pompa hemen %100 (yumuşatma atlanır). CPU 88 °C'nin ve GPU 80 °C'nin altına inene kadar bırakılmaz; sonra eğriye yumuşak dönülür. *(Benim kararım; 90 °C'de ağır yükte sürekli tetiklenirdi.)*
3. Sensör kaybı (art arda 3 tur değer yok / NaN):
   - CPU sıcaklığı kaybolursa → bütün fanlar %100 ve tepside uyarı.
   - Yalnızca GPU sıcaklığı kaybolursa (sürücü güncellemesi vb.) → kasa fanları yalnızca CPU sıcaklığını izler, uyarı yok. *(Benim kararım.)*
4. Uygulama kapanırken (çıkış, Windows kapanışı/oturum kapatma, yakalanmamış hata) → bütün kontroller `SetDefault()` ile BIOS'a geri verilir.
5. Bilinen risk: işlem zorla öldürülürse (Görev Yöneticisi) fan çipi son değerde kalır. Hafifletme: uygulama her açılışta kontrolü yeniden alır; ayrıca alt sınırlar düşük hızda takılmayı sınırlar.

Boş girişler (`System Fan #2–#6`) devir > 0 ise Fanlar sayfasında otomatik belirir; yeni bir fan "Kasa fanları" eğrisine veya kendi eğrisine bağlanabilir. Ekran kartı fanları yalnızca okunur.

Fan girişlerinin kullanıcıya görünen adları değiştirilebilir (varsayılan: "Radyatör Fanları", "Pompa", "Kasa Fanları").

## 9. RGB

**Protokol (doğrulandı):**
- HID cihaz 1462:7D77, feature rapor `0x52`, 761 bayt (Windows bu uzunluğu ister); içerik OpenRGB'deki `FeaturePacket_185` düzeninde, rapor uzunluğuna sıfırla tamamlanmış.
- Kart **senkron modunda**: bütün girişler `on_board_led` bölgesini (ofset 74, 10 bayt: efekt, R, G, B, hız+parlaklık, R2, G2, B2, renk bayrakları, dolgu) izler. Senkron bayrakları (ofset 78 = `0xA8`, ofset 82 = `0x87`) korunur.
- Yazma sırası: mevcut raporu oku → aynen geri gönder → yeni raporu gönder (MSI'ın ve OpenRGB'nin yaptığı gibi). `save_data` (ofset 184) = 0.
- Efekt kodları: 0 = kapalı, 1 = statik, 2 = nefes alma. Parlaklık bitleri 2–6 (`(flags >> 2) & 0x1F`, en fazla 10).
- Uygulama ilk açılışta mevcut raporu `%AppData%\DonanimKontrol\rgb_yedek.bin` olarak saklar; Ayarlar'da "Işıkları ilk hâline döndür" düğmesi bu yedeği yazar.
- Referans: OpenRGB `Controllers/MSIMotherboardController/MSIMotherboard185Controller` (GPL — kod kopyalanmaz, yalnızca protokol bilgisi kullanılır).

**Sıcaklık Göstergesi (varsayılan efekt):**
- Varsayılan eşikler *(benim kararım; boşta 65 °C civarı olduğu için)*: **≤ 55 °C mavi, 70 °C sarı, ≥ 85 °C kırmızı**.
- Ara değerlerde renk tonu (HSV) üzerinden yumuşak geçiş: mavi → camgöbeği → yeşil → sarı → turuncu → kırmızı.
- Sıcaklık son 5 saniyenin ortalaması; renk yalnızca belirgin değiştiğinde (ton farkı ≥ 4°) ve en sık saniyede bir gönderilir.
- Üç eşiğin hem sıcaklığı hem rengi Aydınlatma sayfasından değiştirilebilir; "Varsayılana dön" düğmesi var.

**Diğer efektler:** Statik (renk seçici), Nefes alma (denetleyicinin kendi efekti, renk seçici), Kapalı. Parlaklık kaydırıcısı (0–10).

**Titreme kontrolü (uygulamada ilk doğrulanacak):** Denemede renk değişimleri görüldü ve 10 sn boyunca başka bir program rengi ezmedi; ancak her yazmada kısa bir sönme olup olmadığı ölçülmedi. Sıcaklık Göstergesi yazılır yazılmaz, renk saniyede bir küçük adımlarla değiştirilerek gözle denenecek. Sönme varsa: güncelleme en sık 5 saniyede bir ve yalnızca ton farkı ≥ 10° olduğunda yapılır. *(Benim kararım.)*

**Çıkış, kapanma, uyku** *(benim kararım)*:
- Uygulamadan çıkış ve Windows kapanışı/yeniden başlatma → ışık, ilk açılışta alınan yedeğe (MSI'ın son ayarı) döndürülür; bilgisayar kapalıyken kırmızıda takılı kalmaz.
- Uyku → dokunulmaz; uyanınca (`PowerModeChanged` Resume) etkin profil ve ışık yeniden uygulanır, fan kontrolü yeniden alınır.

## 10. Windows güç modu

Windows 11 Ayarlar'daki güç modu (En iyi güç verimliliği / Dengeli / En iyi performans) `powrprof.dll` içindeki `PowerSetActiveOverlayScheme` ile değiştirilir:
- En iyi güç verimliliği: `961cc777-2547-4f9d-8174-7d86181b8a7a`
- Dengeli: `00000000-0000-0000-0000-000000000000`
- En iyi performans: `ded574b5-45a0-4f42-8737-46345c09c238`

Bu API belgelenmemiştir; çağrı başarısız olursa profil yine uygulanır, yalnızca güç modu atlanır ve sessizce günlüğe yazılır.

## 11. Arayüz

WPF-UI `FluentWindow`, Mica arka plan, sistem temasını izler (koyu/açık). Sol tarafta 4 sayfa:

```
┌───────────┬──────────────────────────────────────────────┐
│ 🏠 Ana     │  CPU  65 °C  ▁▂▃▂▃▅  %15     GPU 43 °C  %0   │
│ 🌀 Fanlar  │  Radyatör 801 RPM · Pompa 3896 · Kasa 1195   │
│ 💡 Işık    │                                              │
│ ⚙ Ayarlar │  [ Sessiz ]  [● Dengeli ]  [ Performans ]     │
│           │  Işık: Sıcaklık Göstergesi  ● (sarı)          │
└───────────┴──────────────────────────────────────────────┘
```

- **Ana Sayfa:** CPU ve GPU kartları (sıcaklık, kullanım, 60 sn grafik), fan devirleri, profil düğmeleri, o anki ışık renginin küçük önizlemesi.
- **Fanlar:** Her kanal için bir kart; kanal seçilince eğri editörü. Pompa kartında yalnızca %80/%100 seçimi.
- **Aydınlatma:** Efekt seçimi, eşik/renk ayarları, parlaklık.
- **Ayarlar:** Windows ile başlat, pencereyi kapatınca tepsiye küçült, profiller (yeni / yeniden adlandır / sil), ışıkları ilk hâline döndür, hakkında.

Grafikler kendimiz çizilir (Canvas/Polyline); ağır grafik kütüphanesi eklenmez *(benim kararım, hafiflik için)*.

**Tepsi:** Simge + ipucu "CPU 65 °C · Dengeli". Sağ tık menüsü: profiller (işaretli), Aç, Çıkış. Çift tık pencereyi açar.

## 12. Profiller ve ayarlar

- **Profile ait olanlar:** her fan kanalının eğrisi (sonradan görünen System Fan #2–#6 dahil), pompa hızı (%80/%100), Windows güç modu, ışık efekti, statik/nefes rengi, parlaklık.
- **Genel (bütün profillerde ortak) olanlar:** Sıcaklık Göstergesi'nin eşik sıcaklıkları ve renkleri, kanal adları, kasa fanlarının hangi sıcaklığı izlediği, başlangıç ve tepsi tercihleri. *(Benim kararım: renk göstergesi bir "ölçek"tir, profile göre değişmemeli.)*
- Fanlar ve Aydınlatma sayfasındaki değişiklikler **etkin profile** kaydedilir (hazır profiller dahil); sayfa üstünde "Düzenlenen profil: Dengeli" yazar. Hazır profil "Varsayılana dön" ile sıfırlanır.
- Ayarlar tek dosyada: `%AppData%\DonanimKontrol\ayarlar.json`.
- Hazır üç profil silinemez ama düzenlenebilir ("Varsayılana dön" ile sıfırlanır). Kullanıcı profilleri bir mevcut profilin kopyası olarak oluşturulur.
- Bozuk / okunamayan dosya → yedeği `ayarlar.bozuk.json` olarak saklanır, varsayılanlarla devam edilir.
- Son etkin profil açılışta yeniden uygulanır.

## 13. Başlangıç, yetki ve çakışmalar

- Uygulama yönetici olarak çalışmak zorunda (PawnIO ve fan çipi). Manifest: `requireAdministrator`.
- Windows açılışında: kurulumun oluşturduğu Görev Zamanlayıcı görevi (`DonanimKontrol`, oturum açılınca, en yüksek yetki, gecikme 10 sn) uygulamayı `--tray` ile UAC sormadan başlatır. Ayarlar'daki "Windows ile başlat" bu görevi açar/kapatır.
- MSI Center çakışması: açılışta `MSI_Center_Service`, `Mystic_Light_Service`, `MSI_Case_Service` çalışıyorsa Ana Sayfa'da kapatılabilir bir uyarı gösterilir ("MSI Center ayarlarınızı ezebilir, kaldırmanız önerilir"). Uygulama bu servislere dokunmaz.

## 14. Kurulum

- `dotnet publish` self-contained, tek dosya, `win-x64`.
- Inno Setup → `DonanimKontrol-Kurulum.exe`: Program Files'a kurar, Başlat menüsü kısayolu, Görev Zamanlayıcı görevi, PawnIO kurulu değilse resmi `PawnIO_setup.exe`'yi sessiz kurar, kaldırıcı (görevi siler; PawnIO'yu bırakır, çünkü başka programlar da kullanıyor olabilir).
- Kod imzası yok; SmartScreen uyarısı beklenir (kişisel kullanım için kabul edildi).

## 15. Test

- Core birim testleri: eğri hesaplama (sınırlar, sıralama, alt sınırlar), yumuşatma ve gecikme payı, güvenlik kuralları (90 °C, sensör kaybı, çıkışta BIOS'a dönüş), sıcaklık → renk eşlemesi, ayar dosyası okuma/bozuk dosya.
- Donanım katmanı sahte (fake) sınıflarla değiştirilebilir; gerçek donanım testleri elle yapılır (deneme programındaki gibi).

## 16. Uygulayıcıya bırakılanlar

- Proje/klasör iç düzeni, MVVM kütüphanesi seçimi (CommunityToolkit.Mvvm önerilir), simge tasarımı.
- Eğri editörünün etkileşim ayrıntıları (nokta ekleme/silme yöntemi).
- Günlük (log) biçimi ve yeri.
- PawnIO kurulum dosyasının dağıtım lisansı kontrolü.
