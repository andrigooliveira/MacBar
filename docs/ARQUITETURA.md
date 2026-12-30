# Arquitetura

C# e WPF sobre o .NET 11, para Windows 10 (2004) ou mais novo, 64 bits. A única biblioteca externa é a Svg.Skia, que lê ícones SVG. O resto conversa direto com o Windows.

O código tem comentários em português que explicam o porquê das decisões. Este documento é o mapa; o detalhe está no arquivo.

## Ao abrir

`Program.cs` segue esta ordem:

1. Trata os [argumentos](MANUTENCAO.md#argumentos), se houver.
2. Garante que só um MacBar esteja aberto.
3. Abre um segundo processo, o vigia (`--watchdog`). Se o principal morrer de qualquer jeito, o vigia devolve a barra do Windows e as janelas que estavam no meio de uma animação.
4. Carrega idioma, tema e ajustes.
5. Esconde a barra do Windows e mostra a barra superior, as docks e o menu iniciar.

## Decisões que valem conhecer

- **A barra do Windows é escondida, não alterada.** `TaskbarController` guarda o estado original em `taskbar.state`, que só existe enquanto ela está escondida.
- **Desenho pelo processador.** Sem o Liquid Glass, o app não liga a placa de vídeo: só abrir o motor dela gastaria mais memória que o app inteiro (`Lean.cs`). Com o vidro, ela é ligada.
- **Threads próprias.** A tecla Windows (`StartKey`) e o efeito gênio (`WindowGenie`) têm a sua, para a interface ocupada não atrasar as teclas nem engasgar a animação.
- **O vidro não atrapalha capturas.** `GlassEye` vê a tela como se as janelas do MacBar não existissem, e elas continuam saindo nas capturas do usuário.
- **Gravação segura.** Os ajustes vão para um arquivo temporário que depois troca de nome. Um arquivo estragado ganha uma cópia `.invalido` em vez de ser perdido.
- **Iniciar com o Windows é um atalho** na pasta Inicializar, que a pessoa vê e pode apagar. Não usar chave de registro para isso.
- **Atualizar troca arquivos em uso.** O Windows não deixa apagar um programa aberto, mas deixa mudá-lo de lugar. `Updater` confere o SHA-256, move os antigos, põe os novos e desfaz tudo se algo falhar.

## Dados do usuário

Ficam em `%USERPROFILE%\.macbar`. A variável de ambiente `MACBAR_HOME` muda a pasta.

| Arquivo | Conteúdo |
|---|---|
| `settings.json` | Todos os ajustes |
| `dock.json` | Programas da dock, em ordem |
| `inicio.json` | Programas fixados no iniciar |
| `pastas.json` | Pastas da dock |
| `icones.json` | Ícone escolhido para cada programa |
| `buscas.json` | Buscas recentes |
| `idioma.txt` | Código da língua |
| `icones\` | O pack baixado |
| `proprios\` | Imagens que a pessoa escolheu |
| `antes-de-importar\` | Ajustes anteriores à última importação |
| `taskbar.state`, `genie.state` | Temporários, para desfazer tudo se o app cair |

## Como um programa ganha seu ícone

`IconChoices` vem primeiro: a escolha da pessoa vale mais que tudo. Sem ela, `IconMatch` tenta, nesta ordem:

1. Um ícone com o nome exato do programa.
2. A lista de `KnownIcons`, para executáveis que não lembram o nome.
3. Nomes parecidos, sem acento, versão ou palavras como "Launcher" (`IconNames`): o nome, o jogo, o produto e a descrição.
4. O nome do arquivo, só se ele também aparecer na pasta ou nos dados do programa.
5. O que vem antes de " - " no nome.

Sem um resultado seguro, fica o ícone original.

## Mapa dos arquivos

Classes grandes são divididas em vários arquivos (`partial`): `Dock`, `TopBar`, `Settings`, `Launchpad`, `AudioVolume` e `Native`.

**Base**

| Arquivo | Papel |
|---|---|
| `Program` | Abertura, argumentos e vigia |
| `Settings`, `SettingsDock`, `SettingsBar`, `SettingsStart`, `SettingsGlass` | Valores dos ajustes |
| `SettingsWindow`, `SettingsSearch` | A janela de Ajustes e a pesquisa dela |
| `Backup` | Salvar e importar ajustes |
| `Welcome` | Boas-vindas |
| `Updater` | Procurar e instalar versões |
| `Lean` | Memória, forma de desenhar e segurança ao abrir programas |
| `Theme`, `Ui`, `Kit`, `Icons`, `KeyCaps`, `Flyout` | Cores e peças da interface |
| `Hotkey` | Atalhos que valem no Windows inteiro |

**Dock**

| Arquivo | Papel |
|---|---|
| `Dock`, `DockItem`, `Docks` | A dock, cada item e as docks dos outros monitores |
| `DockMotion`, `DockDrag` | Ampliação e reordenação |
| `DockPreview`, `WindowPreview`, `WindowPeek` | Prévias das janelas |
| `DockBadges`, `Unread` | Número de avisos |
| `FileManager`, `DockDoor` | O MacFiles no lugar do Explorador e o que ele pede para fixar |
| `TaskManager` | O MacTask no lugar do Gerenciador de Tarefas |
| `Modules`, `SettingsModules` | Os apps que trabalham junto e a seção deles nos Ajustes |
| `ScreenScenes` | Os cenários do MacTV na central de ações |
| `DockFolders`, `Folders`, `FolderStack`, `FolderStackIcons` | Pastas |
| `DockSettings`, `PinStore`, `Trash` | Ajustes aplicados, fixados e lixeira |
| `DockGenie` | Conversa com o mod MacOS Minimize Animation do Windhawk |

**Barra e painéis**

| Arquivo | Papel |
|---|---|
| `TopBar`, `TopBarLook`, `TopBarHiding` | A barra, a aparência e o recolhimento |
| `TopBarIsland`, `TopBarHover`, `IslandFace`, `IslandMore`, `Countdown` | A ilha, seus avisos e o timer |
| `NowPlaying`, `MediaSource`, `MediaProgress`, `MicUse` | Música em uso e microfone |
| `TopBarTray`, `TrayShelf`, `TrayHost` | Bandeja do sistema: arraste, ordem e leitura dos ícones |
| `MenuStrip` | Convivência com os menus da Adobe |
| `ControlPanel`, `SoundPanel`, `WifiPanel`, `BluetoothPanel`, `NotificationsPanel` | Painéis |
| `AudioVolume`, `AudioMixer`, `AudioLevel`, `AudioWatch`, `AudioBluetooth` | Som |
| `Wlan`, `Radios`, `SystemStatus` | Rede, Bluetooth, bateria e energia |

**Iniciar, busca e janelas**

| Arquivo | Papel |
|---|---|
| `Launchpad`, `LaunchpadPins`, `LaunchpadMotion` | Menu iniciar |
| `StartKey`, `StartMenu` | Tecla Windows e estado do menu original |
| `Finder`, `SearchWindow`, `Spotlight`, `HitMenu` | Busca |
| `MissionControl`, `MissionLayout` | Mission Control |
| `TaskbarController` | Barra do Windows |
| `WindowGenie`, `GenieCapture`, `GenieImage`, `GeniePainter`, `GenieWindow`, `GenieNative` | Efeito gênio |
| `GlassPane`, `GlassEye`, `GlassBlur`, `GlassEffect`, `Glass.hlsl`, `Backdrop`, `BackdropGlass`, `Blur` | Liquid Glass e desfoque |
| `Native*`, `ShellApi` | Chamadas ao Windows |

**Ícones dos programas**

| Arquivo | Papel |
|---|---|
| `IconPack`, `IconDownload` | O pack e o download |
| `IconMatch`, `IconNames`, `KnownIcons` | Reconhecimento |
| `IconChoices`, `OwnIcons`, `IconsWindow`, `IconsWindowItems`, `AppIcons` | Escolhas da pessoa e a janela de ícones |

**Pastas**

| Pasta | Conteúdo |
|---|---|
| `assets/` | Logo |
| `icones/` | O pack, em PNG e SVG, com catálogo e licenças |
| `idiomas/` | Traduções e bandeiras, usadas pelo app e pelo instalador |
| `instalador/` | O instalador e o desinstalador, um projeto separado |

## Instalador

Usa o .NET Framework 4.8, que já vem no Windows, para abrir antes de o .NET 11 existir no computador. O mesmo projeto gera dois programas: com o `MacBar.zip` dentro é o `MacBar-Instalador.exe`; sem ele, o `Desinstalar.exe`.

Ele instala na conta da pessoa (`%LOCALAPPDATA%\Programs\MacBar`, por padrão), sem pedir administrador. Se faltar o .NET 11, baixa da Microsoft e confere a assinatura antes de abrir. Ao remover, apaga só o que está em `arquivos.txt`.
