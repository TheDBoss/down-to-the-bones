# Etapa A: equipamento, controles e loot em contêiner

Alinha o protótipo ao design decidido em 14/12 (requisitos v0.4, seção 3b, e Docs/decisoes.md).
Ficam como estavam: rede (FishNet, predição), masmorra, extração e modelos provisórios.

## Controles

| Tecla | Faz |
|---|---|
| Botão esquerdo | Ataque básico da arma |
| Botão direito | Habilidade da arma: espada e escudo = bloqueio; cajado = Barreira (provisória, mesmo bloqueio frontal) |
| Q | Habilidade da armadura (só defesa ou furtividade) |
| E | Relíquia (utilidade) |
| Espaço | Esquiva das botas (sem botas, sem esquiva) |
| 1–5 | Consumível da bolsa |
| F | Interagir: abrir baú, porta, saquear contêiner |
| Tab ou I | Inventário |
| Esc | Fecha inventário ou saque |

Saíram: troca de arma no 1/2 e as magias Q/E/R do cajado. A bola de fogo agora é um pergaminho (consumível).
A rajada de gelo e a cura continuam no código, sem tecla, esperando os pergaminhos da Etapa B.

## Itens e raridade

- Definições em ScriptableObject: `ItemDefinition` (Game.Shared/Data) e o catálogo `ItemCatalog`.
  Os assets ficam em `Assets/_Project/Data/Items` e `Assets/_Project/Data/Itens.asset`
  (menu Down to the Bones > Fase 0 > Gerar itens; o construtor da cena gera sozinho).
  Item que já existe não é sobrescrito: dá para afinar números no Inspector.
- Raridades: Comum (cinza), Incomum (verde), Raro (azul), Épico (roxo), Lendário (dourado), Sazonal (vermelho).
- Poder: ×1,09 por cor (Comum 1,00; Incomum 1,09; Raro 1,19; Épico 1,30; Lendário 1,41). Sazonal = Lendário.
- A raridade multiplica números (dano da arma, vida extra da armadura, duração das habilidades, recarga da
  esquiva das botas, cura/dano dos consumíveis). Nunca muda tempo de golpe, alcance ou aviso.

Itens de exemplo:

| Espaço | Itens |
|---|---|
| Arma (uma só) | Espada e escudo, Cajado |
| Armadura | Leve: Q Passos de Sombra (3 s sem ser alvo, +20% de velocidade, 18 s); Média: Q Pele de Pedra (metade do dano por 4 s, 20 s); Pesada: Q Grito (esqueletos a 6 m ficam lentos por 3 s, 20 s) |
| Botas | Botas Comuns: Espaço = esquiva atual |
| Relíquia | Lanterna: E, a tocha vai 2,2× mais longe por 8 s (25 s). Sino dos Ossos: E, marca esqueletos a 18 m por 5 s (25 s) |
| Bolsa | 1 a 5 espaços (Comum 1 … Lendário/Sazonal 5) |
| Mochila | Capacidade: Comum 6, Incomum 9, Raro 12, Épico ou mais 15 (sem mochila: 4) |
| Bolso mágico | 1 a 4 itens seguros (só o espaço; a regra de morte é da Etapa C) |
| Consumíveis | Poção de vida (40 de cura em 2 s), Pergaminho de bola de fogo (35 de dano, sem mana) |

Vida extra das armaduras (Comum): leve 10, média 25, pesada 40. A leve anda 5% mais rápido e a pesada 7% mais devagar.

Kit inicial provisório (até existir base/estoque): espada, armadura média, Botas Comuns, Lanterna,
bolsa Incomum (2 espaços: 2 poções e 1 pergaminho), mochila e bolso Comuns, e um cajado na mochila.

## Servidor autoritativo

- `Loadout` (Game.Shared, puro e testado) guarda equipado, mochila, bolsa e bolso e valida tudo:
  equipar troca com o que estava, a arma nunca fica vazia, mochila cheia recusa, trocar por bolsa ou mochila
  menor devolve o excesso para a mochila (e o que não couber vai ao chão como contêiner).
