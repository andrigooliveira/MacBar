# Design

## Princípios

1. **Fiel ao macOS, à vontade no Windows.** A forma e o movimento vêm do macOS; bandeja, janelas e atalhos seguem o que quem usa Windows já conhece.
2. **Sair da frente.** A dock e a barra somem em jogos e vídeos em tela cheia e podem se recolher.
3. **Mudou, valeu.** Nenhum ajuste tem botão de salvar.
4. **Sempre tem volta.** A barra do Windows e o menu Iniciar originais voltam a qualquer momento.
5. **Leve.** Parado, o app quase não usa o processador. Um efeito que pese nisso precisa ser opcional.

## Cores

Ficam em `Theme.cs`, cada uma com um valor para o tema escuro e outro para o claro. Nas telas, use sempre pelo nome, com `DynamicResource`, para a troca de tema valer na hora.

| Nome | Uso | Escuro | Claro |
|---|---|---|---|
| `Fg` | Texto e símbolos | `#FFFFFF` | `#1D1D1F` |
| `Dim` | Texto secundário | branco 63% | `#1D1D1F` 56% |
| `Accent` | Escolhido, ligado, ação principal | `#0A84FF` | `#0A84FF` |
| `FlyoutBrush` | Fundo dos painéis | `#252527` 97% | `#EBEBEE` 98% |
| `CardBrush` | Cartões dentro dos painéis | branco 9% | branco 72% |
| `HoverBrush` | Mouse em cima | branco 16% | preto 8% |
| `LineBrush` | Divisórias | branco 19% | preto 13% |
| `IslandBrush` | Fundo da ilha | `#000000` | `#E1E1E6` |
| `IslandOrange` | Aviso na ilha | `#FF9F0A` | `#A84800` |
| `IslandRed` | Alerta na ilha | `#FF453A` | `#C9000F` |
| `IslandGreen` | Tudo certo na ilha | `#30D158` | `#1D7A36` |

No tema claro, as cores de aviso da ilha são mais escuras para o texto continuar legível.

## Peças

Antes de desenhar algo novo, procure aqui.

| Peça | Onde | Uso |
|---|---|---|
| `Kit` | `Kit.cs` | Peças dos painéis que caem da barra: cabeçalho, texto, divisória, rolagem, botão. Largura padrão de 288 |
| `Flyout` | `Flyout.cs` | O painel em si: abre embaixo da barra e fecha ao clicar fora |
| `Toggle` | `ControlPanel.cs` | Círculo que liga e desliga, com nome e estado ao lado |
| `VolumeSlider` | `SoundPanel.cs` | Cápsula de volume, com uma versão fina para listas |
| `IslandFace` | `IslandFace.cs` | Um conteúdo da ilha: ícone, texto e algo à direita |
| `KeyCaps` | `KeyCaps.cs` | Um atalho desenhado como teclas |
| `Switch`, `Segment`, `Field`, `ListRow`, `CapsuleButton`, `PlainButton` | `Theme.xaml` | Controles dos Ajustes e das janelas |
| `Ui.Add` | `Ui.cs` | Itens de menu, sempre com ícone |

## Ícones

- **Sempre em vetor.** Os da interface ficam em `Icons.cs`, em uma grade de 24 x 24, coloridos no estilo das Configurações do Windows 11.
- **Programas** usam o [pack](../icones/README.md): quadrado de cantos arredondados, com original em SVG de 512 px.
- **Logo** em `assets/`: `logo.svg`, `logo-pequeno.svg` para tamanhos pequenos, `logo-mono.svg` em uma cor e `logo.ico` para o Windows.

## Movimento

- O movimento explica de onde algo veio: a janela sai do ícone, e os vizinhos abrem espaço para o que é arrastado.
- O efeito gênio tem quatro velocidades: Suave (500 ms), Normal (300 ms), Rápida (200 ms) e Relâmpago (120 ms), ou uma duração para cada movimento.

## Liquid Glass

É opcional e a pessoa escolhe em quais partes ele aparece. Onde há vidro, a opacidade e o desfoque comuns não valem, e o contorno normal quase some, porque o vidro já tem borda própria.

## Textos

- Português do Brasil, direto, falando com "você".
- O nome da opção diz o que acontece: "Ícone pula ao abrir", não "Animação de lançamento".
- Erros dizem o que houve e o que fazer.
- Todo texto novo entra nas sete línguas. Confira se cabe: russo e francês costumam ser os mais longos.
