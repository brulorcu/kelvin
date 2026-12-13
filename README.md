# Kelvin

**[English](#english) · [Türkçe](#türkçe)**

![Kelvin](docs/screenshots/dashboard-en.png)

---

## English

Kelvin is a small, ad-free Windows 11 app that replaces MSI Center for fan, pump and lighting control. It reads CPU/GPU temperatures, drives the AIO pump, radiator fans and case fans with your own curves, and colours the motherboard lighting by CPU temperature.

### Features
- **CPU and GPU at a glance** – smoothed temperature (what the fans and light use) plus the live value, with a 60-second trace.
- **Wiring check** – at startup Kelvin measures every fan header for a few seconds and finds where the pump really is. If the cables were swapped (for example after cleaning the PC), it shows a **CABLES** warning and protects the pump instead of slowing it down.
- **Pump protection** – the pump never runs below 80% while Kelvin is running. If the pump stops, all fans go to 100% and a red warning appears.
- **Power and fan mode are separate** – e.g. Windows on *Performance* while the fans stay *Balanced*.
- **Fan curves per role** – drag the points of the radiator and case curves for each fan mode (Quiet / Balanced / Performance).
- **Calm temperature lighting** – blue / yellow / red zones (65 / 75 / 85 °C by default, colours and degrees editable). The colour only changes after the temperature has stayed in a new zone for about 10 seconds.
- **Warnings you can't switch off** – cables, pump stopped, high temperature. They clear by themselves when the problem is gone and stay in the "Recent alerts" list.
- **Turkish and English** – follows the Windows language, or pick one in Settings.
- Tray icon with notifications. Does not start with Windows unless you turn it on.

### Screenshots
| Home | Fans |
|---|---|
| ![Home](docs/screenshots/dashboard-en.png) | ![Fans](docs/screenshots/fans-en.png) |
| **Lighting** | **Settings** |
| ![Lighting](docs/screenshots/lighting-en.png) | ![Settings](docs/screenshots/settings-en.png) |

### Requirements
- Windows 11, 64-bit, administrator rights (needed to talk to the fan chip).
- Tested on an **MSI PRO B650M-A WIFI** (Nuvoton NCT6687D fan controller, Mystic Light). Other MSI boards with the same chip may work; other brands are not supported.
- The installer also installs the **PawnIO** driver (by namazso), which LibreHardwareMonitor needs for fan control.

### Install
Download `Kelvin-Kurulum.exe` from [Releases](../../releases) and run it. Uninstall from Windows *Apps*.

> **Use at your own risk.** Kelvin controls real cooling hardware. While Kelvin is closed, the motherboard (BIOS) controls the fans again.

### Build from source
.NET 10 SDK and Inno Setup 6 are required.
```
dotnet test tests/Kelvin.Tests
powershell -File installer\build.ps1
```
See [installer/README.md](installer/README.md) for the PawnIO setup file the build expects.

### License
GPL-3.0 – see [LICENSE](LICENSE). Third-party parts: LibreHardwareMonitorLib (MPL-2.0), HidSharp (Apache-2.0), WPF-UI (MIT), CommunityToolkit.Mvvm (MIT), Exo and Roboto Mono fonts (SIL OFL 1.1), PawnIO (GPL-2.0 with exception, shipped unmodified).

---

## Türkçe

![Kelvin](docs/screenshots/dashboard-tr.png)

Kelvin, fan, pompa ve ışık kontrolü için MSI Center yerine kullanılan küçük, reklamsız bir Windows 11 uygulamasıdır. İşlemci ve ekran kartı sıcaklığını okur, sıvı soğutma pompasını, radyatör ve kasa fanlarını senin eğrilerine göre çevirir, anakart ışığını işlemci sıcaklığına göre boyar.

### Özellikler
- **İşlemci ve ekran kartı tek bakışta** – fanların ve ışığın kullandığı sakin sıcaklık, yanında anlık değer ve 60 saniyelik grafik.
- **Kablo kontrolü** – Kelvin açılışta birkaç saniye bütün fan girişlerini ölçer ve pompanın gerçekte nerede olduğunu bulur. Kablolar yer değiştirmişse (örneğin bilgisayarı temizledikten sonra) **KABLO** uyarısı verir ve pompayı yavaşlatmak yerine korur.
- **Pompa koruması** – Kelvin açıkken pompa hiçbir zaman %80'in altına inmez. Pompa durursa bütün fanlar %100'e çıkar ve kırmızı uyarı görünür.
- **Güç ve fan sesi ayrı** – örneğin Windows *Performans*'ta, fanlar *Dengeli*'de kalabilir.
- **Role göre fan eğrileri** – her fan modu (Sessiz / Dengeli / Performans) için radyatör ve kasa eğrisinin noktalarını sürükle.
- **Sakin sıcaklık ışığı** – mavi / sarı / kırmızı bölgeler (varsayılan 65 / 75 / 85 °C, renkler ve dereceler değiştirilebilir). Renk, sıcaklık yeni bölgede yaklaşık 10 saniye kalınca değişir.
- **Kapatılamayan uyarılar** – kablo, pompa durdu, yüksek sıcaklık. Sorun geçince kendiliğinden kalkar, "Son uyarılar" listesinde kalır.
- **Türkçe ve İngilizce** – Windows dilini izler ya da Ayarlar'dan seçilir.
- Bildirimli tepsi simgesi. Sen açmadıkça Windows ile birlikte başlamaz.

### Ekran görüntüleri
| Ana sayfa | Fanlar |
|---|---|
| ![Ana sayfa](docs/screenshots/dashboard-tr.png) | ![Fanlar](docs/screenshots/fans-tr.png) |
| **Işık** | **Kablo uyarısı** |
| ![Işık](docs/screenshots/lighting-tr.png) | ![Kablo uyarısı](docs/screenshots/dashboard-cable-tr.png) |

### Gereksinimler
- Windows 11, 64 bit, yönetici izni (fan çipine erişmek için gerekir).
- **MSI PRO B650M-A WIFI** üzerinde denendi (Nuvoton NCT6687D fan denetleyicisi, Mystic Light). Aynı çipi kullanan başka MSI anakartlarda çalışabilir; başka markalar desteklenmez.
- Kurulum, fan kontrolü için gereken **PawnIO** sürücüsünü (namazso) de kurar.

### Kurulum
[Releases](../../releases) bölümünden `Kelvin-Kurulum.exe` dosyasını indirip çalıştır. Kaldırmak için Windows *Uygulamalar* bölümünü kullan.

> **Sorumluluk sende.** Kelvin gerçek soğutma donanımını yönetir. Kelvin kapalıyken fanları yeniden anakart (BIOS) yönetir.

### Kaynaktan derleme
.NET 10 SDK ve Inno Setup 6 gerekir. Komutlar yukarıdaki İngilizce bölümle aynıdır; PawnIO kurulum dosyası için [installer/README.md](installer/README.md) dosyasına bak.

### Lisans
GPL-3.0 – bkz. [LICENSE](LICENSE). Üçüncü taraf bileşenlerin lisansları İngilizce bölümde listelenmiştir.
