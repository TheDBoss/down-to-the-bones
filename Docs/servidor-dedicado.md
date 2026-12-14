# Servidor dedicado (Windows e Linux)

O servidor dedicado é o jogo sem janela, sem som e sem gráficos. Ele só simula a partida e aceita jogadores.

## Gerar o build

Feche a Unity e rode:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\luizh\down-to-the-bones" -executeMethod Game.Editor.ServerBuild.BuildAll -logFile Logs\server-build.log
```

Você também pode usar `BuildWindows` ou `BuildLinux` no lugar de `BuildAll`. Na Unity, os mesmos builds ficam no menu **Down to the Bones > Build servidor dedicado**.

| Sistema | Saída |
| --- | --- |
| Windows | `Builds/Server/Windows/DownToTheBonesServer.exe` e `iniciar-servidor.bat` |
| Linux | `Builds/Server/Linux/DownToTheBonesServer.x86_64` e `iniciar-servidor.sh` |

No log, cada build gera uma linha `[Servidor] ...` com o resultado.

## Módulos do Unity Hub

Esta máquina não tem os módulos de servidor instalados. Hoje ela só tem o build normal do Windows e o WebGL. Sem esses módulos:

- **Windows:** o script gera um build normal do Windows, que roda como servidor com `-batchmode -nographics -server`. Funciona igual, só fica um pouco maior.
- **Linux:** o build é pulado, com um aviso no log.

Para os builds "de verdade", abra o Unity Hub, vá em **Installs > 6000.7.0f1 > Add modules** e marque:

- Windows Dedicated Server Build Support
- Linux Build Support (Mono)
- Linux Dedicated Server Build Support

O script detecta os módulos sozinho e passa a usar o modo servidor. Eu não instalei nada sozinho: é download, e preferi deixar essa decisão com você.

## Rodar

```powershell
Builds\Server\Windows\iniciar-servidor.bat 7770
```

No Linux:

```sh
./iniciar-servidor.sh 7770
```

O servidor usa a porta 7770 em UDP, que pode ser trocada como no exemplo. O log vai para `servidor.log`, ao lado do executável. A telemetria vai para a pasta `Telemetry/`, também ao lado do executável.

Para entrar, os jogadores abrem o jogo e usam **Entrar pelo IP** no menu, com o IP da máquina do servidor. Se o servidor estiver fora da rede local, a porta UDP precisa estar liberada no firewall ou no roteador.

Estes argumentos de linha de comando continuam valendo:

| Argumento | Para quê |
| --- | --- |
| `-port N` | porta |
| `-seed N` | andar fixo |
| `-matchlimit S` | duração máxima da partida, em segundos |
| `-telemetry pasta` | onde gravar a telemetria |
| `-lag MS` | latência simulada, só para teste |
