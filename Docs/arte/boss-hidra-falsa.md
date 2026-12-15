# Ficha de arte: Hidra Falsa (chefe)

Status: modelo base feito (2026-12-15). Versão escolhida pelo Luiz: "ninho de sanguessugas" (`Docs/img/hidra_concept.png`), corpo baixo coberto de pescoços enrolados de carne preta, caveiras brancas com capuz de carne, línguas vermelhas e braços de esqueleto embaixo. Falta rig, animação e entrar no jogo.
Modelo: `Assets/_Project/Art/Models/Bosses/SK_FalseHydra.fbx` (~3.900 triângulos, textura 1024). Tudo numa malha só; para cortar cabeças no jogo, separar os pescoços no Blender antes do rig. Corpo preto some na masmorra escura: precisa de contorno ou luz de borda.
Referências do Luiz (só características, sem copiar): miniatura da Comet Lord e uma ilustração assinada, ambas com direito autoral.
Estilo: H (mistura aprovada em 2026-12-15). Formas e materiais da "ruína grandiosa" (pedra fria, dourado gasto) com traço de nanquim, hachura nas sombras e vermelho de sangue seco.

## Origem e referência
- Monstro criado pela comunidade de D&D (não é do livro oficial). Vem do blog Goblin Punch, de Arnold K., post de setembro de 2014.
- Referências usadas só para entender a ideia, sem copiar arte:
  - [Resumo do conceito e da lore](https://dungeonmister.com/lore/monsters/aberrations/the-false-hydra-in-dnd/)
  - [Desenho de fã no r/DnD](https://next-cms.climatetrace.org/dnd-art-sketch/false-hydra-drawing-i-made-art-r-dnd)
- O que importa da ideia: um corpo enorme e pálido enterrado. Dele saem vários pescoços longos e finos, cada um com uma cabeça quase humana que sorri demais. As cabeças cantam, e quem ouve o canto esquece o monstro e as vítimas dele. A cada vítima, cresce uma cabeça nova.
- Nossa versão é uma criação própria inspirada nessa ideia. Nome, forma final e regras são do Down to the Bones.

## Leitura na câmera de cima
- A silhueta é um anel de pescoços saindo do chão, com o corpo parecendo um monte de pele pálida no centro.
- As cabeças precisam ser claras sobre a pedra escura e ter boca vermelha, para o jogador achar o alvo de cima.
- O sorriso aberto e os olhos fechados são a assinatura. Vale exagerar.

## Partes para modelar (quando aprovado)
| Parte | Peças | Observação |
|---|---|---|
| Corpo | 1 | Massa enterrada, só o topo aparece; a base se mistura com o entulho do chão |
| Pescoço + cabeça | 1 malha, instanciada de 3 a 7 vezes | Mesma malha com escala e rotação diferentes. Cabeça nova aparece quando ele mata alguém |
| Entulho e rachaduras | 1 decal + 2 pedras | Esconde a junção do corpo com o piso |

Orçamento: 4.000 triângulos no total (chefe, `Docs/desempenho.md`). Dividido assim: corpo 1.000, pescoço com cabeça 400 por instância até 7 (2.800), entulho 200. Se passar disso, justificar em `Docs/decisoes.md`.

## Rig e animação (quando aprovado)
- Cada pescoço tem uma cadeia de 6 a 8 ossos, com a cabeça na ponta. O corpo tem 1 osso de respiração.
- Animações: emergir do chão, balançar parado (ondulação procedural nos pescoços), cantar (cabeças sobem e abrem a boca), bote (um pescoço avança), recuar ferido, cabeça cortada (o pescoço murcha) e morte (afunda no chão).
- O balanço parado pode ser procedural no Unity (seno com fase diferente por pescoço), sem clipe.

## Ideias de jogo para o game-designer avaliar
- O canto apaga do minimapa e da tela coisas ao redor, e silencia os nomes dos aliados enquanto dura.
- Cortar cabeças é o objetivo; uma cabeça a mais por jogador morto.
- Arena: cripta com um buraco no centro, de onde ele emerge.
