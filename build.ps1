# Builds everything into bin\. No Visual Studio needed: it uses the C# compilers that come with Windows.
#   .\build.ps1            PC part (ETSNavi.exe, server, tools), device program and graphics
#   .\build.ps1 -NoDevice  PC part only (e.g. when ref\cf35 is missing)
#   .\build.ps1 -Android   also the Android tablet app (src\android, needs Android Studio / its JDK and SDK)
param([switch]$NoDevice, [switch]$Android)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$sdkDir = 'third_party\scs-sdk-plugin\release\release_v_1_12_1'
$sdk = "$sdkDir\Demo\SCSSdkClient.dll"

function Compile([string]$what, [string[]]$cscArgs) {
    & $csc /nologo /optimize+ @cscArgs
    if ($LASTEXITCODE) { throw "build failed: $what" }
    Write-Output "  ok  $what"
}

New-Item -ItemType Directory -Force bin, bin\device | Out-Null
Write-Output 'PC:'
if (-not (Test-Path $sdk)) { throw "$sdk is missing. Run .\setup.ps1 first." }
Copy-Item $sdk bin\ -Force
New-Item -ItemType Directory -Force bin\plugin | Out-Null
Copy-Item "$sdkDir\Win64\scs-telemetry.dll" bin\plugin\ -Force     # game plugin (ETSNavi.exe installs it)
# translations (PC program and server)
New-Item -ItemType Directory -Force bin\lang | Out-Null
Copy-Item lang\app\*.txt bin\lang\ -Force
Compile 'EtsServer.exe' @('/platform:x64', "/r:$sdk", '/r:System.Web.Extensions.dll', '/out:bin\EtsServer.exe',
    'src\pc\server\*.cs', 'src\pc\common\NavServer.cs', 'src\common\Lang.cs')
Compile 'Simulator.exe' @('/out:bin\Simulator.exe', 'src\pc\simulator\Simulator.cs', 'src\pc\common\NavServer.cs', 'src\common\Lang.cs')
Compile 'ETSNavi.exe' @('/platform:x64', '/target:winexe', '/win32icon:src\pc\app\etsnavi.ico', '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll', '/out:bin\ETSNavi.exe', 'src\pc\app\*.cs', 'src\common\Lang.cs')
Compile 'ce.exe (agent hub)' @('/out:bin\ce.exe', 'src\tools\ce\ce.cs', 'src\common\Lang.cs')
Compile 'AdbRelay.exe (USB, Android tablet)' @('/out:bin\AdbRelay.exe', 'src\tools\adbrelay\AdbRelay.cs', 'src\common\Lang.cs')
Compile 'cetool.exe (RAPI)' @('/platform:x86', '/out:bin\cetool.exe', 'src\tools\cetool\cetool.cs')
Compile 'MakeGfx.exe' @('/r:System.Drawing.dll', '/out:bin\MakeGfx.exe', 'src\tools\gfx\MakeGfx.cs')
Compile 'MapPreview.exe' @('/r:System.Drawing.dll', '/out:bin\MapPreview.exe', 'src\tools\mappreview\MapPreview.cs')
Compile 'RouteTest.exe (route tests)' @('/platform:x64', "/r:$sdk", '/r:System.Web.Extensions.dll', '/r:System.Drawing.dll', '/out:bin\RouteTest.exe',
    'src\tools\routetest\RouteTest.cs', 'src\pc\server\Routing.cs', 'src\pc\server\Voice.cs', 'src\pc\server\VoiceAutomapa.cs',
    'src\pc\server\Vehicle.cs', 'src\pc\common\NavServer.cs', 'src\common\Lang.cs')

if (-not $NoDevice) {
    Write-Output 'Device (WinCE, .NET CF 3.5):'
    if (-not (Test-Path ref\cf35\mscorlib.dll)) { throw 'ref\cf35 is missing. Run .\setup.ps1 with a device connected, or use -NoDevice.' }
    $cf = '.\src\device\build-cf.ps1'
    & $cf src\device\etsnavi bin\device\etsnavi.exe winexe;     if ($LASTEXITCODE) { throw 'build failed: etsnavi.exe' }
    & $cf src\device\ceagent\ceagent.cs bin\device\ceagent.exe winexe; if ($LASTEXITCODE) { throw 'build failed: ceagent.exe' }
    New-Item -ItemType Directory -Force bin\device\diag | Out-Null
    foreach ($d in 'cediag', 'cemon', 'nettest2') {
        & $cf "src\device\diag\$d.cs" "bin\device\diag\$d.exe" winexe; if ($LASTEXITCODE) { throw "build failed: $d.exe" }
    }
    New-Item -ItemType Directory -Force bin\device\lang | Out-Null
    Copy-Item lang\device\*.txt bin\device\lang\ -Force     # device translations
    Write-Output '  ok  etsnavi.exe, ceagent.exe, diag\'
    & bin\MakeGfx.exe bin\device\gfx | Out-Null
    if ($LASTEXITCODE) { throw 'graphics generation failed' }
    Write-Output ('  ok  graphics: {0} files' -f (Get-ChildItem bin\device\gfx -Filter *.bmp).Count)
}
# Android tablet app: built with -Android, otherwise an already built APK is picked up
$apk = 'src\android\app\build\outputs\apk\debug\app-debug.apk'
if ($Android) {
    Write-Output 'Android tablet:'
    if (-not $env:JAVA_HOME -and (Test-Path 'C:\Program Files\Android\Android Studio\jbr')) { $env:JAVA_HOME = 'C:\Program Files\Android\Android Studio\jbr' }
    if (-not $env:ANDROID_HOME -and -not (Test-Path 'src\android\local.properties') -and (Test-Path "$env:LOCALAPPDATA\Android\Sdk")) { $env:ANDROID_HOME = "$env:LOCALAPPDATA\Android\Sdk" }
    Push-Location src\android
    try { & .\gradlew.bat assembleDebug -q; if ($LASTEXITCODE) { throw 'build failed: Android app' } } finally { Pop-Location }
}
if (Test-Path $apk) {
    New-Item -ItemType Directory -Force bin\android | Out-Null
    Copy-Item $apk bin\android\etsnavi.apk -Force
    Write-Output '  ok  bin\android\etsnavi.apk'
}
Write-Output 'Done: bin\ETSNavi.exe'
