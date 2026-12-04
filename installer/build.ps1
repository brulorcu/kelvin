# Kelvin kurulum dosyasını üretir: test -> publish -> Inno Setup.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
if (Test-Path 'C:\Program Files\dotnet') { $env:PATH = "C:\Program Files\dotnet;$env:PATH" }

$pawn = Join-Path $PSScriptRoot 'redist\PawnIO_setup.exe'
if (-not (Test-Path $pawn)) {
    throw "installer\redist\PawnIO_setup.exe bulunamadı. İndirin: https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe (installer\redist\ klasörüne)."
}

Write-Host '1/3 Testler çalışıyor...'
dotnet test tests/Kelvin.Tests
if ($LASTEXITCODE -ne 0) { throw 'Testler başarısız.' }

Write-Host '2/3 Yayınlanıyor...'
$publishDir = Join-Path $root 'src\Kelvin.App\bin\publish\win-x64'
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish src/Kelvin.App -p:PublishProfile=win-x64
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish başarısız.' }

$candidates = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'ISCC.exe bulunamadı. Kurun: winget install JRSoftware.InnoSetup' }

Write-Host '3/3 Kurulum dosyası derleniyor...'
& $iscc (Join-Path $PSScriptRoot 'Kelvin.iss')
if ($LASTEXITCODE -ne 0) { throw 'ISCC başarısız.' }

$out = Join-Path $PSScriptRoot 'Output\Kelvin-Kurulum.exe'
$size = [math]::Round((Get-Item $out).Length / 1MB, 1)
Write-Host "Hazır: $out ($size MB)"
