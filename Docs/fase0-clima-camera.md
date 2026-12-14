# Fase 0: clima e câmera

Esta etapa entrou antes da tarefa 9. A masmorra ficou escura, a câmera virou perspectiva e um painel permite ajustar tudo jogando.

![Vista nova no escuro](img/clima-camera.png)

## Câmera

- A câmera agora é em perspectiva, de cima e inclinada. Os valores padrão foram escolhidos pelo Luiz no painel F1 em 14/12/2026: 48,75° de inclinação, giro 0° (a câmera fica ao sul e olha para o norte), 33,5° de campo de visão, 24 m de distância e suavização de 0,12 s. Antes eram 55°, 45°, 38° e 16 m.
- A rodinha do mouse aproxima e afasta, entre 16,75 m e 24 m.
- O WASD segue a tela mesmo se o giro mudar. O cliente converte o WASD em direção no mundo com o giro atual e envia essa direção ao servidor. O servidor só confere o tamanho, então a regra de movimento é a mesma para qualquer câmera.
- A mira com o mouse continua igual: um raio da câmera até o plano dos pés, o que funciona em perspectiva.
- Os valores padrão ficam em `Assets/_Project/Data/CameraSettings.asset`.

## Painel F1

Aperte **F1** no jogo para abrir o painel. Ele só existe no cliente, e as mudanças valem na hora.

- Câmera: inclinação, giro, campo de visão, distância atual, distância inicial, zoom mínimo e máximo, suavização.
- Tocha do jogador: intensidade, alcance, tremulação.
- Ambiente: luz ambiente.

O botão **Salvar como padrão** grava os valores neste arquivo:

```
%USERPROFILE%\AppData\LocalLow\DefaultCompany\Down to the bones\clima-camera.json
```

O caminho completo aparece no painel. O arquivo é carregado por cima do asset cada vez que o jogo abre, então o que você salvar vira o padrão nesse computador, inclusive as luzes. Um build limpo, sem esse arquivo, já abre com a câmera escolhida e com as luzes padrão do projeto. As luzes padrão não mudaram, porque a escolha delas ainda está em aberto: tocha com intensidade 3,2 e alcance 10 m, e ambiente 0,05. No JSON salvo no PC do Luiz, a tocha tem 2,9 de intensidade e 4,25 m de alcance, e o ambiente está em 0,18. Para voltar às luzes do projeto, apague o JSON. No editor, o botão também grava no `CameraSettings.asset`. Com os valores do arquivo eu deixo a escolha fixa no projeto.

## Clima escuro

- A luz geral quase sumiu: o ambiente ficou em 0,05, e a luz direcional fraca e azulada.
- Cada jogador carrega uma tocha, uma luz pontual quente com tremulação. Ela é só visual em cada cliente e não passa pela rede.
- Cada sala tem até 2 tochas fracas nas paredes norte e leste, e o portal de saída tem um brilho azul pulsando, para orientar no escuro.
- O pós-processamento é leve: vinheta, bloom suave, sombras puxando para o azul e um pouco mais de contraste. Ele fica em `Assets/_Project/Data/DungeonVolume.asset`.

### Desempenho

- Só a tocha do jogador local projeta sombra (sombra suave). Uma luz pontual com sombra desenha a cena 6 vezes por quadro, uma para cada lado do cubo de sombra, por isso as tochas dos outros jogadores e as das paredes ficam sem sombra.
- Por quadro, isso dá 1 luz com sombra e mais algumas sem sombra por perto. O URP já está configurado para até 4 luzes extras por objeto.
- O pós-processamento custa pouco: alguns passes de tela cheia.

## Paredes

Com a câmera mais alta (55° em vez de 30°), as paredes baixas dos lados sul e oeste não tampam o personagem, como mostra a captura. Com o giro 0°, a câmera fica ao sul. As paredes do sul ficam de frente para ela e são baixas. As do oeste ficam de lado e também são baixas. Se a câmera girar para o norte ou para o leste no F1, as paredes altas passam para o lado da câmera e podem tampar a visão. Aí eu troco as paredes baixas fixas por paredes que ficam transparentes.

## Testar

1. Gere o build (menu **Down to the Bones > Build Windows**).
2. Na pasta `Tools`, rode `.\run-local.bat 150`.
3. Use a rodinha para o zoom. Aperte F1, mexa nos controles e clique em **Salvar como padrão** quando gostar.
4. Me mande o conteúdo do `clima-camera.json`, ou só diga que salvou, que eu leio o arquivo daqui.

## Verificação

- Testes EditMode: 40 de 40. O teste da esquiva foi ajustado porque o movimento agora chega em direção do mundo.
- Teste automático com `-seed 42`, `-lag 150` e 2 bots: servidor e clientes montaram o mesmo andar (`hash=C1719C81`). Nenhuma linha `[Pos]` ficou fora do chão. O bot andou nas 4 direções e parou nas paredes (x = 0,98 e x = 10,98). As posições finais foram iguais nos 3 processos, sem exceções.
- A captura `Docs/img/clima-camera.png` foi gerada por `-executeMethod Game.Editor.DungeonPreview.CaptureMood`, com as mesmas luzes, câmera e pós-processamento do jogo. As capturas da tarefa 8 são de antes do escuro.
