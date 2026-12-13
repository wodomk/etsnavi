# Kompilacja programu C# pod .NET Compact Framework 3.5 (WinCE).
# Uzycie: .\build.ps1 <plik.cs lub katalog> <wyjscie.exe> [winexe|exe]
param([string]$Src, [string]$Out, [string]$Target = 'winexe')
$ref = Join-Path $PSScriptRoot '..\..\ref\cf35'
$csc = 'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
$files = @(if (Test-Path $Src -PathType Container) { Get-ChildItem $Src -Filter *.cs | ForEach-Object FullName } else { $Src })
# aplikacja (katalog) dostaje tez wspolne tlumaczenia
if (Test-Path $Src -PathType Container) { $files += (Join-Path $PSScriptRoot '..\common\Lang.cs') }
$refs = 'mscorlib','System','System.Drawing','System.Windows.Forms','Microsoft.WindowsCE.Forms','System.Core' |
    ForEach-Object { "/r:" + (Join-Path $ref "$_.dll") }
& $csc /nologo /noconfig /nostdlib+ /optimize+ /platform:anycpu "/target:$Target" "/out:$Out" @refs @files
exit $LASTEXITCODE
