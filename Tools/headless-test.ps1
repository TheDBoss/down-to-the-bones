# Teste headless: servidor + 2 clientes bots (-botmove) com lag simulado.
# Uso: powershell -File Tools\headless-test.ps1 [-Seconds 300] [-Lag 150] [-Seed 42] [-Port 7790] [-Extra ""]
param([int]$Seconds = 300, [int]$Lag = 150, [int]$Seed = 42, [int]$Port = 7790, [string]$Extra = "")
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root "Builds\Windows\DownToTheBones.exe"
$logs = Join-Path $root "Logs"
$serverArgs = @('-batchmode','-nographics','-server','-port',"$Port",'-lag',"$Lag",'-logpos','-seed',"$Seed",'-logFile',"$logs\t_server.log")
if ($Extra) { $serverArgs += ($Extra -split ' ') }
$s = Start-Process $exe -ArgumentList $serverArgs -PassThru
Start-Sleep 3
$c1 = Start-Process $exe -ArgumentList @('-batchmode','-nographics','-client','-port',"$Port",'-lag',"$Lag",'-botmove','-logFile',"$logs\t_c1.log") -PassThru
Start-Sleep 1
$c2 = Start-Process $exe -ArgumentList @('-batchmode','-nographics','-client','-port',"$Port",'-lag',"$Lag",'-botmove','-logFile',"$logs\t_c2.log") -PassThru
Start-Sleep $Seconds
$s, $c1, $c2 | ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
"fim"
