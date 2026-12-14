# Ideias da noite (para o Luiz aprovar ou rejeitar)

Coloquei estas ideias no jogo, mas ainda são sugestões. Cada uma diz como desligar ou desfazer. Marque o que fica.

## 1. Cinco salas novas, uma variação de cada tipo

| Sala | Tamanho | O que tem |
| --- | --- | --- |
| `entrance_b` | 16 × 12 m | acampamento com mesa, barris e 4 pontos de entrada |
| `combat_c` (cripta) | 16 × 20 m | duas fileiras de colunas decoradas, escombros no meio e esqueletos nos cantos |
| `trap_c` | 12 × 12 m | espinhos no meio e em dois cantos, baú no canto oposto à entrada |
| `treasure_b` | 16 × 12 m | baú de ouro no fundo, estante, moedas e espada dourada de enfeite |
| `exit_b` | 16 × 16 m | portal no meio, cercado por quatro colunas |

O gerador sorteia entre as variações de cada tipo, então os andares ficam mais diferentes entre si. As salas usam só peças do KayKit que já estão no projeto.

**Efeito colateral:** a mesma seed agora gera outro andar. A seed 42 não é mais o andar das capturas antigas.

**Para desfazer:** apague as 5 linhas novas em `RoomCatalog.All` (`Shared/Dungeon/RoomCatalog.cs`) e rode o builder.

- [ ] Aprovar
- [ ] Rejeitar

## 2. Eventos do andar

Metade dos andares sorteia um evento:

| Evento | Efeito |
| --- | --- |
| Andar abençoado | baús e esqueletos soltam o dobro de itens |
| Horda | a segunda onda vem com 2 guerreiros a mais |
| Escuridão | as tochas das paredes ficam apagadas; só a tocha de cada jogador ilumina, e o brilho do portal continua |

O evento aparece numa faixa no topo da tela por 7 s quando o andar começa. Ele sai da seed: servidor e clientes chegam ao mesmo evento sem mandar nada pela rede. A telemetria grava o evento em `match_start` (campo `evento`).

**Para desligar:** `FloorEvents.Enabled = false` em `Shared/FloorEvents.cs`.

- [ ] Aprovar
- [ ] Rejeitar
- [ ] Aprovar só alguns eventos: ______

## 3. Sons de acerto gerados em código

A fila pedia som CC0 (por exemplo, da Kenney), mas baixar arquivos precisaria da sua autorização. Por isso fiz dois sons sintetizados no código:

- um "tec" agudo para acerto;
- um "tum" grave para quando você apanha.

Eles não usam nenhum arquivo de terceiros. Para desligar, use a opção **Sons de acerto** no F1. Se quiser os sons da Kenney (CC0), me autorize a baixar o pacote e eu troco os sons, registrando em `Docs/licencas-assets.md`.

- [ ] Manter sintetizados
- [ ] Trocar por Kenney (autorizo o download)

## 4. Fogo amigo (só uma observação, não mudei nada)

Nos testes com bots, quase todo o dano que os jogadores recebem vem da bola de fogo do colega. Com dois humanos isso deve acontecer menos, mas vale decidir:

- se a bola de fogo deve ou não machucar aliados;
- se o dano em aliados deve ser reduzido, por exemplo para 50%.

- [ ] Manter
- [ ] Reduzir
- [ ] Tirar
