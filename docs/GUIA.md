# Guia de uso

Para instalar, veja a [apresentação](../README.md#instalar). Na primeira abertura, uma tela de boas-vindas pergunta a aparência, a dock e a barra; cada escolha vale na hora. A dock começa com os programas que estavam fixados na barra de tarefas do Windows.

## Dock

- **Clique** abre o programa ou traz a janela. No programa em uso, o clique minimiza (dá para trocar por alternar janelas ou nada).
- **Botão do meio** abre outra janela do programa.
- **Botão direito** mostra o menu, com fixar e **Trocar Ícone…**.
- **Arrastar** muda a ordem. **Travar ordem dos ícones** impede mudanças sem querer.
- **Parar o mouse** em um programa aberto mostra a prévia das janelas; parar em uma prévia abre a visão grande.
- **Pastas** ficam na ponta, antes da lixeira, e abrem em leque ou grade, em ordem alfabética ou com os mais recentes primeiro. Dentro delas, o botão direito em um programa troca o ícone dele. Para a própria pasta, há ícones genéricos no pack, como Jogos, Livros e Trabalho.
- **Número vermelho** é a quantidade de avisos. Ele vem do título da janela, como em "(3) Discord", e da central de notificações do Windows.

A dock pode sumir só quando uma janela encosta nela, sempre ou nunca.

## Barra superior

- **Esquerda:** botão do Windows, programa em uso e menu Janela.
- **Centro:** a ilha.
- **Direita:** bandeja, bateria, volume, Bluetooth, rede, busca, central de ações e relógio.

A seta recolhe os ícones da bandeja que estão antes dela. Arraste um ícone para mudar a ordem, ou passe-o pela seta para ele ficar sempre à vista.

A roda do mouse sobre o ícone de volume muda o som. O relógio abre o calendário e as notificações. O botão direito na barra leva aos ajustes dela.

Com o Photoshop e outros programas da Adobe, a faixa de menus do programa se junta à barra. Para desligar: **Ajustes > Barra > Juntar com os menus do Photoshop**.

### Ilha

Mostra a música que está tocando e de qual programa ela vem. Passe o mouse para ver os controles, pare nela para abrir o painel e clique no nome para ir ao programa.

Ela também avisa de volume, bateria, carregador e fones, mostra qual programa usa o microfone e conta o tempo. Para contar, escreva na busca `timer 10 min` ou `pomodoro`.

## Menu iniciar

Abre com a tecla `Windows`, com `Ctrl+Esc` ou pelo botão da dock. Tem os programas fixados, todos os programas, arquivos recentes, busca, sua conta e energia. Arraste os fixados para mudar a ordem.

Para voltar ao menu do Windows, desligue **Ajustes > Iniciar > Usar no lugar do menu Iniciar do Windows**.

## Busca

Abre com `Ctrl+Alt+Espaço`. Encontra programas, arquivos e ajustes do Windows, faz contas e começa o timer. Tudo é procurado no computador; a linha **Buscar na web** só abre o navegador se você a escolher.

## Mission Control

`Win+F3` mostra todas as janelas abertas lado a lado, cada uma no seu monitor. Clique em uma para ir até ela ou use o botão do meio para fechá-la.

## Ajustes

`Ctrl+F` procura uma opção em todas as seções. Tudo vale na hora.

| Seção | O que há nela |
|---|---|
| **Geral** | Iniciar com o Windows, idioma, tema claro ou escuro, sumir em tela cheia, Liquid Glass, salvar e importar ajustes, atualizações |
| **Módulos** | Os outros apps Mac: abrir ou baixar, MacFiles no lugar do Explorador e MacTask no lugar do Gerenciador de Tarefas |
| **Iniciar** | Usar no lugar do menu do Windows, posição, conteúdo, arquivos recentes e botões do rodapé |
| **Visual do iniciar** | Modelos prontos, tamanho, fundo e animação, com amostra ao lado |
| **Dock** | Modelos prontos, tamanho, posição e ampliação |
| **Visual da dock** | Fundo, indicador de programa aberto e ícones |
| **Uso da dock** | O que aparece nela, prévias, efeito gênio, quando esconder e o que cada clique faz |
| **Barra** | O que aparece na barra e na ilha, relógio e recolher para telas OLED |
| **Visual da barra** | Modelos prontos, tamanho, fundo e cor dos textos |
| **Atalhos** | A lista completa, e a troca dos atalhos da busca e do Mission Control |

O Liquid Glass e o efeito gênio precisam do Windows 11.

## Atalhos

| Onde | Atalho | O que faz |
|---|---|---|
| Em qualquer lugar | `Windows` ou `Ctrl+Esc` | Abre o menu iniciar |
| | `Ctrl+Alt+Espaço` | Abre a busca (pode trocar) |
| | `Win+F3` | Abre o Mission Control (pode trocar) |
| | `Ctrl+Alt+B` | Mostra ou esconde a barra do Windows |
| Busca | `↑` `↓` | Escolhe um resultado |
| | `Enter` | Abre o escolhido |
| | `Ctrl+Enter` | Mostra o arquivo na pasta |
| | `Menu` | Mostra mais opções |
| | `Esc` | Limpa o texto ou fecha |
| Menu iniciar | Setas | Escolhe um programa |
| | `Enter` | Abre o escolhido |
| | `Tab` | Troca entre fixados e todos |
| | `Esc` | Volta ou fecha |
| Mission Control | Setas ou `Tab` | Escolhe uma janela |
| | `Enter` ou `Espaço` | Vai para a janela |
| | Botão do meio | Fecha a janela |
| | `Esc` | Volta sem escolher |
| Ajustes | `Ctrl+F` | Procura uma opção |

Para trocar um atalho, clique nele em **Ajustes > Atalhos** e aperte as teclas. `Backspace` deixa sem atalho.

## Levar para outro computador

Em **Ajustes > Geral**, salve os ajustes em um arquivo `.macbar` e importe no outro computador. Vão junto a dock, o iniciar, as pastas, os ícones trocados e o idioma. As buscas recentes ficam de fora. Programas que não existem no outro computador são deixados de lado.

Antes de trocar, o MacBar guarda os ajustes atuais em `%USERPROFILE%\.macbar\antes-de-importar`.

## Privacidade

- As configurações ficam só no seu computador, em `%USERPROFILE%\.macbar`.
- O MacBar observa a tecla `Windows` para abrir o iniciar. Nada do que se digita é guardado.
- O medidor da ilha lê só a força do som, e o aviso de microfone lê o mesmo registro que o Windows mostra em Privacidade. Nada é gravado nem ouvido.
- O app acessa o GitHub para saber se há versão nova e para baixar a atualização e o pack de ícones. Os downloads só começam quando você pede.

## Problemas comuns

| O que acontece | O que fazer |
|---|---|
| A barra do Windows ficou escondida depois de fechar o MacBar | Rode `MacBar.exe --restore` na pasta do app |
| O Windows avisa que o editor é desconhecido | O instalador não tem assinatura digital. Baixe só da [página de versões](https://github.com/andrigooliveira/MacBar/releases) |
| A busca ou o Mission Control não abre pelo atalho | Outro programa pode estar usando as mesmas teclas. Troque em **Ajustes > Atalhos** |
| Um programa ficou com o ícone errado | Botão direito nele, **Trocar Ícone…** |
| As janelas fazem duas animações | Desligue o mod MacOS Minimize Animation do Windhawk ou o **Efeito gênio** |
| Os ajustes voltaram ao padrão | Se o arquivo estava estragado, a cópia dele fica em `.macbar\settings.json.invalido` |

Para remover, use **Aplicativos instalados** do Windows ou o `Desinstalar.exe`. Seus ajustes ficam, a não ser que você marque a opção de apagá-los; nesse caso eles vão para a Lixeira.
