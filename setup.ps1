# One-time project setup: downloads what is not in the repository.
#   1. route planning: truckermudgeon/maps (GPL-3.0) at a fixed version, plus our changes from patches\, plus npm install
#   2. SCS SDK telemetry plugin (RenCloud/scs-sdk-plugin, MIT)
#   3. .NET Compact Framework 3.5 libraries for building the device program, copied from the device through ActiveSync
#   4. Node packages for the voice tools
# Needs git, Node.js 20+ (https://nodejs.org) and Windows with .NET Framework 4.x.
# Messages follow the ETSNAVI_LANG environment variable set by ETSNavi.exe (pl, en, de, es, fr, ru).
param([switch]$SkipRouter, [switch]$SkipCf)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false } catch { }

# ---------------- messages ----------------
$Msg = @{}
function Read-LangFile([string]$code) {
    foreach ($dir in (Join-Path $PSScriptRoot 'lang\app'), (Join-Path $PSScriptRoot 'bin\lang')) {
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

$MapsRepo = 'https://github.com/truckermudgeon/maps.git'
$MapsCommit = '43f52224cdd29d03eb09279df2983805c3981574'
$SdkUrl = 'https://github.com/RenCloud/scs-sdk-plugin/releases/download/V.1.12.1/release_v_1_12_1.zip'

function Step([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }
function Need([string]$cmd, [string]$hint) { if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) { throw ((T 'setup.need') -f $cmd, $hint) } }

New-Item -ItemType Directory -Force third_party | Out-Null

# ---------------- 1. route planning ----------------
if (-not $SkipRouter) {
    Step (T 'setup.step_router')
    Need git (T 'setup.need_git')
    Need node (T 'setup.need_node')
    $maps = 'third_party\maps'
    if (-not (Test-Path "$maps\.git")) {
        git clone --filter=blob:none $MapsRepo $maps
        if ($LASTEXITCODE) { throw (T 'setup.clone_fail') }
    }
    Push-Location $maps
    try {
        if (Test-Path 'packages\clis\etsnavi-router\index.ts') {
            Write-Host (T 'setup.already_patched')
        } else {
            git checkout -q $MapsCommit
            if ($LASTEXITCODE) { throw ((T 'setup.no_commit') -f $MapsCommit) }
            git apply --whitespace=nowarn ..\..\patches\maps-etsnavi.patch
            if ($LASTEXITCODE) { throw (T 'setup.patch_fail') }
            Write-Host (T 'setup.patched')
        }
        if (-not (Test-Path node_modules)) {
            # no install scripts: thanks to our changes the native add-ons (node-gyp, Python) are not needed
            npm install --ignore-scripts --no-audit --no-fund
            if ($LASTEXITCODE) { throw (T 'setup.npm_fail') }
        }
    } finally { Pop-Location }
}

# ---------------- 2. SDK plugin ----------------
Step (T 'setup.step_sdk')
$sdkDir = 'third_party\scs-sdk-plugin'
if (-not (Test-Path "$sdkDir\release\release_v_1_12_1\Win64\scs-telemetry.dll")) {
    New-Item -ItemType Directory -Force $sdkDir | Out-Null
    Invoke-WebRequest $SdkUrl -OutFile "$sdkDir\release_v_1_12_1.zip" -UseBasicParsing
    Expand-Archive "$sdkDir\release_v_1_12_1.zip" "$sdkDir\release" -Force
}
Write-Host (T 'setup.ok')

# ---------------- 3. .NET CF 3.5 ----------------
if (-not $SkipCf) {
    Step (T 'setup.step_cf')
    $ref = 'ref\cf35'
    $names = 'mscorlib', 'System', 'System.Drawing', 'System.Windows.Forms', 'Microsoft.WindowsCE.Forms', 'System.Core'
    if (Test-Path "$ref\mscorlib.dll") { Write-Host (T 'setup.cf_present') }
    else {
        # every device with .NET CF 3.5 has them; we copy them through ActiveSync (Windows Mobile Device Center)
        New-Item -ItemType Directory -Force bin, $ref | Out-Null
        & 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /platform:x86 /out:bin\cetool.exe src\tools\cetool\cetool.cs
        $ok = $true
        foreach ($n in $names) {
            & bin\cetool.exe pull "\Windows\GAC_${n}_v3_5_0_0_cneutral_1.dll" "$ref\$n.dll" | Out-Null
            if ($LASTEXITCODE -or (Get-Item "$ref\$n.dll" -ErrorAction SilentlyContinue).Length -lt 1000) { $ok = $false; break }
        }
        if ($ok) { Write-Host ((T 'setup.cf_copied') -f $ref) }
        else {
            Remove-Item "$ref\*" -ErrorAction SilentlyContinue
            Write-Warning (T 'setup.cf_fail')
        }
    }
}

# ---------------- 4. voice tools ----------------
Step (T 'setup.step_voice')
if ((Get-Command node -ErrorAction SilentlyContinue) -and -not (Test-Path 'src\tools\voice\node_modules')) {
    Push-Location src\tools\voice
    try { npm install --no-audit --no-fund } finally { Pop-Location }
}
Write-Host (T 'setup.ok')

Write-Host ''
Write-Host (T 'setup.done') -ForegroundColor Green
