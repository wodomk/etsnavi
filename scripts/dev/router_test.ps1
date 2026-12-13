$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
# Test procesu etsnavi-router: jedna trasa z okolic Norymbergi do Trameri we Wroclawiu.
$psi = New-Object Diagnostics.ProcessStartInfo 'node', ('--max-old-space-size=8192 --import tsx packages/clis/etsnavi-router/index.ts "' + $root + '\data\parsed"')
$psi.WorkingDirectory = (Join-Path $root 'third_party\maps')
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$p = [Diagnostics.Process]::Start($psi)
$errTask = $p.StandardError.ReadToEndAsync()
$sw = [Diagnostics.Stopwatch]::StartNew()
while ($true) {
    $l = $p.StandardOutput.ReadLine()
    if ($l -eq $null) { 'router padl'; $errTask.Result | Select-Object -Last 20; exit 1 }
    if ($l -like '{"ready"*') { "gotowy po $([int]$sw.Elapsed.TotalSeconds) s"; break }
}
$p.StandardInput.WriteLine('{"id":1,"x":1600,"y":0,"z":7700,"heading":0,"company":"trameri","city":"wroclaw"}')
$p.StandardInput.Flush()
$res = $p.StandardOutput.ReadLine()
$p.Kill()
$o = $res | ConvertFrom-Json
"ok=$($o.ok) err=$($o.error) dystans=$($o.distance) m czas=$($o.duration) s punktow=$($o.points.Count) krokow=$($o.steps.Count)"
$o.steps | Select-Object -First 25 dir,dist,exit,text,pointIndex | Format-Table -AutoSize | Out-String -Width 200
$res | Set-Content (Join-Path $root 'bin\route_test.json') -Encoding UTF8
