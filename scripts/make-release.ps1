# Paczka do pobrania (GitHub Releases): zbudowany program + skrypty potrzebne kreatorowi instalacji.
# Uzytkownik rozpakowuje ZIP, uruchamia ETSNavi.cmd (albo bin\ETSNavi.exe) i przechodzi kreator.
#   .\scripts\make-release.ps1            -> dist\ETSNavi-<wersja>.zip
param([string]$Version)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
Set-Location $root
if (-not $Version) { $Version = ([regex]::Match((Get-Content src\pc\app\Program.cs -Raw), 'Version = "([^"]+)"')).Groups[1].Value }

& .\build.ps1
if ($LASTEXITCODE) { throw 'blad budowania' }

$name = "ETSNavi-$Version"
$out = Join-Path $root "dist\$name"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null

# program (bez narzedzi deweloperskich)
New-Item -ItemType Directory -Force "$out\bin" | Out-Null
foreach ($f in 'ETSNavi.exe', 'EtsServer.exe', 'Simulator.exe', 'ce.exe', 'cetool.exe', 'AdbRelay.exe', 'SCSSdkClient.dll') { Copy-Item "bin\$f" "$out\bin\" }
Copy-Item bin\plugin "$out\bin\plugin" -Recurse
Copy-Item bin\lang "$out\bin\lang" -Recurse
Copy-Item bin\device "$out\bin\device" -Recurse
if (Test-Path bin\android) { Copy-Item bin\android "$out\bin\android" -Recurse }   # aplikacja na tablet z Androidem

# to, czego uzywa kreator: pobranie routera, mapa z gry, rozpakowanie glosow
foreach ($f in 'setup.ps1', 'prepare-data.ps1', 'README.md', 'LICENSE', 'THIRD_PARTY.md') { Copy-Item $f "$out\" }
Copy-Item patches "$out\patches" -Recurse
Copy-Item docs "$out\docs" -Recurse
New-Item -ItemType Directory -Force "$out\src\tools" | Out-Null
Copy-Item src\tools\mkmap "$out\src\tools\mkmap" -Recurse
New-Item -ItemType Directory -Force "$out\src\tools\voice" | Out-Null
Get-ChildItem src\tools\voice -File | Copy-Item -Destination "$out\src\tools\voice\"

Set-Content "$out\ETSNavi.cmd" "@start `"`" `"%~dp0bin\ETSNavi.exe`"" -Encoding ascii

$zip = Join-Path $root "dist\$name.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$out\*" -DestinationPath $zip
Write-Output ("paczka: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
