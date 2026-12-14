@echo off
REM Fecha o servidor de teste (sem janela) e os clientes abertos pelo run-local.bat.
taskkill /IM DownToTheBones.exe /F >nul 2>&1
if errorlevel 1 (
  echo Nenhuma instancia do jogo estava aberta.
) else (
  echo Jogo e servidor de teste fechados.
)
