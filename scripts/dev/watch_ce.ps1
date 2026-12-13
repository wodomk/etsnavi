# Podglad podlaczenia urzadzenia WinCE: zmiany USB Sync / WindowsCE / RNDIS i proba RAPI przy polaczeniu.
param([int]$Seconds = 1800)
$tool = Join-Path $PSScriptRoot 'cetool.exe'
$prev = ''
$end = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $end) {
    $d = Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object {
        $_.InstanceId -match 'VID_045E&PID_00CE|VID_1B20|ACTIVESYNCWPDENUMERATOR\\UMB\\2' -or $_.FriendlyName -match 'Windows Mobile|RNDIS|Remote NDIS' -or
        ($_.Status -eq 'Error' -and $_.InstanceId -like 'USB*') } |
        ForEach-Object { "$($_.Status) $($_.FriendlyName) [$(($_.InstanceId -split '\\')[-1])]" }
    $s = ($d | Sort-Object) -join ' | '
    if ($s -ne $prev) {
        "{0:HH:mm:ss}  {1}" -f (Get-Date), $(if ($s) { $s } else { '(brak urzadzenia)' })
        if ($s -match 'WindowsCE' -and $prev -notmatch 'WindowsCE') {
            $info = & $tool info 2>&1
            "{0:HH:mm:ss}    RAPI: {1}" -f (Get-Date), ($info -join ' ')
            # w krotkim oknie sesji zbierz najwazniejsze dane
            foreach ($q in '\*', '\Windows\mscoree*', '\SDMMC\*', '\Storage Card\*', '\ResidentFlash\*') {
                $r = & $tool ls $q 2>&1
                "{0:HH:mm:ss}    ls {1}: {2}" -f (Get-Date), $q, (($r | ForEach-Object { "$_".Trim() }) -join '; ')
            }
        }
        $prev = $s
    }
    Start-Sleep -Milliseconds 500
}
