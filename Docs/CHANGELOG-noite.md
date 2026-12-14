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

## 6992674 — tarefa 11: telemetria em JSON

- **O quê:** um arquivo `.jsonl` por partida (ao lado do exe em `Telemetry/`, ou `-telemetry <pasta>`) com match_start, player_damage, monster_damage, player_death, monster_kill, loot_pickup, extract, match_end e outros; `Tools/telemetry-summary.ps1` mostra vitórias, dano por família/arma, quem matou quem e loot extraído/perdido. Bots agora jogam partidas seguidas (`-botonce` para parar após uma).
- **Por quê:** item 1 da fila da noite; base para balancear.
- **Testar:** jogar uma partida com `.\run-local.bat 150` e rodar `powershell -File Tools\telemetry-summary.ps1`.
- **Incompleto:** nada conhecido. Observação: fogo amigo domina o dano recebido nos testes de bot.

## (commit desta entrada) — itens 2 a 8 juntos (limite de uso chegou)
Não deu para separar um commit por item: os arquivos se cruzam e o limite de uso chegou. Tudo compila, 65/65 testes EditMode, build Windows OK.
- **Teste 15 min:** logs [Mem]/[Sync], `Tools/long-test-report.ps1`, relatório em `Docs/teste-15min.md`; vazamento do NavMesh corrigido.
- **Corpos sólidos:** `BodyRules` — jogador desliza em volta de esqueletos vivos (no movimento previsto, sem colisor físico) e esqueleto é empurrado para fora do jogador. Testar: andar contra um esqueleto.
- **Animações KayKit:** `Personagem.controller` (parado/andar/correr, golpe=Use_Item, magia=Throw, esquiva, dano, morte) via `CharacterAnimation`, só com estado já replicado. Captura: `Docs/img/animacoes.png`. O pacote grátis não tem clipe de golpe com espada.
- **Sensação de combate:** números de dano, tremor de câmera, hit-stop, faíscas, sons sintetizados; tudo no F1 com liga/desliga.
- **Menu principal:** nome, Hospedar, Entrar por IP, volume, resolução, tela cheia; Esc no jogo; nomes acima da cabeça. Argumentos de linha de comando continuam (`-name` novo).
- **Servidor dedicado:** `Game.Editor.ServerBuild.BuildAll`, ver `Docs/servidor-dedicado.md` (faltam módulos do Hub para Linux/servidor real).
- **Salas novas + eventos do andar:** ver `Docs/ideias-noturnas.md` (aprovar/rejeitar).
- **Incompleto:** 2ª rodada do teste de 15 min não analisada; nada disso foi testado por um humano ainda.

## fcd071e — regressão dos bots no teste de 15 min
- **O quê:**
  - Barril da `combat_b` que tampava a porta sul movido para o meio da sala.
  - Baú da `trap_c` puxado para dentro.
  - Baú da `treasure_b` passa a contar como Tesouro.
  - Bot vai ao ponto andável mais perto do baú.
  - `Physics.SyncTransforms` antes de montar o NavMesh.
  - Bot remonta o NavMesh se o caminho ficar incompleto.
  - Nova ferramenta `NavProbe`.
- **Por quê:** na rodada 2, ninguém extraía e as partidas acabavam por tempo.
- **Testar:** `powershell -File Tools\headless-test.ps1 -Seconds 905 -Extra "-matchlimit 300"` e depois `Tools\long-test-report.ps1`. Resultado: 9/9 partidas com extração, 0 exceções, sem dessincronização.
- **Incompleto:** nada conhecido.

## Etapa A: equipamento, controles e loot em contêiner

- **O que mudou:** itens com raridade (Comum a Sazonal, ×1,09 por cor), uma arma só, e espaços de Armadura, Botas, Relíquia, Bolsa (1–5), Mochila e Bolso mágico. O servidor valida tudo.
  - Controles novos: botão direito (bloqueio ou Barreira), Q armadura, E relíquia, Espaço botas, 1–5 consumíveis, Tab/I inventário.
  - Loot sempre em contêiner (restos, baú, mochila), com revelação um por um estilo jackpot.
  - Detalhes em `Docs/etapa-a-equipamento.md`.
- **Por quê:** decisões de 14/12 (brief da Etapa A e pedido do Luiz sobre o loot).
- **Testes:** EditMode 76/76.
  - Headless de 10 min com -lag 150: 5 partidas, todas com extração; 0 exceções; [Sync] igual nos 3 processos; memória estável.
  - 189 itens revelados, 12 revelações interrompidas por dano, 52 habilidades e 14 consumíveis usados, 14 trocas de equipamento.
- **Extra:** opção `-mute` (desliga o som), não usada pelos scripts.