- `PlayerEquipment` (Game.Net): o servidor é dono do Loadout; o cliente só pede (equipar, tirar, largar)
  e o resultado vai aos clientes por SyncList.
- Os números do equipamento (`EquipStats`) vão no estado do motor, que é previsto e reconciliado:
  arma, multiplicadores, habilidade de Q e E, botas. Recargas e efeitos das habilidades contam em ticks
  dentro do estado (`ArmorCooldownTicks`, `ArmorActiveTicks`, `RelicCooldownTicks`, `RelicActiveTicks`,
  `ItemCooldownTicks`). O consumível só é gasto no servidor; se não havia item, a recarga volta no reconcile.
- Vida máxima = base + vida extra da armadura (SyncVar na vida).

## Loot em contêiner (decidido em 14/12)

Nenhum item fica solto no chão. Monstro morto deixa os restos, baú aberto vira o contêiner no lugar dele,
e jogador morto deixa a mochila.

1. F perto do contêiner começa o saque. A janela abre ao lado do inventário: à esquerda o inventário,
   à direita o conteúdo.
2. O conteúdo aparece um por um. O espaço da vez "gira" as cores das raridades, cada vez mais devagar, com
   um tique; quando para, toca um sino que é mais agudo e mais longo quanto maior a raridade.
   Tempo por item: 0,6 s no Comum até 1,2 s no Sazonal.
3. Quem sorteia e decide a ordem é o servidor (os itens ainda escondidos nem vão para o cliente).
   O cliente só anima.
4. Andar mais de 0,5 m ou levar dano interrompe; F de novo continua de onde parou.
5. Clique num item revelado pega; "Pegar tudo revelado" pega todos. Recurso (ouro, osso etc.) vai para os
   recursos; item vai para a bolsa (consumível) ou mochila. Se não couber, fica no contêiner.
6. A chave do Tesouro sai dentro dos restos do último esqueleto da onda 2.
7. Ao morrer: os recursos e a mochila de itens viram um contêiner "mochila de <nome>". O equipamento fica
   (a regra completa de morte é da Etapa C).

Sorteio: os recursos vêm da tabela de antes (LootSettings); além deles, esqueleto tem 30% de chance de 1 item,
baú comum 1–2 itens e baú do tesouro 2–3 itens com raridades mais altas.

## Inventário e HUD

- Tab ou I: espaços equipados, bolsa, mochila, recursos e bolso, com moldura na cor da raridade e dica
  ao passar o mouse. Clique na mochila equipa, clique no equipado tira, Shift+clique larga no chão.
- Barra embaixo: Q, E, Espaço e 1–5 com recarga, nome e moldura de raridade; borda branca enquanto o efeito dura.
- Com inventário ou saque aberto, o mouse não ataca (andar continua).

## Bots

Os bots usam o mesmo fluxo: F no contêiner, esperam a revelação, pegam tudo. O par equipa o cajado da mochila;
os dois equipam o que acharem de raridade maior, usam Q, E, Espaço, poção (vida abaixo de 50%) e pergaminho.

## Testes

- EditMode (ItemsTests): multiplicadores, capacidades, equipar/trocar, arma única, mochila cheia, bolsa menor,
  consumíveis, tempo de revelação, sorteio determinístico, botas.
- Headless com -lag 150 e o teste longo: ver o CHANGELOG-noite.md.

## O que testar no editor

1. Host, Tab: ver o kit. Clicar no cajado da mochila: a espada volta para a mochila e o botão esquerdo dispara.
2. Q (Pele de Pedra), E (Lanterna: a luz cresce), Espaço, 1 (poção), 2 (pergaminho no cursor).
3. Matar um esqueleto e apertar F nos restos: ver a roleta. Andar no meio: para; F continua.
4. Abrir um baú: o saque começa sozinho. Pegar uma armadura rara e equipar: a vida máxima sobe.
