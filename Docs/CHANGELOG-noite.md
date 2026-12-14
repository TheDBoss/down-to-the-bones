# O que foi feito durante a noite

Uma entrada por commit, em ordem.

## 7d68deb: tarefa 10, partida completa (loot, chave, espinhos, mochila, extração)

- **O que mudou:** agora há loot. Os itens soltos são pegos ao passar por cima, e baú, porta e mochila abrem com F.
  - O último esqueleto da onda 2 solta a chave do Tesouro.
  - Há espinhos com aviso na sala de Armadilhas.
  - Quem morre deixa uma mochila no chão com o que carregava.
  - Para extrair, fique 5 s no portal.
  - Quem extrai vira espectador.
  - No fim aparece um resumo, e depois de 10 s começa um andar novo.
- **Por quê:** é o fechamento da partida, pedido no brief da tarefa 10.
- **Como testar:** na pasta `Tools`, rode `.\run-local.bat 150` e siga os passos de `Docs/fase0-tarefa-10.md`.
- **Incompleto:**
  - A interrupção da extração por dano não aconteceu ao vivo no teste dos bots. Ela está coberta por um teste EditMode.
  - Itens, porta e mochila usam modelos provisórios.

## (hash no commit seguinte) — tarefa 11: telemetria em JSON

- **O quê:** um arquivo `.jsonl` por partida (ao lado do exe em `Telemetry/`, ou `-telemetry <pasta>`) com match_start, player_damage, monster_damage, player_death, monster_kill, loot_pickup, extract, match_end e outros; `Tools/telemetry-summary.ps1` mostra vitórias, dano por família/arma, quem matou quem e loot extraído/perdido. Bots agora jogam partidas seguidas (`-botonce` para parar após uma).
- **Por quê:** item 1 da fila da noite; base para balancear.
- **Testar:** jogar uma partida com `.\run-local.bat 150` e rodar `powershell -File Tools\telemetry-summary.ps1`.
- **Incompleto:** nada conhecido. Observação: fogo amigo domina o dano recebido nos testes de bot.
