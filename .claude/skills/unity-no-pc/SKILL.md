---
name: unity-no-pc
description: Compila, testa, builda, captura imagens e roda o teste headless do Down to the Bones no PC Windows do Luiz pela linha de comando (Unity em batchmode). Use sempre que precisar verificar uma mudança de verdade, gerar build, rodar testes EditMode ou tirar capturas da masmorra.
---

# Rodar o projeto no PC do Luiz

O projeto fica em `C:\Users\luizh\down-to-the-bones` (Unity 6000.7, URP, FishNet). O Luiz prefere que o Claude faça, não que mande passos no editor.

## Antes de tudo
- **A Unity precisa estar fechada.** Batchmode falha se o mesmo projeto estiver aberto no editor. Se estiver, peça ao Luiz para fechar.
- Unity: `$U = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"` (confira a versão em `ProjectSettings/ProjectVersion.txt`).
- Shell é PowerShell: rode scripts com `.\` e passe `-logFile` sempre, depois leia o log.

## Comandos
| O quê | Comando (adicione `-batchmode -quit -projectPath . -logFile Logs\<nome>.log`) |
|---|---|
| Montar cena e prefabs | `-executeMethod Game.Editor.Phase0SceneBuilder.BuildAll` |
| Build Windows | `-executeMethod Game.Editor.WindowsBuild.Build` → `Builds\Windows\DownToTheBones.exe` |
| Build servidor | `-executeMethod Game.Editor.ServerBuild.BuildAll` (ver `Docs/servidor-dedicado.md`) |
| Testes EditMode | `-runTests -testPlatform EditMode -testResults Logs\editmode.xml` (sem `-quit`) |
| Captura do andar | `-executeMethod Game.Editor.DungeonPreview.Capture -seed 42` → `Docs/img` (também `CaptureMood`, `CaptureSkeletons`, `CaptureExtraction`, `CaptureAnimations`) |
| Validar navegação | `-executeMethod Game.Editor.NavProbe.Run` (varre andares procurando porta bloqueada) |

Depois do build:
- Teste em rede com bots: `powershell -File Tools\headless-test.ps1 -Seconds 300 -Lag 150 -Seed 42`, depois leia `Logs\t_server.log`, `t_c1.log`, `t_c2.log`.
- Telemetria: `Tools\telemetry-summary.ps1`. Partida local para o Luiz: `Tools\run-local.bat` (fecha restos e o servidor sai sozinho).

## Fluxo de uma mudança
1. Compilar (qualquer `-executeMethod` serve) e ler o log procurando `error CS`.
2. Rodar os testes EditMode e ler o XML. Só dizer "pronto" com 0 falhas.
3. Se mexeu em rede ou combate: build + `headless-test.ps1` com `-Lag 150`.
4. Se mexeu no visual: captura em `Docs/img` e olhar a imagem antes de entregar.
5. Commit com mensagem em português e push direto na `main` (dev solo, combinado com o Luiz). Atualize `Docs/` se a regra mudou.

## Cuidados
- Existe uma cópia antiga em `C:\Users\luizh\unityProjects\Down to the bones`: não use.
- Mostre ao Luiz só o resultado (o que mudou, o que testou, o que ele deve jogar), não o log.
