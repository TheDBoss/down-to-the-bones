# Orçamento de desempenho

Regra do Luiz (10/12/2026): otimizar desde o primeiro asset e a primeira linha de código. Nada entra no jogo "pesado sem motivo".
Os números abaixo são **sugeridos** e serão ajustados no primeiro teste no PC real.

## Meta
- **60 fps em 1080p num PC modesto** (sugerido: GTX 1060 ou equivalente, 8 GB de RAM, CPU de 4 núcleos).
- Cena de pior caso, que é a referência de todos os testes: 4 jogadores, 30 monstros, magias sendo lançadas, sala grande da masmorra.
- Tempo por frame: 16,6 ms no total. Gameplay e scripts até 4 ms; renderização até 8 ms; o resto é folga.

## Por que a câmera isométrica ajuda
A câmera fica sempre na mesma distância e no mesmo ângulo. Por isso:
- O jogador nunca vê o objeto de perto: detalhe pequeno é desperdício.
- Faces que a câmera nunca mostra (base de objetos, costas de paredes encostadas, topo de paredes altas) podem ser apagadas.
- LOD quase não é necessário. Usamos culling (não desenhar o que está fora da tela ou atrás de parede) em vez de LOD.

## Modelos 3D
| Tipo | Triângulos (máx.) |
|---|---|
| Prop pequeno (pote, vela, moeda) | 150 |
| Prop médio (baú, barril, mesa) | 500 |
| Arma | 800 |
| Peça modular de masmorra ou base | 1.000 |
| Armadilha ou estrutura de defesa | 1.500 |
| Monstro comum | 2.500 |
| Personagem jogável ou chefe | 4.000 |
| Total na tela (pior caso) | 300.000 |

Como chegar no mínimo que ainda fica bom:
1. Modele primeiro a silhueta. Todo polígono precisa mudar a silhueta ou a leitura do objeto vista da câmera do jogo.
2. Detalhe pequeno vai para a cor da paleta, não para a geometria.
3. Apague as faces que a câmera não mostra.
4. Teste de aprovação: print na vista isométrica, na distância do jogo, com a versão cheia e a reduzida lado a lado. Se ninguém nota a diferença, fica a reduzida.
5. Modelo gerado por IA sempre passa por redução e entra com o mesmo orçamento.

## Texturas e materiais
- Uma textura de paleta compartilhada (256 x 256) para quase tudo, no estilo KayKit. Assim muitos objetos usam o mesmo material e o Unity desenha em lote.
- Textura própria só com justificativa: no máximo 512 px (1024 para chefe), compressão ativada e mipmaps ligados.
- Memória total de texturas: até 1 GB.
- Poucos materiais: o objetivo é menos de 20 materiais diferentes por sala.

## Renderização
- Até 300 batches e 150 SetPass calls por frame no pior caso.
- URP com SRP Batcher e GPU instancing para objetos repetidos (paredes, tochas, monstros iguais).
- Iluminação: luz principal bakeada na masmorra. Luzes em tempo real só em magias e tochas próximas, com no máximo 8 por tela.
- Sombras: só a luz principal projeta sombra dinâmica, com distância curta.
- Partículas de magia: no máximo cerca de 200 partículas por efeito, sem colisão de partícula.
- Pós-processamento: só o barato (cores e bloom leve).

## Código (CPU e memória)
- Nada de alocação de memória no Update. Usar pooling para projéteis, monstros, VFX, números de dano e loot no chão.
- Nada de Find, GetComponent ou LINQ dentro de loop por frame. Guardar referências.
- IA de monstro não precisa pensar a cada frame: 5 a 10 vezes por segundo basta, com os monstros distribuídos entre frames.
- Física: matriz de colisão por camadas, colliders simples (caixa, cápsula), sem Mesh Collider em coisa que se move.
- UI: separar em canvases (o que muda muito fica separado do que é fixo).

## Servidor e rede
- Servidor a 30 ticks por segundo: cada tick tem 33 ms, mas o orçamento é de 10 ms para sobrar espaço para várias salas por máquina.
- Cada jogador só recebe o que está perto dele (interest management do FishNet).
- Mandar só o que mudou, com posições e ângulos comprimidos.
- Meta de banda: até 30 KB/s por jogador no pior caso.

## Como garantir
- **Cena de teste de pior caso** criada logo na Fase 0 e medida com o Profiler a cada marco.
- **Regra de entrada:** asset ou sistema acima do orçamento só entra com justificativa escrita em `docs/decisoes.md`.
- O QA mede fps, tempo de frame, batches e memória a cada marco e compara com a medição anterior. Piora de mais de 10% vira bug.
