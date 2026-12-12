@echo off
REM Abre 1 servidor (sem janela) e 2 clientes a partir do build de Windows.
REM Gere antes o build em Builds\Windows\DownToTheBones.exe (File > Build Profiles > Windows).
set EXE=%~dp0..\Builds\Windows\DownToTheBones.exe
if not exist "%EXE%" (
  echo Build nao encontrado em %EXE%
  pause
  exit /b 1
)
start "Servidor" "%EXE%" -batchmode -nographics -server -logFile "%~dp0..\Logs\server.log"
timeout /t 2 /nobreak >nul
start "Cliente 1" "%EXE%" -client -screen-fullscreen 0 -screen-width 960 -screen-height 540
start "Cliente 2" "%EXE%" -client -screen-fullscreen 0 -screen-width 960 -screen-height 540
