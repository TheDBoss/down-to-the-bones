# Fase 0, tarefa 5: esquiva e mira com o mouse

O personagem olha para o ponto do chão sob o cursor e esquiva com Espaço. As duas coisas rodam dentro da predição da tarefa 4: o seu cliente responde na hora, e o servidor confere.

## Regras

| Regra | Valor | Onde |
| --- | --- | --- |
| Distância da esquiva | 4 m | `DodgeRules.Distance` |
| Duração | 0,2 s (6 ticks a 30 Hz) | `DodgeRules.DurationSeconds` |
| Recarga, a partir do início | 1,2 s (36 ticks a 30 Hz) | `DodgeRules.CooldownSeconds` |
| Direção | a do movimento; parado, a da mira | `DodgeRules.Direction` |

- A mira vai no input replicado como um vetor no chão. Sem ponto válido do mouse, ela fica a última.
- A recarga é contada em ticks e faz parte do estado reconciliado. O servidor recusa esquiva em recarga, e o cliente não diverge.
- Os outros clientes repetem movimento e mira por até 1 tick enquanto o input não chega, mas nunca adivinham uma esquiva.

## Arquivos

- `Scripts/Shared/DodgeRules.cs`: regras puras (ticks, velocidade da esquiva, direção, mira).
- `Scripts/Net/PlayerMotor.cs`: mira e esquiva no `[Replicate]`; recarga e esquiva no `[Reconcile]`.
- `Tests/EditMode/DodgeRulesTests.cs`: 7 testes novos.

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`.
3. Mova o mouse: o personagem gira junto. Aperte Espaço andando e parado. Apertar de novo antes de 1,2 s não faz nada.

Teste automático: `-botmove` agora também gira a mira e tenta esquivar a cada 25 ticks, mais rápido que a recarga. Com servidor + 2 clientes em `-lag 150`, as posições e rotações finais nos 3 logs ficaram iguais, sem erros de predição.
