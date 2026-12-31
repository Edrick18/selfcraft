@echo off
rem Startet den Selfcraft-Server in einem eigenen Fenster. Er benutzt das .NET, das dem Spiel beiliegt.
rem Starts the Selfcraft server in its own window. It uses the .NET that comes with the game.
setlocal
set "PROGRAMM=%~dp0..\data_Selfcraft_windows_x86_64\SelfcraftServer.exe"
if not exist "%PROGRAMM%" (
  set "PROGRAMM=%~dp0..\laufzeit\server\SelfcraftServer.exe"
  set "DOTNET_ROOT=%~dp0..\laufzeit\dotnet"
)
if not exist "%PROGRAMM%" (
  echo SelfcraftServer.exe fehlt. Bitte den ganzen Ordner aus dem ZIP entpacken.
  echo SelfcraftServer.exe is missing. Please extract the whole folder from the ZIP file.
  pause
  exit /b 1
)
start "Selfcraft-Server" /D "%~dp0." "%PROGRAMM%" "%~dp0Daten" %*
