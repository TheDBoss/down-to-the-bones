# Resumo da telemetria das partidas (arquivos .jsonl gravados pelo servidor).
# Uso: powershell -File Tools\telemetry-summary.ps1 [-Folder <pasta>]
#   Sem -Folder, lê Builds\Windows\Telemetry e Logs\Telemetry.
param([string]$Folder = "")
$root = Split-Path $PSScriptRoot -Parent
$folders = if ($Folder) { @($Folder) } else { @((Join-Path $root "Builds\Windows\Telemetry"), (Join-Path $root "Logs\Telemetry")) }
$files = $folders | Where-Object { Test-Path $_ } | ForEach-Object { Get-ChildItem $_ -Filter *.jsonl } | Sort-Object Name
if (-not $files) { "Nenhum arquivo de telemetria em: $($folders -join ', ')"; exit }

$events = foreach ($f in $files) {
    foreach ($line in [IO.File]::ReadAllLines($f.FullName)) {
        if ($line.Trim()) { $e = $line | ConvertFrom-Json; $e | Add-Member -NotePropertyName arquivo -NotePropertyValue $f.Name; $e }
    }
}
function Count-By($items, $key) { $items | Group-Object $key | Sort-Object Count -Descending | ForEach-Object { "  {0,-28} {1,6}" -f $_.Name, $_.Count } }
function Sum-By($items, $key, $field) {
    $items | Group-Object $key | ForEach-Object {
        [pscustomobject]@{ Nome = $_.Name; Total = ($_.Group | Measure-Object -Property $field -Sum).Sum; Golpes = $_.Count }
    } | Sort-Object Total -Descending | ForEach-Object { "  {0,-28} {1,6} de dano em {2,4} acertos" -f $_.Nome, $_.Total, $_.Golpes }
}

$matches = @($events | Where-Object ev -eq 'match_end')
$results = @($events | Where-Object ev -eq 'player_result')
$extracted = @($results | Where-Object resultado -eq 'extraiu')
"== Partidas: $($files.Count) arquivos, $($matches.Count) terminadas"
if ($matches) {
    $avg = ($matches | Measure-Object -Property duracao_s -Average).Average
    "  duração média: {0:N0} s" -f $avg
    Count-By $matches 'motivo'
}
"`n== Vitórias (extrações) por jogador"
if ($results) {
    $results | Group-Object jogador | ForEach-Object {
        $ok = @($_.Group | Where-Object resultado -eq 'extraiu').Count
        "  jogador {0}: {1} de {2} partidas extraiu ({3:P0})" -f $_.Name, $ok, $_.Count, ($ok / [math]::Max(1, $_.Count))
    }
}

"`n== Dano por família de arma (tudo: em jogadores e monstros)"
$dmg = @($events | Where-Object { $_.ev -eq 'player_damage' -or $_.ev -eq 'monster_damage' })
Sum-By $dmg 'familia' 'dano'
"`n== Dano por arma"
Sum-By $dmg 'arma' 'dano'
"`n== Dano recebido pelos jogadores, por família"
Sum-By @($events | Where-Object ev -eq 'player_damage') 'familia' 'dano'

"`n== Quem matou quem (mortes de jogadores)"
Count-By @($events | Where-Object ev -eq 'player_death' | ForEach-Object { [pscustomobject]@{ K = "$($_.assassino) -> jogador $($_.vitima) ($($_.arma))" } }) 'K'
"`n== Monstros mortos, por quem e com o quê"
Count-By @($events | Where-Object ev -eq 'monster_kill' | ForEach-Object { [pscustomobject]@{ K = "$($_.tipo) por $($_.assassino) ($($_.familia))" } }) 'K'

"`n== Loot"
$picked = ($events | Where-Object ev -eq 'loot_pickup' | Measure-Object -Property valor -Sum).Sum
$out = ($extracted | Measure-Object -Property valor -Sum).Sum
$lostDeath = ($events | Where-Object ev -eq 'player_death' | Measure-Object -Property valor_perdido -Sum).Sum
$lostEnd = ($results | Where-Object resultado -eq 'nao_extraiu' | Measure-Object -Property valor_perdido -Sum).Sum
"  pego do chão:            {0,6} de ouro" -f [int]$picked
"  extraído:                {0,6} de ouro" -f [int]$out
"  perdido ao morrer:       {0,6} (vai para a mochila no chão; pode ser recuperado)" -f [int]$lostDeath
"  perdido no fim da partida:{0,6} (não extraiu)" -f [int]$lostEnd
"  mochilas recuperadas:    {0,6}" -f @($events | Where-Object ev -eq 'backpack_pickup').Count
"  extrações interrompidas: {0,6}" -f @($events | Where-Object ev -eq 'extract_interrupt').Count
"`n== Itens pegos"
$events | Where-Object ev -eq 'loot_pickup' | Group-Object item | ForEach-Object {
    "  {0,-10} {1,6} unidades" -f $_.Name, ($_.Group | Measure-Object -Property qtd -Sum).Sum
}
