# Quick device update while developing: builds etsnavi.exe and copies it through the agent (ETSNavi.exe or bin\ce.exe hub must be running).
#   .\scripts\dev\deploy-dev.ps1                         folder reported by the agent
#   .\scripts\dev\deploy-dev.ps1 -Dir '\SDMMC\etsnavi'
param([string]$Dir)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
Set-Location $root
& .\src\device\build-cf.ps1 src\device\etsnavi bin\device\etsnavi.exe winexe
if ($LASTEXITCODE) { throw 'build failed' }
$ce = 'bin\ce.exe'
if (-not $Dir) {
    $Dir = (& $ce info | Select-String '^agent ').Line -replace '^agent ', '' -replace '\\ceagent(_new)?\.exe$', ''
    if (-not $Dir) { throw 'The agent does not answer. Pass -Dir.' }
}
& $ce kill etsnavi.exe | Out-Null
& $ce push bin\device\etsnavi.exe "$Dir\etsnavi.exe"
if ($LASTEXITCODE) { throw 'copy failed' }
& $ce run "$Dir\etsnavi.exe"
