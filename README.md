# Down to the Bones

Jogo multiplayer de fantasia medieval: masmorras compartilhadas com loot, PvP e extração, e uma base com armadilhas e monstros defensores. PC/Steam, Unity 6, câmera isométrica, só online.

- Plano da Fase 0: https://claude.ai/artifact/8hCaL3aLDi12WB91MKwfFg
- Requisitos: https://claude.ai/artifact/Pv6D5QCVboXrJ6ZFb3R2pb

## Como abrir o projeto pela primeira vez

1. Instale o Git LFS e rode `git lfs install` uma vez.
2. Clone este repositório.
3. No Unity Hub, crie um projeto **Unity 6 LTS** com o template **Universal 3D (URP)** numa pasta qualquer.
4. Copie as pastas `Assets`, `Packages` e `ProjectSettings` desse projeto novo para dentro do clone, **sem sobrescrever** o que já existe em `Assets/_Project`.
5. Abra o clone no Unity Hub (Add > Add project from disk).
6. Importe o FishNet (Asset Store ou Package Manager por URL do Git) e o Input System.
7. Importe os pacotes KayKit em `Assets/_Project/Art/KayKit/` (Dungeon Remastered, Medieval Builder, Adventurers, Skeletons).
8. Faça commit de `Packages/`, `ProjectSettings/` e de todos os arquivos `.meta`.

## Estrutura

```
Assets/_Project/
  Art/        pacotes de arte importados (não editar)
  Prefabs/    Player, Monsters, Rooms, Props
  Scenes/     Boot, MainMenu, Dungeon, ServerOnly
  Data/       ScriptableObjects de armas, magias, monstros e loot
  Scripts/
    Shared/   Game.Shared: regras e cálculos, sem rede
    Net/      Game.Net: única camada que conhece o FishNet
    Server/   Game.Server: autoridade, IA, loot, salas, telemetria
    Client/   Game.Client: câmera, input, UI, efeitos
  Tests/      EditMode e PlayMode
Assets/ThirdParty/   plugins de terceiros
Docs/                GDD e decisões técnicas
Tools/               scripts de build e servidor local
```

Regra de dependência: `Client` nunca referencia `Server`. Lógica de jogo não chama o FishNet diretamente, só via `Game.Net`.

## Licenças de assets

Registre cada pacote importado em `Docs/licencas-assets.md` (nome, link, licença, data).
