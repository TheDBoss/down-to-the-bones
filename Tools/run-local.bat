@echo off
REM Abre 1 servidor (sem janela) e 2 clientes a partir do build de Windows.
REM Uso: run-local.bat          (sem lag)
REM      run-local.bat 150      (150 ms de latencia simulada, ida e volta)
REM Gere antes o build em Builds\Windows\DownToTheBones.exe (menu Down to the Bones > Build Windows).
REM O servidor fecha sozinho 30 s depois que os 2 clientes forem fechados (-autoquit).
REM Para fechar tudo na hora: stop-local.bat
set EXE=%~dp0..\Builds\Windows\DownToTheBones.exe
if not exist "%EXE%" (
  echo Build nao encontrado em %EXE%
  pause
  exit /b 1
)
REM Fecha servidores e clientes que tenham ficado abertos de um teste anterior.
taskkill /IM DownToTheBones.exe /F >nul 2>&1
timeout /t 1 /nobreak >nul
set LAG=
if not "%~1"=="" set LAG=-lag %~1
start "Servidor" "%EXE%" -batchmode -nographics -server -autoquit %LAG% -logFile "%~dp0..\Logs\server.log"
timeout /t 2 /nobreak >nul
start "Cliente 1" "%EXE%" -client %LAG% -screen-fullscreen 0 -screen-width 960 -screen-height 540
start "Cliente 2" "%EXE%" -client %LAG% -screen-fullscreen 0 -screen-width 960 -screen-height 540
