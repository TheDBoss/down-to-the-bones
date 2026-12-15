# Ficha de arte: As Falsas Hidras (chefe duplo)

Status (2026-12-15): os dois modelos base estão aprovados pelo Luiz. A **Bruta** já tem rig e 10 clipes no Unity (prefab só visual `Assets/_Project/Prefabs/Monsters/Boss_FalseHydra_Brute_Visual.prefab`, controlador `Assets/_Project/Art/Animation/FalseHydra_Brute.controller`, um gatilho por clipe). A **Vidente** também (prefab `Boss_FalseHydra_Seer_Visual`, controlador `FalseHydra_Seer.controller`; Chant e Channel ficam em laço até outro gatilho ou o gatilho Idle). Falta a lógica do chefe e o shader de contorno.

### Como refazer a Bruta
1. `blender -b -P Tools/Blender/rig_creature.py -- _work/mesh3d/brute.glb _work/mesh3d/brute_rig.blend` (esqueleto automático: corpo pela abertura do volume em voxels, pescoços e patas por caminho na malha, mandíbula pela cor vermelha da boca; pesos pelas tools da skill blender-character-rigging).
2. `blender -b _work/mesh3d/brute_rig.blend -P Tools/Blender/anim_brute.py -- SK_FalseHydra_Brute.fbx` (clipes por script; a raiz só escala, o deslocamento vai no quadril).
3. Copiar FBX e texturas para `Assets/_Project/Art/Models/Bosses/` e rodar `Game.Editor.BossAssetBuilder.CaptureBrute` (monta importação, material, controlador, prefab e a imagem `Docs/img/hidra_bruta_poses.png`).
Conferir o rig: `Tools/Blender/show_rig.py`. GIF dos clipes: `Tools/Blender/render_clips.py`.
Vidente: mesmo caminho com `seer.glb` (bake com altura 4,0 e voxel 300), `Tools/Blender/anim_seer.py` e `CaptureSeer`. Quando o peso por calor falha, rig_creature usa peso por distância só com os ossos da região do vértice.
Clipes da Vidente: Idle, Cast, Chant, Channel, Peck_neck_L1/L2/R1/R2/R3, Hit, Death, Emerge.
Clipes da Bruta: Idle (laço), Bite, Jump_Slam, Strike_neck_L2/L3/R2/R3 (cabeças da frente), Hit, Death, Emerge.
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

## No jogo (teste, 2026-12-15)
Números provisórios, ainda não passaram pelo game-designer. Código: `Assets/_Project/Scripts/Net/Boss.cs`, cliente `Client/BossFeedback.cs`.
- **Invocação:** o primeiro esqueleto morto no andar deixa o **Olho da Hidra** (recurso lendário, sem valor em ouro). Com ele, F no **altar** da sala de Combate invoca as duas. Cada andar tem um altar e uma invocação. Teste rápido: `-summon` no servidor invoca 5 s depois do início.
- **Bruta (700 de vida):** só se move pulando (até 8 m a cada 2,6 s; aviso vermelho no chão; 35 de dano em 3 m na queda). Perto: mordida grande (30, cone de 80°) ou bote de uma cabeça (12, 130°).
- **Vidente (500 de vida):** plantada no lugar, gira para o alvo. Três raios em leque (14 cada) a cada 2,4 s; grito psíquico a cada 10 s (aviso de 1,8 s, 22 de dano em 8 m); bicada perto (15); se a Bruta passa de 60% de vida perdida, canaliza 3 s e cura 60.
- Cada uma deixa restos com dois sorteios do baú do tesouro. Golpes e projéteis contam a partir da borda do corpo (Bruta 1,3 m, Vidente 1,0 m).
