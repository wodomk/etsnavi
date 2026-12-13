# Drzewo katalogow na urzadzeniu WinCE (przez cetool): .\cetree.ps1 '\SDMMC' [glebokosc]
param([string]$Root = '\SDMMC', [int]$Depth = 3)
$tool = Join-Path $PSScriptRoot 'cetool.exe'
function Show-Dir([string]$path, [int]$level) {
    $lines = & $tool ls "$path\*" 2>$null
    $files = 0; $bytes = 0L
    foreach ($l in $lines) {
        if ($l -match '^\s*(<DIR>|\d+)\s+(.+)$') {
            $size = $Matches[1]; $name = $Matches[2]
            if ($size -eq '<DIR>') {
                ('  ' * $level) + "[$name]"
                if ($level + 1 -lt $Depth) { Show-Dir "$path\$name" ($level + 1) }
            } else { $files++; $bytes += [long]$size }
        }
    }
    if ($files) { ('  ' * $level) + ("{0} plikow, {1:N1} MB" -f $files, ($bytes / 1MB)) }
}
Show-Dir $Root 0
