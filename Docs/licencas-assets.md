# Licenças de assets

| Pacote | Link | Licença | Importado em |
| --- | --- | --- | --- |
| KayKit Dungeon Remastered | https://kaylousberg.itch.io/kaykit-dungeon-remastered | CC0 | |
| KayKit Medieval Builder | https://kaylousberg.itch.io/kaykit-medieval-builder-pack | CC0 | |
| KayKit Adventurers | https://godotengine.org/asset-library/asset/2129 | CC0 | |
| KayKit Skeletons | https://kaylousberg.itch.io/kaykit-skeletons | CC0 | |
| FishNet | https://fish-networking.gitbook.io/docs | Gratuito para uso comercial | |
| Fonte IM FELL English, English Italic e English SC (Igino Marini), interface Nanquim | https://github.com/google/fonts/tree/main/ofl/imfellenglish | SIL OFL 1.1 (uso comercial livre; a licença vai junto em `Art/UI/Resources/UI/Fonts/OFL-IMFell.txt`) | 2026-12-16 |
| Ícones Nanquim dos itens e do HUD (21 desenhos de traço, feitos por nós) | `Tools/Icons` (SVG + script) → `Art/UI/Resources/UI/Icons/*.bytes` | Próprio (sem terceiros) | 2026-12-16 |

## Modelos próprios

| Asset | Origem | Licença | Criado em |
| --- | --- | --- | --- |
| SM_Chest_Loot (baú de loot, 300 triângulos) | Modelo próprio, gerado por script (Tools/Blender/chest_loot.py, skill blender-lpm-skill) | Do projeto, sem licença de terceiro | 2026-12-14 |
| SM_Chest_Dark (baú dark fantasy, 500 triângulos) | Concept FLUX.1 schnell, 3D TripoSG e textura Hunyuan3D 2.1 Paint, reduzido com Tools/Blender/bake_lowpoly.py | Do projeto; ver licenças das ferramentas de IA abaixo | 2026-12-15 |
| SK_Mercenary (jogador, 3.972 triângulos) | Mesma pipeline do baú + rig por Tools/Blender/rig_humanoid.py | Do projeto; ver licenças das ferramentas de IA abaixo | 2026-12-15 |
| SK_SkeletonSoldier (esqueleto inimigo, 2.490 triângulos) | Mesma pipeline do baú + rig por Tools/Blender/rig_humanoid.py | Do projeto; ver licenças das ferramentas de IA abaixo | 2026-12-15 |
| SK_FalseHydra_Brute e SK_FalseHydra_Seer (chefe duplo As Falsas Hidras, 4.000 triângulos cada; Bruta com rig e clipes feitos por script) | Concept FLUX.1 schnell (estilo H), 3D TripoSG e textura Hunyuan3D 2.1 Paint, reduzido com Tools/Blender/bake_lowpoly.py. Ideia inspirada no homebrew "False Hydra" (Goblin Punch, 2014); forma e arte próprias | Do projeto; ver licenças das ferramentas de IA abaixo | 2026-12-15 |
| Kit de cenário SM_DK_* (19 peças: paredes, canto, pilar, arco de porta, ruínas, entulho, blocos caídos, desnível, borda de chão, ossos, correntes, velas, braseiro, teia, tábuas, barril, caixa; 42 a 324 triângulos) e a textura T_DTB_Palette | Modelo próprio, gerado por script (Tools/Blender/dungeon_kit.py, skill blender-lpm-skill), sem IA | Do projeto, sem licença de terceiro | 2026-12-15 |

## Ferramentas de IA (geração local, no PC do Luiz)

Todo asset gerado com elas também vai na tabela de modelos próprios, com a ferramenta citada. Na Steam, declarar uso de IA na página do jogo.

| Ferramenta | Uso | Licença | Observação |
| --- | --- | --- | --- |
| FLUX.1 schnell (Black Forest Labs) | Concept 2D | Apache 2.0 | Uso comercial livre |
| TripoSG (VAST-AI) | Imagem para malha 3D | MIT | |
| Hunyuan3D 2.1 Paint (Tencent) | Textura da malha | Tencent Hunyuan Community License | Não vale na União Europeia, no Reino Unido nem na Coreia do Sul. Revisar antes de lançar (a Steam vende nesses lugares) |
| DINOv2 giant (Meta) | Parte do Hunyuan Paint | Apache 2.0 | |
| BiRefNet | Remoção de fundo | MIT | |
| Real-ESRGAN | Ampliação da textura | BSD-3-Clause | |
| ComfyUI-3D-rocm | Nós de 3D para placa AMD | Apache 2.0 | |
