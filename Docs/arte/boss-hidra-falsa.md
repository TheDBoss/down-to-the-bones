# Ficha de arte: As Falsas Hidras (chefe duplo)

Status (2026-12-15): os dois modelos base estão feitos e aprovados pelo Luiz. Falta rig, animação e entrar no jogo.
Estilo: H (mistura aprovada em 2026-12-15). Formas e materiais da "ruína grandiosa" (pedra fria, dourado gasto) com traço de nanquim, hachura nas sombras e vermelho de sangue seco. O traço vem de um shader de contorno no Unity, que ainda falta.

## A dupla
| | Bruta (`SK_FalseHydra_Brute`) | Vidente (`SK_FalseHydra_Seer`) |
|---|---|---|
| Concept | `Docs/img/hidra_concept_bruta.png` | `Docs/img/hidra_concept_vidente.png` |
| Forma | Corpo gordo de larva, cabeça grande sorridente, 4 pescoços com cabeças, 4 patas curtas com garras | Coluna alta de carne listrada com cabeça de caveira, 6 pescoços finos com cabeças de bico, raízes e braços na base |
| Altura no jogo | 3,0 m | 4,0 m |
| Papel | Corpo a corpo: pula para esmagar e morde com a boca grande | Mágica e psiônica: fica parada e conjura |
| Bocas menores | Mordem quem chega perto | Bicadas (as cabeças de baixo são bicos) |

As duas são invocadas juntas: saem do chão no começo da luta.
Modelos: `Assets/_Project/Art/Models/Bosses/`, 4.000 triângulos cada (limite de chefe, `Docs/desempenho.md`), textura 2048 com cor e mapa de normais assados do modelo gerado (`Tools/Blender/bake_lowpoly.py`).

## Como animar
Nenhuma das duas é humanoide, então não dá para reaproveitar as animações do KayKit. O plano é um esqueleto próprio para cada uma, feito no Blender por script, com poucos clipes e o resto procedural no Unity.

**Esqueleto**
- Cada pescoço é uma corrente de 5 a 7 ossos, terminando num osso da cabeça e num osso de mandíbula.
- Bruta: raiz, quadril, barriga, peito, cabeça grande com mandíbula, 4 patas de 2 ossos.
- Vidente: raiz, 3 ossos subindo a coluna, cabeça de caveira com mandíbula, 2 ou 3 ossos para as raízes e braços da base.
- Os pesos seguem o mesmo método do `Tools/Blender/rig_humanoid.py` (distância até o osso, separando cada pescoço).

**Procedural no Unity (sem clipe)**
- Balanço parado dos pescoços: seno com fase diferente em cada osso da corrente.
- Mirar: a cabeça que vai atacar gira para o alvo com um "look at" que passa pela corrente.
- Bote: o pescoço se estica até o alvo e volta. É uma curva aplicada à corrente, a mesma para todas as cabeças.

**Clipes curtos (feitos no Blender por script)**
- As duas: surgir do chão, tomar dano, morrer (afundar).
- Bruta: agachar, pular, cair esmagando (com tremor de câmera), mordida da boca grande.
- Vidente: conjurar (pescoços sobem e as cabeças abrem a boca juntas), canto psiônico (tremor contínuo), canalizar.

## Ideias de jogo para o game-designer avaliar
- O canto da Vidente apaga do minimapa e da tela coisas ao redor, e esconde os nomes dos aliados enquanto dura.
- A Bruta marca o chão antes de cair (aviso vermelho, como as armadilhas).
- Cortar cabeças enfraquece a dupla. Quando uma das duas morre, a outra fica mais agressiva.

## Origem e referências
- A ideia vem de um monstro criado pela comunidade de D&D, a "False Hydra", do blog Goblin Punch (Arnold K., 2014). Nome, forma final e regras são do Down to the Bones.
- O Luiz mandou referências: uma miniatura da Comet Lord e uma ilustração assinada. As duas têm direito autoral, então delas só usamos as características, descritas em texto. Nenhuma imagem delas entrou no gerador.
