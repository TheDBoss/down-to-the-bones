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
