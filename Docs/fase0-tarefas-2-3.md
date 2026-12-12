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

## Montar a cena (uma vez, uns 15 minutos)

1. Abra `Assets/Scenes/SampleScene` e salve como `Assets/_Project/Scenes/Dungeon` (File > Save As).
2. Arraste para a cena `Assets/FishNet/Demos/Prefabs/NetworkManager` e `NetworkHudCanvas`.
3. Selecione o NetworkManager na cena e clique em Add Component > **Network Bootstrap**.
4. Chão: GameObject > 3D Object > Plane, com Scale 5, 1, 5.
5. Selecione a Main Camera e clique em Add Component > **Isometric Camera Follow**.
6. Personagem:
   1. GameObject > Create Empty, com o nome `Player`.
   2. Add Component > **Character Controller**, com Center Y = 1 e Height = 2.
   3. Add Component > **Network Object**.
   4. Add Component > **Network Transform**, e **desmarque Client Authoritative**, porque quem move é o servidor.
   5. Add Component > **Player Motor**.
   6. Arraste como filho do Player um modelo de `Art/KayKit/KayKit_Skeletons_1.1_FREE/.../assets/fbx(unity)` ou de `characters/fbx` (provisório até importar o Adventurers).
   7. Arraste o Player da Hierarchy para `Assets/_Project/Prefabs/Player` e depois apague o Player da cena.
7. Selecione o NetworkManager e, no componente **Player Spawner**, coloque o prefab Player no campo Player Prefab.
8. Em File > Build Profiles, deixe só a cena Dungeon na lista.
9. Salve a cena.

## Testar com 2 clientes

**Opção A, pelo editor (mais rápida):**

1. Em Window > Package Manager > Unity Registry, instale o **Multiplayer Play Mode**.
2. Em Window > Multiplayer > Multiplayer Play Mode, ative o **Player 2**.
3. Dê Play. Na janela principal, clique em **Server** e depois em **Client** no HUD. Na janela do Player 2, clique em **Client**.
4. Ande com WASD em cada janela.

**Opção B, por build:**

1. Em File > Build Profiles > Windows, faça o build em `Builds/Windows/` com o nome `DownToTheBones`.
2. Rode `Tools/run-local.bat`.

## Pronto quando

- Os 2 clientes conectam e cada um vê o outro personagem.
- Cada câmera segue o próprio personagem.
- O movimento de um aparece no outro sem tremer.
