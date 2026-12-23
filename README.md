<p align="center"><img src="assets/logo.svg" width="128" alt="Logo do MacBar"></p>

# MacBar

Dock e barra superior no estilo do macOS para o Windows. Esconde a barra de tarefas e põe as duas no monitor principal.
Feito para uso pessoal, em C# e WPF, sem bibliotecas externas.

## O que tem

- **Dock:** ampliação ao passar o mouse, apps fixados, prévia das janelas, lixeira e pack de ícones próprio.
- **Barra superior:** menus, bandeja do sistema, música tocando, bateria, relógio e notificações.
- **Busca:** programas, arquivos, ajustes do Windows, contas e web.
- **Painéis:** central de ações, som com mixer por programa, Wi-Fi e Bluetooth.
- **Ajustes:** tamanho, cores, comportamento e atalhos, com tema claro e escuro.

## Compilar e abrir

Precisa do Windows 10 (2004) ou mais novo e do SDK do .NET 11.

```powershell
dotnet build MacBar.csproj -c Release
.\bin\Release\MacBar.exe
```

| Comando | O que faz |
|---|---|
| `MacBar.exe --quit` | Fecha o app e devolve a barra do Windows |
| `MacBar.exe --restore` | Só devolve a barra, se ela tiver ficado escondida |

## Atalhos

| Atalho | O que faz |
|---|---|
| `Ctrl+Alt+Espaço` | Abre a busca (dá para trocar nos ajustes) |
| `Ctrl+Alt+B` | Mostra ou esconde a barra do Windows |

## Onde ficam os dados

As configurações ficam em `%USERPROFILE%\.macbar`: ajustes, apps fixados, buscas recentes e os ícones do pack, na pasta `icones`.
Os ícones não vêm neste repositório.
