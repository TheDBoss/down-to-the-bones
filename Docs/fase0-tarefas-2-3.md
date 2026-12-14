# Fase 0, tarefas 2 e 3: câmera isométrica e 2 clientes conectados

Objetivo: dois clientes conectados a um servidor, cada um vendo o outro andar com WASD na câmera isométrica.

O movimento desta etapa é autoritativo simples: o cliente manda o input e o servidor move. Por isso o seu personagem anda com um pequeno atraso. A tarefa 4 troca isso por predição, e o atraso some.

## Scripts (já no repositório)

| Script | Assembly | O que faz |
| --- | --- | --- |
| `Scripts/Shared/IsoMath.cs` | Game.Shared | Converte WASD da tela para direção no mundo (giro de 45°) |
| `Scripts/Net/PlayerMotor.cs` | Game.Net | Dono manda input por tick; servidor limita e move com CharacterController |
| `Scripts/Net/LocalPlayer.cs` | Game.Net | Avisa a câmera quando o personagem local nasce |
| `Scripts/Net/NetworkBootstrap.cs` | Game.Net | Inicia servidor ou cliente por argumento (`-server`, `-client`) |
| `Scripts/Client/IsometricCameraFollow.cs` | Game.Client | Câmera ortográfica 30°/45° seguindo o jogador local |
| `Tools/run-local.bat` | | Abre 1 servidor e 2 clientes a partir do build |

## Montar a cena (automático)

Na Unity, menu **Down to the Bones > Fase 0 > Montar cena de teste**. O script `Scripts/Editor/Phase0SceneBuilder.cs` cria:

- O prefab `Prefabs/Player/Player` (CharacterController, NetworkObject, NetworkTransform com autoridade do servidor, PlayerMotor e o modelo Skeleton_Warrior).
- A cena `Scenes/Dungeon` com chão, câmera isométrica, NetworkManager do FishNet com Network Bootstrap, Player Spawner configurado com 2 pontos de nascimento e o HUD de conexão.
- A lista de cenas do build, só com a Dungeon.

Pela linha de comando, com a Unity fechada: `Unity.exe -batchmode -quit -projectPath . -executeMethod Game.Editor.Phase0SceneBuilder.BuildAll`.

Build de Windows: menu **Down to the Bones > Build Windows** ou `-executeMethod Game.Editor.WindowsBuild.Build`.

## Testar com 2 clientes

**Opção A, pelo editor (mais rápida):**

1. Em Window > Package Manager > Unity Registry, instale o **Multiplayer Play Mode**.
2. Em Window > Multiplayer > Multiplayer Play Mode, ative o **Player 2**.
3. Dê Play. Na janela principal, clique em **Server** e depois em **Client** no HUD. Na janela do Player 2, clique em **Client**.
4. Ande com WASD em cada janela.

**Opção B, por build:**

1. Menu **Down to the Bones > Build Windows**.
2. Rode `Tools/run-local.bat`.

## Pronto quando

- Os 2 clientes conectam e cada um vê o outro personagem.
- Cada câmera segue o próprio personagem.
- O movimento de um aparece no outro sem tremer.
