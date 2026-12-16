# Decisões de design (registro)

Fonte: conversa do Luiz no projeto, em 14/12/2026, resumida pelo Claude do projeto. Isto é o registro, não o documento de requisitos (v0.4).

- **DECIDIDO:** vale para o jogo e pode ser implementado.
- **PROPOSTO:** ainda não implementar sem o ok do Luiz.

## DECIDIDO

### Jogo
- Nome: **Down to the Bones**.
- Gênero: extração + base.
- Plataforma e modelo: PC/Steam, só online, free-to-play com loja só de cosméticos.
- Visual: masmorras escuras, com a câmera já escolhida.

### Combate e controles
- O jogador tem **uma arma equipada**, sem troca rápida.
- Não existe habilidade suprema.

| Tecla | Função |
| --- | --- |
| Botão esquerdo | ataque básico da arma |
| Botão direito | habilidade da arma |
| Q | habilidade da armadura, só de defesa ou furtividade (ver tabela abaixo) |
| E | Relíquia (utilidade) |
| Espaço | esquiva definida pelas botas (só movimento) |
| 1–5 | bolsa de consumíveis |
| F | interagir |

| Armadura | Habilidade do Q |
| --- | --- |
| Leve | Passos de Sombra |
| Média | Pele de Pedra |
| Pesada | Grito |

- **Consumíveis da bolsa:** poções, runas, pergaminhos de magia de uso único (com raridade), bombas, frascos e bandagens.
- **Tamanho da bolsa:** a raridade dá de 1 a 5 espaços.

### Raridades

| Raridade | Cor |
| --- | --- |
| Comum | cinza |
| Incomum | verde |
| Raro | azul |
| Épico | roxo |
| Lendário | dourado |
| Sazonal | vermelho |

- Cada cor dá cerca de +9% de poder sobre a anterior. Sazonal tem o mesmo poder do Lendário.
- O elemento (fogo, gelo) é só skin.
- Uma skin nunca muda tempo de golpe, alcance ou aviso.

### Armas
- **Famílias:** Marcial, Distância, Mágico e Ocultismo.
- **Mágico:**
  - Cajado: artilharia em área, ~12 m.
  - Varinha: raio contínuo de duelista, ~7 m.
- **Ocultismo:** usa "Tomo" (nunca "Tomo de Ossos") e Totem.

### Morte e loot
| Morte por | Perde | Mantém |
| --- | --- | --- |
| Jogador | tudo | nada |
| Monstro | a mochila | o equipamento |

- **Mochilas:** há 4, de capacidade crescente.
- **Bolso mágico:** 4 raridades, guarda de 1 a 4 itens a salvo em qualquer morte.
- **Tipos de loot (5):**
  - Tesouros, só para vender;
  - Materiais;
  - Equipamento;
  - Consumíveis;
  - Selos.
- **Mercador** dentro da masmorra: paga em ouro, que vai para a mochila e se perde ao morrer.
- **Loot em contêiner (DECIDIDO 14/12, pedido do Luiz):** nada fica solto no chão. Monstro morto, jogador morto e baú deixam um contêiner (restos, mochila, baú). Com F abre a janela de saque ao lado do inventário (inventário à esquerda, contêiner à direita). Os itens aparecem um por um, estilo jackpot: cada espaço "gira" de 0,6 a 1,2 s (mais para raridade alta), com cor e som por raridade. Quem saqueia fica vulnerável: andar cancela, dano interrompe, e reabrir continua de onde parou. O servidor sorteia e decide a ordem; o cliente só anima. Só o já revelado pode ser pego (clique ou "pegar tudo"). Implementado na Etapa A.

### Mundo
- A masmorra está sempre ligada, com entrada a qualquer hora (drop-in).
- Quem morre reentra em qualquer instância.
- Cada servidor é um mundo, com wipe a cada ~14 dias (ajustável).
- A base é por servidor, com defensores e armadilhas.
- Atacar uma base (raid) exige ferramentas, do tipo decodificador.

## PROPOSTO (não implementar sem ok)
- Medidor de Ganância, níveis 1 a 5.
- Andares com instâncias próprias.
- Selos que invocam chefes numa arena.
- Aríete e Quebra-Runas.
- 5 funções de defensores, com Caldeirão de Almas.
- Ciclo de wipe de 14 × 7.
- Subtipos das famílias de armas.
- Modelo de skins.

## Aguardando o Luiz (ideias da noite de 14/12)
Ver `Docs/ideias-noturnas.md`:
- salas novas;
- eventos do andar;
- sons;
- fogo amigo.

