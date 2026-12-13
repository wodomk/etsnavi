# Builds the data from YOUR copy of the game (not in the repository, it is SCS Software content):
#   data\parsed          map data from the game files and the road network for route planning
#   data\map\europe.bin  vector map for the device
# and optionally a voice from your own voice files (see docs\en\voices.md).
#
#   .\prepare-data.ps1                                                          map; the game is found in the Steam libraries
#   .\prepare-data.ps1 -GameDir 'D:\Games\Euro Truck Simulator 2'
#   .\prepare-data.ps1 -SkipMap -AutomapaVoice 'E:\AutoMapa\Kinga (pl).voice'   AutoMapa voice to data\voices\kinga
#   .\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\voices\tomtom'                TomTom voices (.vif/.chk) to data\voices\dataNN
# Reading the map takes 10-20 minutes and needs about 12 GB of RAM.
# Messages follow the ETSNAVI_LANG environment variable set by ETSNavi.exe (pl, en, de, es, fr, ru).
param([string]$GameDir, [switch]$SkipMap, [string]$AutomapaVoice, [string]$VoiceName = 'kinga', [string]$TomTomVoices)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false } catch { }
$root = $PSScriptRoot
$maps = Join-Path $root 'third_party\maps'

# ---------------- messages ----------------
$Msg = @{}
function Read-LangFile([string]$code) {
    foreach ($dir in (Join-Path $root 'lang\app'), (Join-Path $root 'bin\lang')) {
        $f = Join-Path $dir "$code.txt"
        if (Test-Path $f) {
            foreach ($l in [IO.File]::ReadAllLines($f, [Text.Encoding]::UTF8)) {
                $i = $l.IndexOf('=')
                if ($i -gt 0 -and -not $l.StartsWith('#')) { $Msg[$l.Substring(0, $i)] = $l.Substring($i + 1).Replace('\n', "`n") }
            }
            return
        }
    }
}
$lang = if ($env:ETSNAVI_LANG) { $env:ETSNAVI_LANG } else { [Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName }
Read-LangFile 'en'
if ($lang -ne 'en') { Read-LangFile $lang }
function T([string]$key) { if ($Msg.ContainsKey($key)) { $Msg[$key] } else { $key } }

function Step([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }

function Find-Game {
    $libs = @()
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if ($steam) {
        $libs += $steam
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) { $libs += [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' } }
    }
    foreach ($l in $libs) {
        $g = Join-Path $l 'steamapps\common\Euro Truck Simulator 2'
        if (Test-Path (Join-Path $g 'base.scs')) { return $g }
    }
    return $null
}

function Tsx([string[]]$a) {
    Push-Location $maps
    try {
        $env:NODE_OPTIONS = '--max-old-space-size=12288'
        & npx tsx @a 2>&1 | Where-Object { $_ -notmatch '^adding |could not find pmg|ignoring|warn' } | Select-Object -Last 12 | ForEach-Object { Write-Host "  $_" }
        if ($LASTEXITCODE) { throw ((T 'prep.tsx_fail') -f ($a -join ' ')) }
    } finally { Pop-Location; Remove-Item Env:NODE_OPTIONS -ErrorAction SilentlyContinue }
}

if (-not $SkipMap) {
    if (-not (Test-Path "$maps\node_modules")) { throw (T 'prep.need_router') }
    if (-not $GameDir) { $GameDir = Find-Game }
    if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir 'base.scs'))) { throw (T 'prep.no_game') }
    $parsed = Join-Path $root 'data\parsed'; $geo = Join-Path $root 'data\geojson'
    New-Item -ItemType Directory -Force $parsed, $geo, (Join-Path $root 'data\map') | Out-Null

    Step ((T 'prep.step1') -f $GameDir)
    Tsx @('packages\clis\parser\index.ts', '-i', $GameDir, '-o', $parsed)
    Step (T 'prep.step2')
    Tsx @('packages\clis\generator\index.ts', 'graph', '-m', 'europe', '-i', $parsed, '-o', $parsed)
    Step (T 'prep.step3')
    Tsx @('packages\clis\generator\index.ts', 'roundabouts', '-m', 'europe', '-i', $parsed, '-g', $parsed, '-o', $parsed)
    Step (T 'prep.step4')
    $env:ETSNAVI_RAW_COORDS = '1'
    try { Tsx @('packages\clis\generator\index.ts', 'map', '-m', 'europe', '-t', 'geojson', '-i', $parsed, '-o', $geo) }
    finally { Remove-Item Env:ETSNAVI_RAW_COORDS -ErrorAction SilentlyContinue }
    Step (T 'prep.step5')
    $gj = Get-ChildItem $geo -Filter *.geojson | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    node src\tools\mkmap\mkmap.mjs --geojson $gj.FullName --parsed $parsed --out data\map\europe.bin
    if ($LASTEXITCODE) { throw (T 'prep.mkmap_fail') }
    Write-Host ((T 'prep.map_done') -f ((Get-Item data\map\europe.bin).Length / 1MB)) -ForegroundColor Green
}

if ($AutomapaVoice) {
    Step ((T 'prep.step_am') -f $VoiceName)
    node src\tools\voice\extract_automapa.mjs $AutomapaVoice (Join-Path 'data\voices' $VoiceName)
    if ($LASTEXITCODE) { throw (T 'prep.am_fail') }
}
if ($TomTomVoices) {
    Step (T 'prep.step_tt')
    if (-not (Test-Path 'src\tools\voice\node_modules')) { throw (T 'prep.tt_need') }
    node src\tools\voice\extract.mjs $TomTomVoices 'data\voices'
    if ($LASTEXITCODE) { throw (T 'prep.tt_fail') }
}
Write-Host ''
Write-Host (T 'prep.done') -ForegroundColor Green
