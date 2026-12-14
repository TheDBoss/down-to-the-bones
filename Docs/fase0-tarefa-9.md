# Fase 0, tarefa 9: esqueletos com IA no servidor

Agora há esqueletos inimigos. O servidor decide o que eles fazem e os clientes só veem o resultado.

![Esqueletos na sala de Combate, um guerreiro preparando o golpe](img/esqueletos.png)

## Os esqueletos

Os números ficam em `Assets/_Project/Data/MonsterSettings.asset`.

| | Guerreiro | Arqueiro |
| --- | --- | --- |
| Vida | 60 | 40 |
| Dano | 10, corpo a corpo, alcance 1,8 m, arco de 120° | 8, flecha de 16 m/s e alcance de 12 m |
| Entre ataques | 1 s | 1,8 s |
| Preparação | 0,35 s | 0,5 s |
| Velocidade | 3,5 m/s | 3,2 m/s |
| Modelo | Skeleton_Minion com lâmina | Skeleton_Rogue com besta |

- O arqueiro tenta ficar a cerca de 8 m do alvo. Ele recua se o jogador chegar a menos de 5 m e se aproxima se estiver a mais de 10 m ou sem linha de visão.
- O golpe e a flecha saem no fim da preparação. Durante a preparação aparece um aviso vermelho no chão: o setor do golpe para o guerreiro e uma faixa na direção do tiro para o arqueiro. Esse é o tempo de esquivar ou levantar o escudo.
- O escudo reduz o dano do golpe e da flecha vindos da frente, como contra outro jogador. O gelo deixa o esqueleto mais lento, e espada, cajado, bola de fogo e gelo funcionam contra eles.
- Esqueleto não fere esqueleto. Jogador continua ferindo jogador.
- Morto, o esqueleto tomba e some depois de 2 s.

## IA (só no servidor)

A IA é uma máquina de estados: parado, perseguindo, preparando, voltando. As regras ficam em `MonsterRules` (Game.Shared), com testes. O servidor mede distância e linha de visão e executa a decisão.

- Parado, o esqueleto dá passos curtos em volta do ponto de origem.
- Ele percebe o jogador vivo mais próximo a até 9 m, com linha de visão. A linha de visão é um raio na altura do peito, e paredes e obstáculos bloqueiam. Ele também percebe quando leva dano.
- Ele persegue e ataca, e volta ao ponto de origem se ficar 4 s sem ver o alvo ou se afastar mais de 16 m de casa.
- Ele decide a cada 0,15 s, não a cada tick. As decisões de cada esqueleto ficam espalhadas no tempo.
- Para andar, usa o NavMesh, montado no servidor logo depois que o andar é gerado. No teste, o NavMesh levou 8 ms com 130 colisores. Usei a API do próprio Unity (`NavMeshBuilder`), então não precisou do pacote AI Navigation. Os clientes não montam NavMesh.

## Rede

- Cada esqueleto é um NetworkObject. A posição vai aos clientes pelo NetworkTransform com autoridade do servidor. Vida, morte, preparação de golpe e lentidão vão por SyncVar.
- A flecha é um projétil do servidor, como o do cajado: não é um NetworkObject, e os clientes só desenham o visual.
- O colisor do esqueleto é um gatilho, então jogadores atravessam esqueletos. Um colisor sólido se mexendo no servidor faria a predição do jogador corrigir a posição o tempo todo. Se quiser que eles bloqueiem a passagem, isso vira uma tarefa própria.
- Jogadores e monstros agora usam a mesma interface de dano (`ICombatant`). Espada, cajado, magias, flechas e escudo passam por ela.

## Onde nascem

- Na sala de Combate há 2 ondas, que começam quando um jogador entra na sala:
  - Onda 1: 3 guerreiros.
  - Onda 2: 2 guerreiros e 2 arqueiros. Ela começa quando a onda 1 inteira morre ou 25 s depois do início da onda 1.
- Fora da Combate há 2 soltos: 1 guerreiro no Tesouro e 1 arqueiro na Saída. Nunca na Entrada.

## Log do servidor

```
[Monstro] NavMesh montado: 130 colisores em 8 ms
[Onda] onda=1 monstros=3 sala=combat_a
[Combate] dano atacante=guerreiro_52923 vitima=1 arma=esqueleto_guerreiro dano=3 vida=97
[Combate] dano atacante=1 vitima=arqueiro_30960 arma=espada dano=18 vida=22
[Combate] morte atacante=1 vitima=arqueiro_30960 arma=espada
```

Quando um jogador morre para um monstro, o log mostra `morte atacante=guerreiro_… vitima=0 arma=esqueleto_guerreiro`. Com `-logpos` ou `-botmove`, cada esqueleto também registra `[Mob]` a cada 2 s, com posição, vida, estado e `andar=ok` ou `andar=FORA`.

## Teste automático

O teste rodou com `-seed 42`, `-lag 150`, 2 clientes com `-botmove` e 90 s de duração. Os bots andam da Entrada até a sala de Combate pelo corredor e lutam: um com o cajado, a bola de fogo e o gelo, e o outro com a espada, levantando o escudo quando o esqueleto prepara o golpe.

- As 2 ondas nasceram. Os bots mataram os 7 esqueletos da sala de Combate: 5 pela espada, 1 pelo cajado e 1 pela bola de fogo.
- Os esqueletos acertaram os jogadores 7 vezes. Os 6 golpes de guerreiro pegaram no escudo do bot da espada e tiraram 3 de vida em vez de 10. A flecha acertou em cheio e tirou 8.
- Nenhum jogador morreu para um esqueleto. A única morte de jogador foi por uma bola de fogo do outro bot. Por isso o caminho "jogador morto por monstro" ficou sem teste ao vivo, mas ele usa o mesmo código de morte e renascimento da tarefa 6.
- Em 125 linhas `[Mob]` no servidor e cerca de 120 em cada cliente, nenhum esqueleto saiu do chão do andar. Nenhum jogador também.
- No fim, os 9 esqueletos tinham a mesma posição e a mesma vida no servidor e nos 2 clientes, e os jogadores estavam nas mesmas posições. Nenhuma exceção.
- Testes EditMode: 50 de 50, 10 novos. Eles cobrem percepção, perseguir e atacar, a distância do arqueiro, desistir e voltar, o alvo mais próximo, os times, as ondas, a lentidão e os números padrão.

## O que ficou de fora

- Animações. Os modelos ficam parados, e o corpo tomba ao morrer. Os ids no log, como `guerreiro_52923`, são o ObjectId do FishNet.
- O desempenho com 12 esqueletos ao mesmo tempo não foi medido à parte. No teste houve no máximo 6 vivos ao mesmo tempo. A IA decide a cada 0,15 s e o NavMesh é montado uma vez por partida.

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`.
3. Ande até a sala de Combate e lute. Fique atento ao aviso vermelho para esquivar (Espaço) ou levantar o escudo (botão direito).
4. Outros esqueletos esperam nas salas de Tesouro e Saída.

Captura: `-executeMethod Game.Editor.DungeonPreview.CaptureSkeletons -seed 42`.
