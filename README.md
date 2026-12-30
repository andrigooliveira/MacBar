<p align="center"><img src="assets/logo.svg" width="128" alt="Logo do MacBar"></p>

# MacBar

Dock e barra superior no estilo do macOS para o Windows. Esconde a barra de tarefas e põe as duas no monitor principal.
Feito para uso pessoal, em C# e WPF, sem bibliotecas externas.

**[⬇ Baixar o instalador](https://github.com/andrigooliveira/MacBar/releases/latest/download/MacBar-Instalador.exe)** · ou o [zip sem instalador](https://github.com/andrigooliveira/MacBar/releases/latest/download/MacBar.zip)

## O que tem

- **Dock:** ampliação ao passar o mouse, apps fixados, prévia das janelas, lixeira e pack com 1.912 ícones.
- **Barra superior:** menus, bandeja do sistema, bateria, relógio e notificações. No centro, uma ilha com a música que está tocando, o app de onde ela vem e os controles. Ela também avisa de volume, bateria e fones, mostra o microfone em uso e conta o tempo: busque `timer 10 min` ou `pomodoro`.
- **Menu iniciar:** abre no lugar do menu do Windows, com programas fixados, todos os programas, arquivos recentes, busca e energia. Posição, tamanho, cores, conteúdo e rodapé se ajustam em **Ajustes > Iniciar** e **Visual do iniciar**, com uma amostra ao lado. Para voltar ao original, desligue em **Ajustes > Iniciar**. Para isso o MacBar observa a tecla Windows; nada do que é digitado é guardado.
- **Busca:** programas, arquivos, ajustes do Windows, contas e web.
- **Painéis:** central de ações, som com mixer por programa, Wi-Fi e Bluetooth.
- **Pastas, contador e segundo monitor:** a dock aceita pastas, que abrem em leque ou grade, mostra quantas mensagens não lidas há nos apps e pode aparecer em todos os monitores.
- **Mission Control:** `Win+F3` mostra todas as janelas abertas lado a lado, cada uma no seu monitor.
- **Seus ajustes em um arquivo:** em **Ajustes > Geral**, salve tudo e importe em outro computador.
- **Módulos:** o [MacFiles](https://github.com/andrigooliveira/MacFiles) e o [MacTask](https://github.com/andrigooliveira/MacTask) podem entrar no lugar do Explorador e do Gerenciador de Tarefas. Ligue em **Ajustes > Módulos**.
- **Ajustes:** tamanho, cores, comportamento e atalhos, com tema claro e escuro.
- **7 idiomas:** português, inglês, espanhol, francês, chinês simplificado, japonês e russo. Começa na língua do Windows; troque no instalador ou em **Ajustes > Geral > Idioma**.

*MacBar speaks English, Spanish, French, Simplified Chinese, Japanese and Russian too. Pick a flag in the installer, or change it later in **Settings > General > Language**.*

## Instalar

1. Baixe e abra o [MacBar-Instalador.exe](https://github.com/andrigooliveira/MacBar/releases/latest/download/MacBar-Instalador.exe).
2. Escolha a pasta, se quer atalho na área de trabalho e se o MacBar abre com o Windows.
3. Clique em **Instalar**. Se faltar o .NET 11, o instalador baixa da Microsoft e o Windows pede sua permissão.

O instalador não tem assinatura digital, então o Windows pode avisar que o editor é desconhecido.
Iniciar com o Windows é só um atalho na pasta Inicializar: para desligar, apague o atalho.

Para remover, abra o `Desinstalar.exe` na pasta do MacBar ou use **Aplicativos instalados** do Windows. Seus ajustes ficam, a não ser que você peça para removê-los também.

### Sem instalador

1. Instale o [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (x64).
2. Baixe o `MacBar.zip` da [última versão](https://github.com/andrigooliveira/MacBar/releases/latest) e extraia em uma pasta sua, como `%USERPROFILE%\MacBar`.
3. Abra o `MacBar.exe`.

Quando sai uma versão nova, aparece uma seta azul na barra. O download só começa quando você clica em **Atualizar**.

## Compilar e abrir

Precisa do Windows 10 (2004) ou mais novo e do SDK do .NET 11.

```powershell
dotnet build MacBar.csproj -c Release
.\bin\Release\MacBar.exe
```

O instalador fica em `instalador/`, usa o .NET Framework que já vem no Windows e é montado pelo `publicar.ps1`.

| Comando | O que faz |
|---|---|
| `MacBar.exe --quit` | Fecha o app e devolve a barra do Windows |
| `MacBar.exe --update` | Atualiza sem abrir o app |
| `MacBar.exe --restore` | Só devolve a barra, se ela tiver ficado escondida |

## Documentação

- [Guia de uso](docs/GUIA.md): cada parte do app, ajustes, atalhos e problemas comuns
- [Design](docs/DESIGN.md): princípios, cores, peças e textos
- [Arquitetura](docs/ARQUITETURA.md): como funciona por dentro
- [Manutenção](docs/MANUTENCAO.md): compilar, traduzir e publicar
- [Histórico](CHANGELOG.md): o que mudou em cada versão

## Traduções

Os textos ficam em `idiomas/textos.txt`: uma linha por texto e uma coluna por língua. Achou uma tradução estranha? Corrija ali e mande um pull request.

## Personalizar

- **Ícone de um app:** botão direito nele na dock, no iniciar ou na busca, **Trocar Ícone…**. Escolha um do pack, o original ou uma imagem sua (SVG, PNG, ICO, JPG, WebP ou BMP). Vale nos três lugares.
- **Ícones de todos os programas:** **Ajustes > Visual da dock > Ícones dos programas…** mostra qual ícone cada um recebeu, quais ficaram sem e quais você trocou.
- **Barra do topo:** em **Ajustes > Visual da barra** ficam os modelos prontos (Mac, Compacta, Transparente e Preta para OLED), altura, tamanho, espaços, cores, opacidade e desfoque. Em **Ajustes > Barra** você escolhe o que aparece nela e o formato do relógio. O botão direito na barra também leva para lá.
- **Liquid Glass:** em **Ajustes > Geral**, ligue **Usar vidro líquido na interface**. Você escolhe onde ele aparece (dock, barra, painéis, busca, menu iniciar, menus e prévias) e ajusta cor, desfoque, refração, borda e separação de cores. Onde há vidro, a opacidade e o desfoque comuns da dock e da barra não valem. Precisa do Windows 11.
- **Telas OLED:** em **Ajustes > Barra**, ligue **Recolher a barra**. Ela some por inteiro e desce quando o mouse encosta no topo.

## Animações das janelas

Com o **Efeito gênio**, as janelas saem do ícone na dock ao abrir e escorrem de volta para ele ao minimizar e fechar, como no macOS. Em **Ajustes > Uso da dock** dá para ligar, desligar e escolher a velocidade: Suave, Normal, Rápida ou Relâmpago, ou uma duração para cada movimento (abrir e restaurar, minimizar, fechar). Precisa do Windows 11; enquanto está ligado, maximizar não usa a animação do Windows.

Não use junto com o mod MacOS Minimize Animation do Windhawk: as duas animações apareceriam ao mesmo tempo.

## Atalhos

| Atalho | O que faz |
|---|---|
| `Windows` ou `Ctrl+Esc` | Abre o menu iniciar do MacBar |
| `Win+F3` | Abre o Mission Control (dá para trocar em **Ajustes > Atalhos**) |
| `Ctrl+Alt+Espaço` | Abre a busca (dá para trocar em **Ajustes > Atalhos**) |
| `Ctrl+Alt+B` | Mostra ou esconde a barra do Windows |

A lista completa, com as teclas de cada tela, está em **Ajustes > Atalhos**.

## Onde ficam os dados

As configurações ficam em `%USERPROFILE%\.macbar`: ajustes, apps fixados na dock e no iniciar, buscas recentes e os ícones do pack, na pasta `icones`.
O pack tem 1.912 ícones, é opcional e se baixa na janela **Ícones dos programas**: veja [como usar](icones/README.md).

## Créditos

O efeito Liquid Glass foi portado do [liquid-dom](https://github.com/AndrewPrifer/liquid-dom), de Andras Prifer, sob a licença MIT: veja [AVISOS.md](AVISOS.md).

## Marcas e direitos

Projeto pessoal, gratuito e sem fins lucrativos, sem vínculo com a Apple, a Microsoft ou qualquer outra empresa citada.
Logos, nomes e marcas pertencem aos seus donos e aparecem só para identificar os programas.
Se você representa uma marca e quer a remoção de algo, [abra uma issue](https://github.com/andrigooliveira/MacBar/issues/new?title=Remo%C3%A7%C3%A3o%20de%20%C3%ADcone).
