# Fase 0, tarefa 8: 5 salas e andar procedural

Cada partida monta um andar diferente a partir de uma seed. O servidor escolhe a seed, e servidor e clientes montam o mesmo andar.

![Andar da seed 42, visto de cima](img/andar-seed42-cima.png)
![Andar da seed 42 na vista isométrica](img/andar-seed42-iso.png)

Mais um exemplo: `img/andar-seed7-cima.png` e `img/andar-seed7-iso.png`. Nas capturas, os marcadores (vazios no jogo) aparecem como bolinhas:

| Cor | Marcador |
| --- | --- |
| Verde | Nascimento dos jogadores |
| Vermelho | Nascimento de monstros (tarefa 9) |
| Laranja | Placa de espinhos (tarefa 10) |
| Amarelo | Baú (tarefa 10) |
| Magenta | Porta trancada (tarefa 10) |
| Ciano | Portal de extração (tarefa 10) |

## Salas

As salas são geradas por script com as peças do KayKit Dungeon, em células de 4 m. Os prefabs ficam em `Assets/_Project/Prefabs/Rooms`. A forma e as portas de cada sala estão em `RoomCatalog` (Game.Shared).

| Sala | Tamanho | Conteúdo |
| --- | --- | --- |
| `entrance` | 12 × 12 m | 4 nascimentos de jogador, barris |
| `combat_a` | 16 × 16 m | 4 pilares e caixas como cobertura, 4 nascimentos de monstro |
| `combat_b` | 20 × 12 m | salão comprido, pilares, caixas e barril, 4 nascimentos de monstro |
| `trap_a` | 8 × 20 m | corredor norte-sul, 2 placas de espinho, baú no canto |
| `trap_b` | 20 × 8 m | corredor leste-oeste, 2 placas de espinho, baú na ponta |
| `treasure` | 12 × 12 m | baú de ouro, moedas, porta trancada na entrada usada |
| `exit` | 12 × 12 m | portal de extração (disco azul provisório) |

- Cada sala tem chão com colisor, paredes com colisor, pilares nos cantos e uma luz.
- Cada porta possível é um `RoomSocket` com direção (N/S/L/O). Sem corredor, a porta mostra uma parede fechada; com corredor, uma abertura de 2 m.
- Os marcadores são o componente `RoomMarker`, e cada sala tem um `RoomInstance` com o id.
- As paredes dos lados sul e oeste ficam com 1,2 m de altura, porque esses lados ficam virados para a câmera. Os colisores dessas paredes continuam com 4 m.

## Gerador

- O caminho principal é Entrada → Combate → Armadilhas → Saída, e o Tesouro fica num ramo saindo do Combate. Assim, a Saída é sempre a sala mais distante.
- A partir da Entrada, cada sala nova se encaixa numa porta livre da anterior. A porta precisa estar na direção oposta, e o corredor reto tem 1 ou 2 células.
- Salas não se sobrepõem e ficam a pelo menos 1 célula umas das outras. Um corredor não encosta em outra sala nem em outro corredor.
- Se uma tentativa não encaixa, o gerador tenta de novo com a mesma seed misturada a um contador, até 64 vezes. O resultado continua determinístico.
- `DungeonLayout.Hash()` resume o andar num número para comparar processos.

## Rede

- Ao iniciar, o servidor escolhe uma seed aleatória ou usa `-seed N`. Ele monta o andar e põe os nascimentos dos jogadores nos marcadores da Entrada.
- A seed vai a cada cliente por broadcast do FishNet logo que o cliente autentica, antes do personagem dele nascer. O cliente monta o mesmo andar localmente. Usei broadcast em vez de SyncVar porque a SyncVar exigiria um NetworkObject de cena, e ele não ficaria confiável numa cena gerada por script.
- O log mostra `[Andar] seed=… hash=… salas=…` no servidor e em cada cliente.
- Com `-logpos` ou `-botmove`, cada linha `[Pos]` mostra também `andar=ok`, ou `andar=FORA` se o jogador estiver fora do chão do andar.

## Teste automático

O teste rodou com `-seed 42`, `-lag 150`, 2 clientes com `-botmove` e 50 s de duração. Um dos bots anda em 4 direções e troca a cada 2 s para esbarrar nas paredes.

- Servidor e os 2 clientes registraram o mesmo andar: `hash=C1719C81`.
- O servidor registrou 99 linhas `[Pos]` e os clientes, 96 e 98. Nenhuma marcou `andar=FORA`.
- O bot parou a 0,96 m das paredes (0,4 do raio mais 0,5 da meia espessura da parede), em x = 0,96 e x = 11,04 numa sala de 12 m.
- As posições e vidas finais foram iguais nos 3 processos, sem exceções.
- O teste não fez nenhum bot passar por uma porta até outra sala. As travessias de corredor ainda não foram testadas.
- Testes EditMode: 40 de 40, 6 novos. Eles cobrem mesma seed com mesmo layout, variedade entre seeds, 200 seeds válidas (sem sobreposição, 5 salas alcançáveis, Entrada primeiro e Saída mais distante), o caminho principal, o Tesouro no ramo e as portas nas bordas certas.

## Ferramentas

- **Down to the Bones > Fase 0 > Gerar salas**: recria os prefabs das salas. O comando **Montar cena de teste** também faz isso.
- **Down to the Bones > Fase 0 > Capturar andar (Docs/img)**: salva as capturas. Pela linha de comando: `-executeMethod Game.Editor.DungeonPreview.Capture -seed 42`.
- **Down to the Bones > Ferramentas > Medir peças do KayKit**: mostra no log o tamanho das peças.

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`. Cada vez que o servidor inicia, o andar muda.
3. Ande pelas salas e corredores. As paredes devem segurar o personagem, e as paredes baixas não devem tampar a visão.
