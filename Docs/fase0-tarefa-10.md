# Fase 0, tarefa 10: loot, chave, espinhos, mochila e extração

Agora dá para jogar uma partida inteira. Você entra, luta, pega loot, abre o Tesouro com a chave e sai pelo portal com o que pegou. Depois o servidor gera um andar novo e a partida recomeça.

![Sala de Saída: jogador no portal, ouro, cristal, ferro, osso, chave e uma mochila no chão](img/extracao.png)

## Como joga

| Ação | Como |
| --- | --- |
| Pegar itens soltos (ouro, materiais, chave) | Passe por cima. A pegada é automática a 1,5 m. |
| Abrir baú, destrancar porta, pegar mochila | **F**, a até ~2 m. Aparece "F: ..." na tela quando você está perto. O **E** continua sendo a rajada de gelo. |
| Extrair | Fique dentro do portal azul da sala de Saída por **5 s**. Sair do círculo ou levar dano zera a barra. |

A pegada automática foi escolhida por ser mais simples e mais rápida no meio da luta. A mochila fica no F para ninguém pegar sem querer.

## Loot

Os números ficam em `Assets/_Project/Data/LootSettings.asset`. Os itens são ouro e 3 materiais, cada um com valor em ouro:

| Item | Valor |
| --- | --- |
| Ouro | 1 |
| Osso | 3 |
| Ferro | 8 |
| Cristal | 25 |

As tabelas, com a quantidade e a chance de cada item:

| Fonte | Ouro | Osso | Ferro | Cristal |
| --- | --- | --- | --- | --- |
| Baú comum (sala de Armadilhas) | 15–30 (100%) | 1–3 (100%) | 1–2 (60%) | 1 (15%) |
| Baú do Tesouro | 60–100 (100%) | 1–2 (50%) | 2–4 (100%) | 1–2 (100%) |
| Guerreiro | 2–6 (80%) | 1 (50%) | – | – |
| Arqueiro | 3–8 (80%) | 1 (40%) | 1 (20%) | – |

- O loot é sorteado só no servidor. O sorteio usa a seed do andar, então a mesma seed dá o mesmo loot.
- O baú do Tesouro vale, em média, mais de 2 vezes o comum. Há um teste que confere isso.
- Os itens caem no chão como objetos de rede simples e parados. O cliente recebe só o tipo e a quantidade.
- A mochila de cada jogador vai para os clientes por SyncList. No canto inferior direito ficam os itens e o valor total.

## Chave e porta

- O último esqueleto da onda 2 da sala de Combate solta a **chave**.
- Quem carrega a chave abre a porta do Tesouro com F. A chave é gasta, e a porta some para todos.
- Antes de abrir, a porta é de madeira escura com fechadura dourada e bloqueia jogadores e esqueletos. Ao abrir, o NavMesh dos esqueletos é refeito.
- A chave fica na mochila e cai junto com ela na morte.

## Espinhos

As placas da sala de Armadilhas seguem um ciclo:

1. Abaixadas por 1,5 s.
2. Aviso vermelho no chão por 0,4 s.
3. Levantadas por 0,8 s.

- Quem estiver em cima no instante em que os espinhos sobem leva 20 de dano.
- As placas não sobem juntas.
- O dano vem do servidor. O desenho vem do tick da rede, então todos veem o mesmo ciclo. No cliente, o desenho pode adiantar uma fração do lag.
- Os espinhos não ferem esqueletos: a sala é deles.
- Os números ficam em `Assets/_Project/Data/MatchSettings.asset`.

## Morte

- Ao morrer, o jogador deixa no chão uma **mochila**, o baú pequeno, com tudo o que carregava, inclusive a chave.
- Qualquer jogador pode pegá-la com F.
- O renascimento de 3 s da tarefa 6 continua, mas com a mochila vazia.

## Extração e fim de partida

