# Fase 0, tarefa 7: cajado e 3 magias, com mana e recarga

O jogador troca entre espada e escudo e o cajado. Com o cajado, atira projéteis e lança 3 magias que gastam mana. O servidor calcula todo dano e toda cura.

## Controles

| Ação | Tecla |
| --- | --- |
| Espada e escudo / cajado | 1 / 2 (a troca leva 0,3 s e baixa o escudo) |
| Disparo do cajado | Botão esquerdo |
| Bola de fogo | Q (vai até o ponto do cursor) |
| Rajada de gelo | E |
| Cura | R |

## Regras (em `Assets/_Project/Data/MagicSettings.asset`)

| Item | Valor |
| --- | --- |
| Mana | 100, regenera 5 por segundo |
| Cajado | 12 de dano, 0,6 s entre disparos, alcance 12 m, 18 m/s |
| Bola de fogo | até 12 m, explosão de 3 m com 40 de dano, 25 de mana, recarga de 6 s |
| Rajada de gelo | cone de 6 m e 60°, 15 de dano e 40% de lentidão por 2 s, 20 de mana, recarga de 8 s |
| Cura | 35 de vida em 3 s, 30 de mana, recarga de 12 s |

- As magias só saem com o cajado na mão. O escudo só sobe com a espada e continua reduzindo 70% do dano de projéteis e explosões vindos da frente.
- O servidor recusa magia sem mana, em recarga, durante troca de arma ou esquiva, morto ou com a arma errada.

## Rede

- Troca de arma, disparo e magias entram no input da predição. Arma, tempo de troca, cadência do cajado, as 3 recargas e a lentidão são contados em ticks e fazem parte do estado reconciliado.
- A lentidão do gelo é aplicada pelo servidor no estado da vítima. O cliente da vítima recebe a correção pelo reconcile.
- A mana é SyncVar e só o servidor muda. O cliente usa o valor sincronizado para prever a recarga; se o servidor recusar por falta de mana, o reconcile desfaz a recarga.
- Projéteis são simulados só no servidor, por tick, sem NetworkObject. Eles batem em jogadores (teste no chão contra a cápsula) e em paredes (dois pilares de teste na cena). Os clientes recebem um RPC no disparo e outro no fim, e desenham só uma esfera.
- O dano e a cura acontecem uma vez só, nunca nos replays de reconciliação.

## Feedback provisório

- Esfera roxa (cajado) e laranja (bola de fogo); círculo laranja na explosão; cone azul translúcido no gelo.
- Personagem verde durante a cura e azul-claro enquanto lento.
- Barra de mana azul abaixo da barra de vida.
- HUD no canto inferior esquerdo: arma atual, mana e o estado de Q, E e R (recarga em segundos, "sem mana" ou "pronta").

## Log do servidor

```
[Combate] dano atacante=0 vitima=1 arma=bola_de_fogo dano=40 vida=44
[Combate] dano atacante=0 vitima=1 arma=rajada_de_gelo dano=15 vida=17
[Combate] cura_inicio fonte=cura alvo=0 total=35 segundos=3,0 vida=40
[Combate] cura fonte=cura alvo=0 curado=35 vida=27
[Magia] lancada magia=Fireball jogador=0 mana=63
[Magia] recusada magia=Heal jogador=0 motivo=Cooldown   (só com -logpos ou -botmove)
```

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`.
3. Aperte 2 para pegar o cajado. Atire com o botão esquerdo e use Q, E e R. Veja as recargas e a mana no canto.
4. Na outra janela, fique de espada (1) e segure o botão direito virado para quem atira: o dano cai.

Teste automático (`-botmove`, 50 s, `-lag 150`): um bot pega o cajado e tenta Q, E e R a cada 20 ticks, bem mais rápido que as recargas. O outro defende com o escudo e depois atira de volta. O servidor lançou 3 bolas de fogo, 5 rajadas e 3 curas. Recusou 28 por recarga, 13 por falta de mana e 1 por arma errada. Houve 6 mortes e 6 renascimentos, e servidor e clientes terminaram com as mesmas posições e vidas, sem erros de predição.
