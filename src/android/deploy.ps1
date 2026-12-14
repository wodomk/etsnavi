# ETSNavi: wgrywa aplikacje i dane na tablet z Androidem przez adb (odpowiednik "Kopiuj na urzadzenie" z ETSNavi.exe).
#   .\deploy.ps1                       APK + mapa + lektor + dzwieki
#   .\deploy.ps1 -Root E:\etsnavi      katalog projektu ETSNavi z data\ i bin\ (domyslnie: dwa katalogi wyzej)
#   .\deploy.ps1 -Voice kinga          glos z data\voices (domyslnie: "glos" z etsnavi.ini)
#   .\deploy.ps1 -NoApk / -NoData      tylko dane / tylko aplikacja
param(
    [string]$Root = (Resolve-Path "$PSScriptRoot\..\..").Path,
    [string]$Voice = '',
    [string]$Serial = '',
    [switch]$NoApk,
    [switch]$NoData
)
$ErrorActionPreference = 'Stop'

$adb = @("$env:ANDROID_HOME\platform-tools\adb.exe", "$env:ANDROID_SDK_ROOT\platform-tools\adb.exe",
         "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe") | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $adb) { $adb = 'adb' }
$sargs = @(); if ($Serial) { $sargs = @('-s', $Serial) }
# adb pisze postep na stderr: w PowerShell 5.1 z 'Stop' to bylby blad, wiec zbieramy wszystko jako tekst
function Adb {
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    $o = & $adb @sargs @args 2>&1 | Out-String
    $code = $LASTEXITCODE; $ErrorActionPreference = $old
    if ($code) { throw "adb ${args}: $o" }
    $o
}

$state = (& $adb @sargs get-state 2>&1) -join ' '
if ($state -notmatch '^device') { throw "Tablet niewidoczny dla adb ($state). Podlacz kabel i zezwol na debugowanie USB." }

$dst = '/sdcard/etsnavi'

if (-not $NoApk) {
    $apk = "$PSScriptRoot\app\build\outputs\apk\debug\app-debug.apk"
    if (-not (Test-Path $apk)) {
        Write-Output 'Buduje APK...'
        if (-not $env:JAVA_HOME) { $env:JAVA_HOME = 'C:\Program Files\Android\Android Studio\jbr' }
        Push-Location $PSScriptRoot; try { .\gradlew.bat assembleDebug -q; if ($LASTEXITCODE) { throw 'build APK nie powiodl sie' } } finally { Pop-Location }
    }
    Write-Output 'Instaluje aplikacje...'
    Adb install -r $apk | Out-Null
    Write-Output '  ok  ETSNavi (com.etsnavi.app)'
}

if (-not $NoData) {
    $data = Join-Path $Root 'data'
    $bin = Join-Path $Root 'bin'
    Adb shell mkdir -p "$dst/map" "$dst/voice" | Out-Null

    $map = Join-Path $data 'map\europe.bin'
    if (Test-Path $map) { Adb push $map "$dst/map/europe.bin" | Out-Null; Write-Output '  ok  mapa (europe.bin)' }
    else { Write-Warning "Brak $map - zbuduj mape w ETSNavi.exe (kreator), na razie dziala tylko symulator." }

    if (-not $Voice) {
        $ini = Join-Path $Root 'etsnavi.ini'
        if (Test-Path $ini) { $l = Select-String -Path $ini -Pattern '^glos=(.+)$' | Select-Object -First 1; if ($l) { $Voice = $l.Matches[0].Groups[1].Value.Trim() } }
    }
    $vdir = Join-Path $data "voices\$Voice"
    if ($Voice -and (Test-Path $vdir)) {
        Adb shell "rm -f $dst/voice/*.wav" | Out-Null
        Adb push "$vdir\." "$dst/voice/" | Out-Null
        Write-Output "  ok  lektor: $Voice"
    } else { Write-Warning 'Brak glosu lektora (wybierz go w ETSNavi.exe na stronie Lektor albo podaj -Voice).' }

    $snd = Join-Path $bin 'device\sounds'
    if (Test-Path $snd) { Get-ChildItem $snd -Filter *.wav | ForEach-Object { Adb push $_.FullName "$dst/voice/$($_.Name)" | Out-Null }; Write-Output '  ok  dzwieki (ding)' }

}
Write-Output 'Gotowe. Na tablecie uruchom ETSNavi.'
