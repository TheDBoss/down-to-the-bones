# Guia de estilo visual

Versão 1, 14/12/2026. Concept art: `Docs/img/concept-jogo.png` (câmera real do jogo), `concept-perto.png` e `concept-vitrine.png`.
Gerado por `Tools/Blender/concept_scene.py` com a paleta `Tools/Blender/dtb_palette.py`. Dono: artista-3d (direção de arte).

## A ideia em uma frase
Dark fantasy **leve**: a masmorra é escura e fria, mas o jogador, os monstros e o loot são claros, quentes e fáceis de ler.
Nem jogo de celular infantil nem visual pesado e sinistro. Tudo low poly, flat shading, uma paleta só.

## 1. Valor e cor (a regra mais importante)
| Camada | Valor | Cor | Exemplo |
|---|---|---|---|
| Cenário (chão, parede) | médio-escuro | frio, pouco saturado (azul-acinzentado) | `stone`, `floor` |
| Props (barril, caixa, baú) | médio | marrom quente da madeira | `wood`, `iron` |
| Personagens e monstros | claro | saturado (jogador) ou osso claro (esqueleto) | `cloth_teal`, `skin`, `bone` |
| Loot e efeitos | mais claro da tela | cor da raridade, com brilho | `rar_*`, `flame` |

- O olho tem que achar primeiro o jogador, depois o inimigo, depois o loot. O cenário nunca compete.
- Vermelho puro é reservado para **sazonal** e para perigo (dano, vida baixa). Não use em cenário comum.
- Preto (`black`) só em olhos, fendas e vãos de porta, nunca em área grande.

## 2. Paleta mestre
32 células em `Tools/Blender/dtb_palette.py` (uma textura 256 px, um material para quase tudo).
Grupos: pedra (5), madeira (3), metal (4), osso (3), personagem (6), fogo e alma emissivos (3), raridade (6), poção e vidro (2).
Raridades, sempre nesta ordem e iguais na UI:

| Comum | Incomum | Raro | Épico | Lendário | Sazonal |
|---|---|---|---|---|---|
| `#a3a8ae` | `#4cc35a` | `#3d8bff` | `#a855f7` | `#f5b83d` | `#e8383b` |

Metal com pouco metálico (0,2 a 0,3): na câmera de cima metal muito metálico fica escuro.

## 3. Proporções
- Personagem com cerca de 1,75 m no jogo, **cabeça grande (perto de 1/4 da altura)**, ombros largos, mãos e armas 1,3 a 1,5 vez o real. Precisa ler a 24 m.
- Monstros seguem a mesma regra (o esqueleto tem crânio grande e membros finos: a silhueta já diz "esqueleto").
- Loot no chão é 1,5 vez maior que o item na mão.
- Cabeça de 8 lados, não cubo: cubo puro em personagem puxa para visual de Roblox ou Minecraft. Cenário pode ser de blocos.

## 4. Forma e detalhe
- Silhueta primeiro; curva com 6 a 10 lados; flat shading; nada de subdivisão nem normal map.
- Detalhe vem da cor da paleta e de bloquinhos salientes (tijolo, rebite, cinta), não de textura.
- Chanfro por "taper" (topo um pouco menor) dá peso sem custo.

## 5. Luz
- Luz principal: "lua" fria e fraca vinda de cima (no Unity, bakeada). Ambiente azul-arroxeado: **nunca preto**.
- Tochas quentes laranja nas paredes, no máximo 8 luzes em tempo real por tela (`Docs/desempenho.md`).
- **Luz própria do jogador:** uma luz quente e suave que segue o personagem. É o que deixa o jogo leve em vez de sinistro e garante que o herói sempre se lê.
- Baú aberto e loot têm brilho próprio (emissivo), não luz extra.

## 6. Contorno
- Contorno escuro fino (1 a 2 cm) **só** em personagens, monstros, loot e baús, ou seja, no que dá para interagir. Cenário sem contorno.
- Feito com casca invertida (o modelo duplicado, um pouco maior, com faces para dentro). A casca não projeta sombra.
- Custo: dobra os triângulos desses modelos (ainda muito abaixo do orçamento) e mais um draw call por material. Se pesar, troca por um passe de contorno no URP só na camada "Interativo".

## 7. Raridade no mundo
- Anel no chão + feixe de luz fino na cor da raridade. Comum tem feixe baixo; Lendário e Sazonal podem ganhar partículas.
- No inventário, a mesma cor na moldura (`Docs/etapa-a-equipamento.md`).

## 8. Orçamento medido no concept
| Asset | Triângulos | Limite |
|---|---|---|
| Aventureiro | 444 | 4.000 |
| Esqueleto guerreiro | 396 | 2.500 |
| Baú de loot (SM_Chest_Loot) | 300 | 500 |
| Barril | 144 | 500 |
| Tocha de parede | 82 | 150 |
| Itens de loot | 36 a 64 | 800 |

Sobra muito espaço: os personagens finais podem ir a 1.500 a 2.500 triângulos (rosto, cabelo, roupa) sem sair do estilo.

## 9. O baú combina?
Sim. As 6 cores dele já são células da paleta mestre e o formato (blocos, cintas, caveira) é a linguagem deste guia. Ajustes sugeridos:
1. Trocar a paleta própria do baú pela paleta mestre (mesmas cores, um material só).
2. Na câmera do jogo ele lê pequeno: subir a escala uns 20% ou deixar o contorno ligado.
3. Baús de raridade alta: ferragens em `gold` e brilho da raridade na fresta da tampa.

## Evitar
Cubo puro em personagem; cenário mais claro ou mais saturado que o jogador; névoa pesada e preto puro; textura pintada à mão; normal map; metal brilhante escuro; mais de uma paleta por sala.
