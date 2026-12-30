# Histórico

O que mudou em cada versão publicada. Os arquivos estão na [página de versões](https://github.com/andrigooliveira/MacBar/releases).

## 1.22.0 (30/12/2026)

- Ajustes: seção Módulos, com os outros apps Mac que trabalham junto com o MacBar. Por ela você abre ou baixa o [MacFiles](https://github.com/andrigooliveira/MacFiles) e o [MacTask](https://github.com/andrigooliveira/MacTask) e escolhe se eles entram no lugar do Explorador e do Gerenciador de Tarefas. A opção do MacTask saiu de Geral.
- O menu da barra leva direto aos Módulos.

## 1.21.0 (29/12/2026)

- Ajustes > Geral: opção para abrir o [MacTask](https://github.com/andrigooliveira/MacTask) no lugar do Gerenciador de Tarefas, nos menus da barra e da dock. Sem o MacTask instalado, a linha mostra por onde baixar.

## 1.20.1 (26/12/2026)

- Dock: o desfoque agora segue a mesma curva do contorno, em qualquer arredondamento. Antes sobrava uma segunda linha por dentro, com o canto diferente.

## 1.20.0 (26/12/2026)

- Pastas da dock: os programas usam os mesmos ícones da dock, e o botão direito neles troca o ícone.
- Pastas novas abrem em ordem alfabética, que no leque se lê de cima para baixo. As que já estão na dock mantêm a ordem escolhida.
- Pack de ícones: 34 genéricos, como Jogos, Livros e Trabalho, para pastas e programas sem ícone. Para receber, use Baixar ícones novos na janela de ícones.
- "Abrir no Explorador" virou "Abrir pasta".

## 1.19.1 (25/12/2026)

- Com o MacFiles no lugar do Explorer, a dock mostra o ícone dele. Se você escolheu um ícone para o Explorador, a sua escolha continua valendo.

## 1.19.0 (25/12/2026)

- Bandeja: arraste os ícones para mudar a ordem. À direita da seta, eles ficam sempre à vista, mesmo com a bandeja recolhida.
- Pack de ícones: LanDrop, MacBar, MacFiles e MacSnap.
- As janelas do MacFiles aparecem com o nome dele na barra e na dock, e não como Windows Explorer.

## 1.18.0 (25/12/2026)

- Ajustes: seção Atalhos, com todas as teclas de cada tela, e entrada para ela no menu da barra.
- Os atalhos com teclas de acento mostram o símbolo da tecla, e não o nome dela em inglês.
- Documentação do projeto na pasta `docs`.
- Com o MacFiles no lugar do Explorer, as janelas dele ficam no ícone do Explorador de Arquivos, as pastas abrem nele e o "Manter no Dock" dele fixa pastas e programas.

## 1.17.0 (24/12/2026)

### Ilha

- O nome da música usa o espaço todo e encurta quando os controles aparecem.
- Clicar nela abre o programa que está tocando.
- Avisos de volume, bateria, carregador e fones, e o programa que usa o microfone.
- Timer e pomodoro: busque `timer 10 min` ou `pomodoro`.
- Tempo da música no painel, com barra para avançar.
- Fica clara no tema claro.

### Dock

- Pastas que abrem em leque ou grade.
- Número de mensagens não lidas nos ícones.
- Dock também nos outros monitores (em Ajustes > Uso da dock).

### Mission Control

- `Win+F3` mostra todas as janelas lado a lado, cada uma no seu monitor. O atalho pode ser trocado.

### Ajustes

- Lista lateral e pesquisa de opções (`Ctrl+F`).
- Salve tudo em um arquivo e importe em outro computador.
- Tela de boas-vindas na primeira abertura.
- O desinstalador tem a opção de apagar os arquivos de configuração.

## 1.16.1 (24/12/2026)

O painel da música agora abre só de passar o mouse na ilha.

- Pare o mouse na ilha para abrir. Ao sair da ilha e do painel, ele fecha sozinho.
- Clique no nome da música para manter o painel aberto.
- Com o painel aberto, o nome, a capa e o ícone do player acompanham a troca de música.
- Para desligar, vá em Ajustes > Barra > Tocando agora > Abrir o painel ao passar o mouse.

## 1.16.0 (24/12/2026)

A música que está tocando agora fica em uma ilha no centro da barra.

- Mostra o ícone do player, o nome da música e barrinhas que acompanham o som.
- Passe o mouse para voltar, pausar ou avançar. Clique no nome para abrir o painel com a capa.
- A ilha fica sempre no centro. Se a barra encher, o nome encurta; sem espaço, ela some até caber de novo.
- Em Ajustes > Barra > Tocando agora, escolha quantas letras do nome aparecem. Isso substitui a largura do título.

## 1.15.0 (24/12/2026)

O MacBar agora fala 7 idiomas: português, inglês, espanhol, francês, chinês simplificado, japonês e russo.

- Ele começa na língua do seu Windows. Para trocar, vá em Ajustes > Geral > Idioma.
- O instalador e o desinstalador têm as bandeirinhas na primeira tela.
- Datas, calendário e números seguem a língua escolhida.

## 1.14.1 (24/12/2026)

- Atualização de teste do botão de atualizar nos Ajustes. Nada muda no app.

## 1.14.0 (24/12/2026)

- Em Ajustes > Geral, o botão que procura atualizações agora também baixa e instala, com o progresso ali mesmo.

## 1.13.0 (24/12/2026)

MacBar bem mais leve:

- A memória em uso cai de uns 300 MB para perto de 50 a 80 MB.
- A animação gênio ganhou um desenhador próprio e não precisa mais da placa de vídeo, que agora só é ligada com o Liquid Glass.
- Parado, gasta uma fração do processador que gastava.
- Menus e painéis devolvem a memória depois de fechados.

Segurança:

- Um ícone SVG não consegue mais puxar arquivos do computador nem endereços da internet.
- Programas do Windows abrem sempre pelo caminho completo.
- O instalador do .NET fica travado entre a conferência da assinatura e a abertura.

## 1.12.1 (24/12/2026)

- **Corrigido:** o MacBar fechava com o erro 0xe0434352. O efeito gênio não devolvia a memória de vídeo das janelas, que ia acumulando com o uso.
- Se o PC ficar sem memória, a animação descansa por 30 segundos em vez de derrubar o app.

## 1.12.0 (24/12/2026)

- **Iniciar:** ao arrastar um app fixado, ele segue o mouse e os vizinhos deslizam para abrir espaço, como na dock. Fixar e desafixar também têm animação.

## 1.11.0 (24/12/2026)

- **Ícones dos programas:** janela nova para escolher o ícone de cada um: do pack, o original ou uma imagem sua. Fica em Ajustes > Visual da dock e no botão direito, em Trocar Ícone. A escolha vale na dock, no iniciar e na busca.
- **Reconhecimento melhor:** os programas são reconhecidos mesmo com versão, acento ou nome diferente, e do mesmo jeito em todo lugar.
- **Baixar ícones novos** sem sair do app. Os que você já tem não mudam.
- **Botão direito na pesquisa** do iniciar e na busca: abrir, abrir como administrador, fixar no iniciar e abrir local do arquivo.

## 1.10.0 (24/12/2026)

- Pack de ícones com 1.874 programas, em 19 categorias novas, também em SVG. Baixe de novo o pack para receber os novos.
- A dock reconhece mais programas pelo nome do executável e ignora a versão no nome, como em Blender 4.5.

## 1.9.0 (24/12/2026)

- Instalador novo, com visual do macOS: escolha a pasta, o atalho na área de trabalho e se o MacBar abre com o Windows. Se faltar o .NET 11, ele baixa da Microsoft.
- Desinstalador na pasta do MacBar, que também aparece em Aplicativos instalados do Windows.

## 1.8.0 (24/12/2026)

- Menu iniciar bem mais personalizável: modelos prontos, altura, ícones, espaço, nomes, cor, opacidade, cantos e animação
- Todos os aplicativos em grade, por letra ou em lista
- Escolha a posição, a página inicial, quantos arquivos recentes e os botões do rodapé
- Amostra ao lado dos ajustes, que muda na hora

## 1.7.0 (24/12/2026)

- Menu iniciar próprio no lugar do menu do Windows: abre pela tecla Windows, por Ctrl+Esc e pelo botão da dock
- Programas fixados que você reordena arrastando, todos os programas, arquivos recentes, busca, conta e energia
- Posição, tamanho e colunas em Ajustes > Iniciar, onde também dá para voltar ao menu do Windows

## 1.6.0 (24/12/2026)

- Liquid Glass: escolha onde ele aparece (dock, barra do topo, painéis, busca, menus e prévias) em Ajustes > Geral

## 1.5.0 (24/12/2026)

- Novo estilo Liquid Glass para a dock, a barra, os painéis e os menus: ligue em Ajustes > Geral
- Ajustes do vidro: cor, desfoque, refração, largura da borda e separação de cores
- Efeito portado do liquid-dom, de Andras Prifer (licença MIT)

## 1.4.0 (24/12/2026)

- Clicar na dock em um app minimizado sempre traz a janela para a frente
- Personalização da barra do topo: modelos prontos, altura, tamanho, espaços, cores, opacidade, desfoque, itens e formato do relógio
- Botão direito na barra abre os ajustes dela

## 1.3.0 (24/12/2026)

- O efeito gênio não pisca mais antes de começar
- Animações mais rápidas
- Velocidade ajustável em Ajustes > Uso da dock: Suave, Normal, Rápida ou Relâmpago, ou uma duração para cada movimento

## 1.2.0 (24/12/2026)

- Efeito gênio do macOS ao abrir, minimizar, restaurar e fechar janelas: Ajustes, aba Uso da dock.
- Trocar Ícone aceita SVG.
- Corrigido: ao desligar Recolher a barra, ela ficava por cima das janelas.

## 1.1.0 (24/12/2026)

- Ícone próprio para cada app: botão direito nele na dock, Trocar Ícone.
- Recolher a barra do topo, para proteger telas OLED: Ajustes, aba Barra.

## 1.0.4 (24/12/2026)

O atualizador não fica mais sem resposta quando o GitHub limita as consultas.

## 1.0.3 (23/12/2026)

O menu do botão direito agora abre em todos os ícones da bandeja, e os ícones que sumiam voltam a aparecer.

## 1.0.2 (23/12/2026)

As janelas agora saem do ícone na dock ao abrir e voltam para ele ao minimizar (com o mod MacOS Minimize Animation, do Windhawk).

## 1.0.1 (23/12/2026)

O botão Limpar tudo da Central de Notificações voltou a funcionar.

## 1.0.0 (23/12/2026)

Primeira versão: dock, barra superior, busca, painéis de som, Wi-Fi e Bluetooth, notificações e atualizacao pelo próprio app.
