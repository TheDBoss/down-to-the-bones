# Down to the Bones

Masmorra de extração com PvP e loot + base construível com raid, mundo com wipe a cada 14 dias. Fantasia medieval, PC/Steam, Unity 6 (URP), câmera de cima, perspectiva. Só online: FishNet 4.7, servidor dedicado autoritativo, tick 30/s. Uma arma por vez (Marcial, Distância, Mágico, Ocultismo), equipamento com raridade. Free-to-play só com cosméticos. Arte provisória KayKit (CC0); o jogo terá modelos próprios low poly.
Time: Luiz (programador, 10 a 20 h/semana) + Claude. Fale em português do Brasil; código e nomes de arquivo em inglês. Estrutura de código e regras de dependência: `README.md`.

## Regras do Luiz
- **Desempenho desde o início:** limites em `Docs/desempenho.md`. Modelo com o mínimo de polígonos que ainda fica bom. Passou do limite, justifique em `Docs/decisoes.md`.
- **Faça, não mande passos:** compile, teste, builde e commite você mesmo (skill `unity-no-pc`). Ao Luiz vai só o resultado e o que ele deve jogar.
- Push direto na `main` (dev solo).
- Peça confirmação antes de gastar dinheiro ou crédito (geradores de IA, FishNet Pro, assinaturas), instalar programa ou plugin no PC, apagar arquivo ou publicar.

## Quem faz o quê
A sessão principal é o diretor: conversa com o Luiz, faz o que é pequeno e chama um agente (`.claude/agents/`) só quando a tarefa é fechada e cabe num resumo curto.

| Pedido | Agente | Skills principais |
|---|---|---|
| Plano, tarefas, estimativa | produtor | steam-publish |
| Regra de jogo, números, economia, salas | game-designer | rpg, roguelike, survival-crafting, level-design |
| C# de gameplay, UI, IA de monstro | programador-unity | unity-*, game-ai, unity-no-pc |
| Rede, servidor, anticheat | engenheiro-de-rede | fishnet-autoritativo, unity-no-pc |
| Modelo 3D no Blender, direção de arte, concept | artista-3d | blender-lpm-skill, blender-* |
| Arte no Unity, shader, animação, fps | tech-artist | unity-animation, shader-programming, performance-optimization |
| Teste, bug, playtest, telemetria | qa-balanceamento | unity-no-pc, performance-optimization |
| Som e música | designer-de-audio | sound-effects, audio-design |

Lista completa e origem das skills: `.claude/skills/README.md`.

## Economia
Leia só os arquivos da tarefa, aponte caminhos em vez de colar conteúdo, resposta curta com resultado primeiro, busca na web só para fato que muda (versão de API, preço, licença). Modelo: Haiku para tarefa mecânica, Sonnet para a maioria, Opus para rede e arquitetura.

## Licenças
Todo asset externo ou gerado vai para `Docs/licencas-assets.md`. Skills de terceiros: `.claude/skills/README.md`.
