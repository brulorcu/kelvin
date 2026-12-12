$ErrorActionPreference = 'Continue'
$d = 'C:\Users\HASAN\Desktop\claoud ortam\DonanimKontrol\deneme'
$hedef = Join-Path $d 'gercek'
New-Item -ItemType Directory -Force $hedef | Out-Null
Copy-Item 'C:\Users\HASAN\AppData\Roaming\Kelvin\*' $hedef -Force -ErrorAction SilentlyContinue
"kopyalandi $(Get-Date)" | Out-File (Join-Path $hedef 'durum.txt')
if (-not (Get-Process Kelvin -ErrorAction SilentlyContinue)) {
    Start-Process 'C:\Program Files\Kelvin\Kelvin.exe' -ArgumentList '--tray'
    Start-Sleep 15
}
& (Join-Path $d 'bin\Release\net10.0\Deneme.exe') kayit 180 (Join-Path $d 'olcum_kelvin.csv')
Copy-Item 'C:\Users\HASAN\AppData\Roaming\Kelvin\kelvin.log' (Join-Path $hedef 'kelvin_sonra.log') -Force -ErrorAction SilentlyContinue
