# Fase 0, tarefa 11: telemetria em JSON por partida

O servidor grava um arquivo de telemetria por partida, com um evento por linha em JSON. Um script lê esses arquivos e mostra um resumo.

## Onde ficam os arquivos

| Como o servidor roda | Pasta |
| --- | --- |
| Build | `Builds/Windows/Telemetry/` (ao lado do executável) |
| Editor | `Logs/Telemetry/` |
| Qualquer um, com `-telemetry <pasta>` | a pasta indicada |

O nome do arquivo segue o formato `partida_<data>_<hora>_<número>_seed<seed>.jsonl`. Um arquivo novo é aberto a cada partida, inclusive nos recomeços.

Cada linha traz `t`, os segundos desde o início da partida, e `ev`, o nome do evento:

```json
{"t":7.442,"ev":"player_damage","vitima":1,"atacante":"guerreiro_16315","atacante_tipo":"guerreiro","arma":"esqueleto_guerreiro","familia":"monstro","dano":3,"vida":97}
```

## Eventos

| Evento | Campos |
| --- | --- |
| `match_start` | partida, seed, jogadores, baus, limite_s |
| `player_damage` | vitima, atacante, atacante_tipo, arma, familia, dano, vida |
| `monster_damage` | monstro, tipo, atacante, arma, familia, dano, vida |
| `player_death` | vitima, assassino, assassino_tipo, arma, familia, valor_perdido, itens (lista: ouro, osso, ferro, cristal, chave) |
| `monster_kill` | monstro, tipo, assassino, assassino_tipo, arma, familia |
| `loot_drop` | fonte, itens |
| `loot_pickup` | jogador, item, qtd, valor, mochila |
| `chest_open`, `door_open`, `key_drop`, `backpack_pickup` | quem, o quê, valor |
| `extract_start`, `extract_interrupt` (motivo `saiu` ou `dano`), `extract` | jogador, valor, itens, tempo_s |
| `player_result` | jogador, resultado (`extraiu` ou `nao_extraiu`), valor ou valor_perdido |
| `match_end` | partida, motivo, duracao_s, resultado |

As armas são agrupadas em famílias:

| Família | Armas |
| --- | --- |
| `corpo_a_corpo` | espada |
| `magia` | cajado, bola de fogo, rajada de gelo |
| `monstro` | golpe e flecha dos esqueletos |
| `armadilha` | espinhos |

## Resumo

```powershell
powershell -File Tools\telemetry-summary.ps1
powershell -File Tools\telemetry-summary.ps1 -Folder C:\caminho\da\pasta
```

O resumo mostra:

- partidas terminadas, duração média e motivo do fim;
- vitórias por jogador, contando como vitória a extração;
- dano por família, por arma e recebido pelos jogadores;
- quem matou quem e os monstros mortos, por quem e com que família de arma;
- loot pego, extraído, perdido ao morrer e perdido por não extrair;
- mochilas recuperadas, extrações interrompidas e itens pegos.

Exemplo, do teste com bots com 150 ms de lag (2 partidas, a segunda cortada pelo fim do teste):

```
== Dano por família de arma (tudo: em jogadores e monstros)
  magia                          1327 de dano em   64 acertos
  corpo_a_corpo                   432 de dano em   24 acertos
  armadilha                       140 de dano em    7 acertos
  monstro                          67 de dano em   12 acertos
== Quem matou quem (mortes de jogadores)
  0 -> jogador 1 (bola_de_fogo)      4
  ambiente -> jogador 1 (espinhos)   2
== Loot
  pego do chão:               496 de ouro
  extraído:                   264 de ouro
  perdido ao morrer:          153 (vai para a mochila no chão; pode ser recuperado)
```

O resumo do teste deixou à mostra duas coisas:

- Quase todo o dano que os jogadores recebem é fogo amigo: as bolas de fogo do bot do cajado acertam o bot da espada. Isso vem do comportamento do bot, mas também mostra que o fogo amigo pesa bastante. Vale decidir se fica assim.
- Os esqueletos tiram pouco dano: 67 em 12 acertos, porque o escudo reduz quase todos os golpes.

## Mudança junto

Os bots agora jogam partidas seguidas: refazem tudo a cada recomeço. Com `-botonce`, voltam a parar depois da primeira partida.

Testes EditMode: 58 de 58. São 2 novos, que conferem o JSON (aspas, listas, números) e as famílias de arma.
