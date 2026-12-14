# Fase 0, tarefa 4: movimento com predição

Objetivo: o seu personagem responde na hora ao WASD, mesmo com latência, e os 2 clientes continuam vendo as mesmas posições que o servidor.

## Como funciona

- O cliente dono simula o próprio input no mesmo tick em que aperta a tecla (predição) e manda o input ao servidor.
- O servidor roda o mesmo cálculo, que é a verdade, e devolve posição, rotação e velocidade vertical (reconcile).
- Se o cliente divergiu, ele volta ao estado do servidor e refaz os inputs que ainda não foram confirmados.
- Os outros clientes recebem os inputs encaminhados e repetem o último input por até 1 tick para não travar.
- Só o objeto `Visual` é suavizado (`NetworkTickSmoother`); a raiz com o `CharacterController` vai direto para o valor certo.
- Anti-trapaça: o servidor descarta input com NaN e limita o módulo a 1 (no máximo 5 m/s).

## Arquivos

| Arquivo | Assembly | O que faz |
| --- | --- | --- |
| `Scripts/Shared/PlayerMovement.cs` | Game.Shared | Regras puras: velocidade, gravidade, limpeza do input |
| `Scripts/Net/PlayerMotor.cs` | Game.Net | `[Replicate]` e `[Reconcile]` do FishNet 4.7.5 |
| `Scripts/Net/NetworkBootstrap.cs` | Game.Net | Novo argumento `-lag <ms>` liga o simulador de latência |
| `Scripts/Editor/Phase0SceneBuilder.cs` | Game.Editor | Prefab sem NetworkTransform, com predição ligada no NetworkObject |
| `Tests/EditMode/PlayerMovementTests.cs` | Testes | 5 testes das regras de movimento |

## Testar

Gere o build (menu **Down to the Bones > Build Windows**) e rode:

- Sem lag: `Tools\run-local.bat`
- Com 150 ms de ida e volta: `Tools\run-local.bat 150`

O `-lag` vale só para quem recebe o argumento; o script passa para o servidor e os 2 clientes, e cada lado atrasa metade. No build normal ele fica desligado.

O servidor de teste não tem janela. Por isso:

- O `run-local.bat` fecha, antes de abrir, qualquer `DownToTheBones.exe` que tenha ficado de um teste anterior.
- O servidor recebe `-autoquit`: fecha sozinho 30 s depois que o último cliente sai. Um cliente fechado à força cai em 10 s. Servidor dedicado de verdade não usa essa flag.
- `Tools\stop-local.bat` fecha tudo na hora.

Teste automático sem teclado: `-botmove` faz o cliente andar em quadrado por 20 s e parar, e `-logpos` escreve `[Pos]` no log a cada segundo. Com servidor + 2 clientes em `-lag 150 -botmove`, as posições finais nos 3 logs ficaram iguais.

## Pronto quando

- Com `run-local.bat 150`, o seu personagem anda sem atraso perceptível.
- O outro personagem anda liso, sem tremer.
- Ao parar, os 2 clientes mostram os personagens no mesmo lugar.