- Ao completar os 5 s no portal, o jogador sai da partida com o loot. Aparece a tela "Você extraiu!", com os itens e o valor.
- Quem extraiu vira espectador: some do andar, a tocha apaga e a câmera passa a seguir o outro jogador.
- A partida acaba quando **todos extraíram** ou depois de **15 min**. Para teste, o limite pode ser mudado com `-matchlimit <segundos>` no servidor.
- Quem não extraiu até o fim perde o que carregava.
- No fim aparece o resumo da partida para todos. Depois de **10 s**, o servidor gera um andar novo e recomeça a partida:
  - A seed nova sai da anterior, então um teste com `-seed 42` sempre repete a mesma sequência de andares.
  - Os esqueletos voltam.
  - Todos voltam para a Entrada com a mochila vazia.
- Dá para jogar várias partidas seguidas.

## Log do servidor (telemetria simples)

As linhas começam com `[Telemetria]`.

| Evento | Campos |
| --- | --- |
| `loot_drop` | `fonte`, `itens` |
| `loot_pickup` | `jogador`, `item`, `qtd`, `valor`, `mochila` |
| `chest_open` | — |
| `key_drop` | — |
| `door_open` | — |
| `backpack_pickup` | — |
| `player_death` | `jogador`, `causa`, `arma`, `valor_perdido`, `itens` |
| `extract_start` | — |
| `extract_interrupt` | `motivo` = `saiu` ou `dano` |
| `extract` | `jogador`, `valor`, `itens`, `tempo` |
| `match_end` | `partida`, `motivo`, `duracao`, `resultado` (`0:extraiu:239;1:extraiu:6`) |

Além disso, cada partida registra uma linha `[Partida] inicio`.

## Teste automático

O teste rodou com `-seed 42`, `-lag 150`, 2 clientes com `-botmove` e 200 s de duração. O comando é `Tools\headless-test.ps1`.

Os bots agora andam pelo NavMesh, montado só no cliente de teste. Eles jogam a partida inteira:

1. Lutam com as 2 ondas.
2. Pegam os itens. O bot 0 pegou a chave e abriu a porta.
3. O bot 1 abriu o baú comum, e o bot 0 abriu o do Tesouro.
4. O bot 1 morreu nos espinhos com 47 de valor na mochila, depois de dois acertos de 20. O bot 0 pegou essa mochila.
5. Antes disso, o bot 1 já tinha morrido na luta, com 9 de valor, e essa mochila também foi pega.
6. O bot 0 entrou no portal, saiu com 41% (registrado como `extract_interrupt motivo=saiu`), voltou e extraiu com 239 de ouro. O bot 1 extraiu com 6.
7. A partida terminou com `todos_extrairam` em 102 s.
8. 10 s depois veio a partida 2, com seed nova e hash novo, os 2 jogadores na Entrada e as mochilas vazias. Os bots então param.

Resultado:

- Nenhuma exceção no servidor nem nos clientes.
- As posições finais são iguais no servidor e nos 2 clientes.
- Os 2 clientes montaram os 2 andares com o mesmo hash do servidor.
- `andar=FORA` apareceu só no segundo de transição entre as partidas. Os jogadores extraídos ficam parados onde estava o portal do andar velho até o servidor levá-los à Entrada do andar novo, 1 s depois. Durante esse tempo eles estão fora do jogo, invisíveis e sem colisão.
- Testes EditMode: 56 de 56, 6 novos, cobrindo loot, mochila, ciclo dos espinhos, extração e fim de partida.

Não houve interrupção da extração por dano ao vivo neste teste: ninguém apanhou dentro do portal. A interrupção por saída aconteceu ao vivo. A por dano está coberta pelo teste EditMode e usa o mesmo caminho.

## Testar

1. Na pasta `Tools`, rode `.\run-local.bat 150`.
2. Vá à sala de Combate e mate as 2 ondas. O último esqueleto solta a chave, um item dourado comprido no chão.
3. Abra a porta do Tesouro com F e depois o baú dourado.
4. Na sala de Armadilhas, veja os espinhos: o aviso vermelho vem antes de eles subirem.
5. Vá à sala de Saída e fique 5 s no portal azul.
6. Com 2 janelas, morra com loot numa delas e pegue a mochila com a outra.

Captura: `-executeMethod Game.Editor.DungeonPreview.CaptureExtraction -seed 42`.
