# Fase 0, tarefa 6: vida, dano e morte; espada e escudo

Um jogador pode derrubar o outro com a espada, e todos veem o mesmo resultado. O servidor calcula cada acerto e cada dano.

## Controles

| Ação | Tecla |
| --- | --- |
| Golpe de espada | Botão esquerdo |
| Erguer o escudo (segurar) | Botão direito |
| Esquiva | Espaço |

## Regras (em `Assets/_Project/Data/CombatSettings.asset`)

| Regra | Valor |
| --- | --- |
| Vida | 100 |
| Golpe | 18 de dano, combo de 3, 0,45 s entre golpes, combo volta ao 1º após 0,8 s |
| Área do golpe | 2 m até a borda do alvo, arco de 100° na frente |
| Escudo | reduz 70% do dano vindo de até 60° da mira; anda a 50% e não ataca |
| Morte | sem controle e sem colisão; renasce no ponto de spawn com vida cheia após 3 s |

Os números padrão do GDD também estão no código (`CombatSettings`), então o jogo funciona mesmo sem o asset.

## Rede

- Golpe e escudo entram no input da predição. A cadência do golpe é contada em ticks e faz parte do estado reconciliado, como a recarga da esquiva.
- O acerto é calculado só no servidor, uma vez por golpe (nunca nos replays), pela área do código, não pela malha do modelo.
- O servidor recusa golpe fora da cadência, com escudo erguido, durante a esquiva ou morto.
- A vida e o estado de morto são SyncVar. Morte e renascimento também vão por RPC.
- Ainda sem compensação de lag no acerto: o servidor usa as posições do momento em que recebe o golpe.

## Feedback provisório (sem animação)

- Barra de vida acima de cada personagem ("Morto" quando cai).
- Arco amarelo translúcido no chão a cada golpe.
- Modelo vermelho por um instante ao levar dano.
- Placa azul na frente com o escudo erguido.

## Log para a telemetria (tarefa 11)

O servidor escreve uma linha por dano, morte e renascimento, por exemplo:

```
[Combate] dano atacante=0 vitima=1 arma=espada dano=18 vida=67
[Combate] morte atacante=0 vitima=1 arma=espada
[Combate] renascimento vitima=1 vida=100
```

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`.
3. Aproxime os dois personagens e golpeie com o botão esquerdo. No outro cliente, segure o botão direito virado para o atacante: o dano cai de 18 para 5.
4. Bata até a vida zerar: o personagem some, aparece "Morto" e ele renasce em 3 s.

Teste automático: com `-botmove`, o cliente dono 0 persegue e golpeia, e o outro ergue o escudo em janelas de 2 s. Com servidor + 2 clientes em `-lag 150` por 45 s, houve 4 mortes e 4 renascimentos. Os 3 logs mostraram as mesmas mortes, vidas e posições finais, sem erros de predição.
