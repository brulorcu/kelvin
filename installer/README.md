# Kelvin kurulum dosyası

## Derleme

1. Inno Setup 6 kurulu olmalı (`winget install JRSoftware.InnoSetup`).
2. `installer\redist\PawnIO_setup.exe` (PawnIO 2.2.0) bulunmalı:
   <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe>
3. Proje kökünde: `powershell -File installer\build.ps1`

Betik sırayla testleri çalıştırır, `win-x64` profiliyle yayınlar (self-contained, tek dosya) ve `installer\Output\Kelvin-Kurulum.exe` dosyasını üretir.

## PawnIO

- PawnIO, namazso tarafından geliştirilen sürücüdür; lisansı GPL-2.0'dır (istisna maddesiyle).
- Kurulum paketine değiştirilmeden, imzalı haliyle eklenir (imzalayan: CN=namazso.eu).
- `PawnIO_setup.exe` SHA256: `1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032`
- Yalnızca `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO` anahtarı yoksa, PawnIO'nun kendi arayüzüyle (sessiz bayrakları belgelenmediği için etkileşimli) kurulur.

## Kaldırma

Kelvin kaldırılırken çalışan uygulama düzgünce kapatılır (fanlar BIOS'a bırakılır), başlangıç görevi silinir. PawnIO ve `%AppData%\Kelvin` (ayarlar) silinmez.

## Notlar

- Kelvin 2.0'dan itibaren Windows ile otomatik başlatma varsayılan olarak kapalıdır. Kurulum başlangıç görevi oluşturmaz; kurulumda ve yükseltmede `--baslangic-kapat` ile 1.0'dan kalan eski görevi siler. Kelvin kapalıyken fanları anakart (BIOS) yönetir.
- Otomatik başlatma isteyen kullanıcı, uygulamada Ayarlar > "Windows ile başlat" ile açabilir. Yükseltme bu görevi de siler; yükseltmeden sonra yeniden açılması gerekir.
- Kurulum sonunda uygulamanın başlatılması, kurulumu yükseltilmiş olarak çalıştıran hesabın altında yapılır.
