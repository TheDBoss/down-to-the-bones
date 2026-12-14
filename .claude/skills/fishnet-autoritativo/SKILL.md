---
name: fishnet-autoritativo
description: Padrões de rede do Down to the Bones com FishNet 4.x e servidor autoritativo (predição com Replicate/Reconcile, SyncVar, RPCs, ticks, latência simulada). Use ao criar ou revisar qualquer coisa que precise sincronizar entre jogadores, como combate, loot, inventário, monstros e extração.
---

# Rede no Down to the Bones

O jogo é só online, com PvP e perda de loot. Por isso **o servidor decide tudo** e o cliente só envia input e mostra o estado.

## Onde o código mora
- `Game.Shared` tem as regras puras (dano, loot, esquiva), sem FishNet e com testes EditMode. Toda conta nova começa aqui.
- `Game.Net` é a única camada que conhece o FishNet (ex.: `PlayerMotor`, `PlayerHealth`, `LootDrop`, `RunDirector`).
- `Game.Client` não referencia o servidor. Cuida de efeito, UI e câmera.

## Padrões que já usamos
- **Movimento e esquiva com predição:** `IReplicateData` (input) + `IReconcileData` (estado), `[Replicate]` e `[Reconcile]`, simulando em `TimeManager_OnTick`. Recargas contam em **ticks** (`DodgeRules.SecondsToTicks`), nunca em `Time.time`, para o reconcile bater.
- **Estado replicado:** `SyncVar<T>` mudado só em métodos `[Server]` (ex.: vida, morte).
- **Efeito visual:** `[ObserversRpc(RunLocally = true)]`, que só mostra e não decide nada.
- **Loot:** o servidor sorteia o conteúdo do contêiner e o cliente apenas anima a revelação.
- Tick de 30/s. Servidor dedicado com `-batchmode -nographics -server`.

## Checklist para cada coisa nova de rede
1. Escreva uma linha: quem é dono do dado, quem pode mudar, direção e frequência.
2. O que o servidor valida (distância, recarga, munição, posse do item, se está vivo)? Cliente nunca envia "acertei" ou "peguei o item X", só a intenção.
3. Sincronize o mínimo necessário. Siga os limites de rede em `Docs/desempenho.md` (até 30 KB/s por jogador, interest management).
4. Escreva a regra em `Game.Shared` com teste, e depois a ligação em `Game.Net`.
5. Teste com `Tools\headless-test.ps1 -Lag 150` (servidor + 2 bots) e confira os logs (skill `unity-no-pc`).
6. Releia procurando **confiança no cliente**. Cada caso achado é bug.

## Antes de usar API do FishNet
A API muda entre versões (o projeto usa 4.7.x). Confira na documentação oficial (fish-networking.gitbook.io) ou no código em `Assets/FishNet` antes de usar um método que ainda não aparece no projeto. Lag compensation é do FishNet Pro: só com ok do Luiz.
