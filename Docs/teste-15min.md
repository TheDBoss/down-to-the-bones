# Teste longo: 15 min, servidor + 2 bots, -lag 150

Comando: `powershell -File Tools\headless-test.ps1 -Seconds 905 -Extra "-matchlimit 300"`; análise: `powershell -File Tools\long-test-report.ps1`.

## Rodada 1 (build de 6992674 + logs [Mem]/[Sync])
- 5 partidas seguidas (4 com todos extraindo, 1 por tempo esgotado em 300 s).
- 0 exceções e 0 erros nos 3 processos.
- Dessincronização: 15 linhas [Sync] (posição, vida, situação e mochila de cada jogador + baús/porta/hash do andar, 3 s após cada fim) idênticas no servidor e nos 2 clientes.
- "jogador_fora" = 8: são as linhas do 1 s de transição no recomeço (4 recomeços x 2 jogadores), não é bug.
- Memória: nº de objetos estável (~720-770), memória gerenciada estável (~3,6 MB). A memória da Unity subia ~12 MB a cada andar novo: o NavMesh antigo era tirado mas o NavMeshData não era destruído. **Corrigido** (`NavBaker.Release`).

## Rodada 2 (com todas as mudanças da noite)
- 0 exceções, 0 dessincronização (6 linhas [Sync] iguais nos 3), memória sem a escada de antes.
- **Regressão:** só 2 partidas, as duas por tempo esgotado (300 s) e ninguém extraiu. Na rodada 1 os bots extraíam em 80-240 s. Suspeitas: bots presos nos esqueletos agora sólidos, ou nas salas novas (seeds mudaram). Investigar com os `[Bot] ... objetivo=` em `Logs\t_c1.log`.

## Rodadas 3 a 5: investigação da regressão
- **Causa principal:** na sala `combat_b`, um barril grande ficava a 2 m da porta sul e tampava a passagem. O bug já existia, mas só aparecia quando o andar ligava essa porta, e as salas novas mudaram os andares de cada seed (a seed 42, por exemplo). Movi o barril para o meio da sala.
- **Causas menores:**
  - O bot mirava "1,6 m do baú na direção dele", e esse ponto caía dentro da parede quando o baú fica encostado nela. Agora ele vai ao ponto andável mais perto do baú.
  - O baú da `trap_c`, no canto, às vezes ficava sem caminho. Puxei 0,8 m para dentro.
  - O baú da `treasure_b` era tratado como baú comum. Agora é identificado pelo tipo da sala.
- **Proteções extras:** a física é sincronizada antes de montar o NavMesh, e o bot remonta o NavMesh se o caminho ficar incompleto por mais de 5 s.
- **Ferramenta nova:** `Game.Editor.NavProbe.Run` (menu Fase 0 > Conferir caminhos). Ela monta N andares e confere se dá para andar da entrada até cada baú, portal e ponto de monstro. Resultado: 300 seeds, 0 pontos sem caminho.

## Rodada 5 (resultado final)
- **9 partidas seguidas, todas com os dois extraindo**, entre 62 e 144 s cada.
- 0 exceções e 0 erros nos 3 processos.
- Sem dessincronização: as 27 linhas [Sync] ficaram iguais no servidor e nos 2 clientes.
- Memória: a da Unity oscila entre 320 e 360 MB sem tendência de subida ao longo de 9 andares. Os objetos voltam ao mesmo patamar e a memória gerenciada fica em ~3,7 MB.
- "jogador_fora" vem só da transição de 1 s em cada recomeço.