## O que já mudou no protótipo
- **Etapa A (equipamento e controles):** ver `Docs/etapa-a-equipamento.md`.
- **Sala final de arte (15/12):** as três salas de Combate usam o kit próprio `SM_DK_*` (`Tools/Blender/dungeon_kit.py`, montagem em `Assets/_Project/Scripts/Editor/DungeonKit.cs`). As outras salas seguem com o KayKit até a próxima rodada. Ambiente frio azul-arroxeado mais claro (0,42), vinheta de 0,5 para 0,32, tocha do jogador de 3,2 para 4 e uma luz de contorno curta só no jogador local. Capturas em `Docs/img/sala-final/`.
  - O enchimento e o desnível são **só visuais, sem colisor**: não mexem em NavMesh, sockets, marcadores nem portas. O desnível tem 0,2 m, então o pé afunda um pouco ao pisar nele; se incomodar, entra um colisor e o NavMesh é refeito.
  - Luzes: a vista da sala chega a 8 luzes pontuais (2 tochas de parede, 2 braseiros, a tocha e a luz de contorno do jogador, mais tochas da sala vizinha), que é o limite de `Docs/desempenho.md`. Próximo passo, se pesar: bakear as tochas de parede e usar light probes.

- **Interface Nanquim (16/12, direção A aprovada pelo Luiz):** HUD, inventário, saque, menu, avisos e barras no estilo papel sépia + tinta + hachura, fonte IM FELL (OFL). Mockup: https://claude.ai/artifact/AfvCo1PqS3FCYxZ9DniqTk . Kit em `Scripts/Client/InkUi.cs` (texturas geradas em código, tela virtual de 1080 de altura). Ícones de item ficam para depois (por enquanto o nome do item dentro do espaço).
  - Continua em **IMGUI** (como antes) para não reescrever a lógica agora. Custo: alguns textos montados por quadro geram lixo pequeno no GC. Quando a interface final estabilizar, migrar para UI Toolkit (UIDocument + USS), que é o caminho certo de desempenho e separa o que muda do que é fixo (`Docs/desempenho.md`).
  - Capturas automáticas: cliente com janela e `-botmove -uishots <pasta> -uishotsquit` (componente `UiShots`, só existe com esse argumento).
- **Inventário em grade (16/12, pedido do Luiz):** mochila e saque em grade estilo Rob Run. Tamanhos de teste em `GridRules` (arma 2x1, armadura e mochila 2x2, botas 1x2, resto 1x1; um item pode mudar no asset, campos GridW/GridH). Grade da mochila: sem mochila 3x2, Comum 4x3, Incomum 5x3, Raro 5x4, Épico+ 6x4. A posição fica no próprio `ItemStack` (X, Y) e o servidor confere tudo (`Loadout.Fits`).
  - Mouse: arrastar move dentro da grade, equipa (soltar na linha do equipamento), põe na bolsa ou no bolso mágico, pega do saque na casa escolhida, e largar fora das folhas joga no chão. Shift+clique passa rápido (saque → mochila, mochila → equipa, equipado/bolsa/bolso → mochila).
  - Itens ainda não giram (sem tecla de rotação).
- **Correções do inventário (16/12, pedido do Luiz):**
  - Nomes: a grade é o **Armazenamento**; o item que aumenta a grade é a **Mochila**; a bolsa das teclas 1-5 é a **Bolsa de utilidades**.
  - Tamanhos: armas 1x2, armadura e mochila 2x2, o resto 1x1 (botas, relíquia, bolsa, bolso mágico, consumíveis, recursos).
  - Armazenamento: sem mochila 4x2 (o personagem começa assim); mochila Comum 5x3, Incomum 6x3, Raro 6x4, Épico+ 7x4.
  - Tudo sai do equipamento, inclusive arma (mão vazia = soco a 35% do dano, sem bloqueio) e mochila. Se algo não couber depois da troca, nada muda.
  - Recursos são itens da grade (`ItemKind.Recurso`, 1x1, empilham: ouro 200, osso e ferro 20, cristal 10, chave e Olho 1). `PlayerRun` só espelha as contagens. Pegar recurso pega o que couber; o resto fica no contêiner.
  - Ctrl+clique equipa direto (do armazenamento ou do saque; o que sai e não cabe volta para o contêiner). Shift+clique com saque aberto passa entre armazenamento e contêiner; sem saque, equipa.
  - Andar novo: quem extraiu desce com tudo; quem não extraiu recebe o kit. Morte = perde tudo (equipamento, bolsa e armazenamento viram o corpo), só o bolso mágico fica; renasce com o kit. Isso troca a regra de 14/12 (morte por monstro mantinha o equipamento), pela fala do Luiz de 16/12.
- **Ícones Nanquim (16/12):** 21 ícones de traço feitos por nós (SVG em `Tools/Icons`, gerados com `make_icons.py` e renderizados a 128 px com `render.js` no Chromium). Ficam como PNG com extensão `.bytes` em `Art/UI/Resources/UI/Icons` e são lidos por `InkUi.Icon(id)` com `Texture2D.LoadImage`: assim não passam pelo Git LFS (que a sessão da nuvem não alcança). O nome do arquivo é o Id do item no catálogo. Custo: ~120 KB, 21 texturas pequenas carregadas sob demanda. Item sem ícone continua mostrando o nome.
