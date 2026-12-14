@echo off
rem ETSNavi: przekaznik USB dla tabletu z Androidem. ETSNavi.exe uruchamia go sam (Nawigacja > Tablet Android);
rem ten skrot jest do uzycia bez ETSNavi.exe, np. z symulatorem: AdbRelay.cmd --server 127.0.0.1:47011
set "EXE=%~dp0..\..\bin\AdbRelay.exe"
if not exist "%EXE%" (
  echo Brak bin\AdbRelay.exe - uruchom najpierw .\build.ps1 w katalogu projektu.
  exit /b 1
)
"%EXE%" %*
