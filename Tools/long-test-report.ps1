# Analisa os logs do teste longo (Logs\t_server.log, t_c1.log, t_c2.log):
# partidas, dessincronização no fim de cada partida ([Sync]), exceções, saídas do andar e memória ([Mem]).
param([string]$Logs = "")
$root = Split-Path $PSScriptRoot -Parent
if (-not $Logs) { $Logs = Join-Path $root "Logs" }
$names = 't_server', 't_c1', 't_c2'

"== Partidas (servidor)"
Select-String -Path "$Logs\t_server.log" -Pattern '\[Telemetria\] match_end' | ForEach-Object { "  " + ($_.Line -replace '^\[Telemetria\] ', '') }

"`n== Erros e saídas do andar"
foreach ($n in $names) {
    $f = "$Logs\$n.log"
    $exc = @(Select-String -Path $f -Pattern 'Exception').Count
    $err = @(Select-String -Path $f -Pattern '^(Error|\[Error\])|error while').Count
    $out = @(Select-String -Path $f -Pattern 'andar=FORA').Count
    $mob = @(Select-String -Path $f -Pattern '\[Mob\].*andar=FORA').Count
    "  {0,-9} exceções={1} erros={2} jogador_fora={3} monstro_fora={4}" -f $n, $exc, $err, ($out - $mob), $mob
}

"`n== Fim de cada partida: servidor x clientes ([Sync], 3 s depois do fim)"
$sync = @{}
foreach ($n in $names) {
    Select-String -Path "$Logs\$n.log" -Pattern '\[Sync\] (.*) servidor=(True|False)' | ForEach-Object {
        $key = $_.Matches[0].Groups[1].Value
        if (-not $sync.ContainsKey($key)) { $sync[$key] = @() }
        $sync[$key] += $n
    }
}
$serverLines = Select-String -Path "$Logs\t_server.log" -Pattern '\[Sync\] (.*) servidor=True' | ForEach-Object { $_.Matches[0].Groups[1].Value }
$ok = 0; $bad = 0
foreach ($line in $serverLines) {
    $seen = $sync[$line]
    if ($seen -contains 't_c1' -and $seen -contains 't_c2') { $ok++ } else { $bad++; "  DIFERENTE: $line (igual em: $($seen -join ','))" }
}
"  linhas iguais nos 3: $ok   diferentes: $bad"

"`n== Memória ([Mem], a cada 30 s)"
foreach ($n in $names) {
    $mem = Select-String -Path "$Logs\$n.log" -Pattern '\[Mem\] t=(\d+) gerenciada_kb=(\d+) unity_kb=(\d+) objetos=(\d+)' | ForEach-Object {
        [pscustomobject]@{ T = [int]$_.Matches[0].Groups[1].Value; Managed = [int]$_.Matches[0].Groups[2].Value; Unity = [int]$_.Matches[0].Groups[3].Value; Obj = [int]$_.Matches[0].Groups[4].Value }
    }
    if (-not $mem) { "  ${n}: sem linhas [Mem]"; continue }
    $first = $mem | Select-Object -First 3 | Select-Object -Last 1   # depois de 1 min (andar montado)
    $last = $mem | Select-Object -Last 1
    $maxObj = ($mem | Measure-Object Obj -Maximum).Maximum
    "  {0,-9} {1} amostras | unity {2:N0} -> {3:N0} KB | gerenciada {4:N0} -> {5:N0} KB | objetos {6} -> {7} (máx {8})" -f `
        $n, $mem.Count, $first.Unity, $last.Unity, $first.Managed, $last.Managed, $first.Obj, $last.Obj, $maxObj
}
