# Manutenção

## Preparar

- Windows 10 (2004) ou mais novo, 64 bits
- SDK do .NET 11
- Para publicar: Git e [GitHub CLI](https://cli.github.com) com a conta conectada

```powershell
git clone https://github.com/andrigooliveira/MacBar.git
```

## Compilar

Na pasta do projeto:

```powershell
dotnet build MacBar.csproj -c Release
```

O programa sai em `bin\Release\MacBar.exe`. Se a compilação reclamar de arquivo em uso, é porque o MacBar aberto é o dessa pasta. Feche com:

```powershell
.\bin\Release\MacBar.exe --quit
```

## Argumentos

| Argumento | O que faz |
|---|---|
| `--quit` | Fecha o MacBar aberto e devolve a barra do Windows |
| `--restore` | Só devolve a barra do Windows |
| `--update` | Atualiza sem abrir o app. Código 0: atualizou; 1: já estava em dia; 2: falhou |
| `--settings` | Abre já com os Ajustes; funciona também depois de `--dock-only` e `--bar-only` |
| `--welcome` | Abre já com as boas-vindas |
| `--dock-only` | Só a dock, sem mexer na barra do Windows |
| `--bar-only` | Só a barra superior, sem mexer na barra do Windows |
| `--watchdog`, `--updated` | Uso interno |

## Testar sem mexer nos seus ajustes

Aponte `MACBAR_HOME` para uma pasta de teste e abra só uma peça:

```powershell
$env:MACBAR_HOME = "$env:TEMP\macbar-teste"; .\bin\Release\MacBar.exe --dock-only
```

O `--quit` não alcança esse modo: feche pelo Gerenciador de Tarefas. A variável vale até você fechar o terminal.

O instalador tem as suas variáveis: `MACBAR_SETUP_TESTE` leva tudo para uma pasta de testes, sem tocar no MacBar instalado, e `MACBAR_SETUP_TEMA` (`claro` ou outro valor para escuro) força o tema.

Não há testes automáticos. Antes de publicar, confira:

- [ ] Abrir, fechar e ver a barra do Windows voltar
- [ ] Encerrar pelo Gerenciador de Tarefas e ver a barra voltar também
- [ ] Tema claro e escuro
- [ ] Com e sem Liquid Glass
- [ ] Dock, prévias, pastas, busca, iniciar e Mission Control
- [ ] Ilha com música tocando e parada
- [ ] Um programa em tela cheia
- [ ] Segundo monitor, se a mudança mexe em posição
- [ ] Outra língua, se há texto novo

## Mudanças comuns

**Novo ajuste**

1. Crie a propriedade no arquivo `Settings*.cs` da área, no mesmo formato das outras. O valor inicial é o padrão.
2. Ponha a linha na seção certa de `SettingsWindow.xaml`.
3. Aplique o valor onde ele faz efeito, ouvindo `Settings.Changed`.
4. Traduza o texto.

**Novo texto ou tradução**

Escreva em português no código, com `Tr("…")`; no XAML, o texto simples já é traduzido. Depois acrescente uma linha em `idiomas/textos.txt`, com as línguas separadas por ` | ` nesta ordem:

```
Português | English | Español | Français | 简体中文 | 日本語 | Русский
```

A coluna do português precisa ser igual ao texto do código. `{0}` e `{1}` são trocados por nomes ou números e devem aparecer em todas as línguas. Sem tradução, o texto sai em português.

**Novo ícone da interface**

Desenhe em vetor, em uma grade de 24 x 24, e acrescente em `Icons.cs`. O formato de cada camada está no começo do arquivo.

**Programa que não é reconhecido**

Se o ícone existe no pack, acrescente o nome do executável em `KnownIcons.cs`. Se não existe, ponha o PNG em `icones/`, o SVG em `icones/svg/` e o nome em `icones/categorias.txt`. O pack é baixado de uma versão própria do GitHub, chamada `icones`: os zips de lá precisam ser trocados à parte, porque o `publicar.ps1` não mexe neles.

**Efeito de vidro**

`Glass.ps` é o `Glass.hlsl` compilado. Ao mudar o segundo, compile de novo o primeiro.

## Publicar uma versão

O número segue três partes: a primeira para mudanças grandes, a do meio para novidades e a última para correções.

1. Confira a lista de testes acima.
2. Acrescente a versão no topo do [CHANGELOG.md](../CHANGELOG.md).
3. Rode `git status`. O script leva junto **tudo o que estiver modificado**, mas arquivo novo só entra depois de um `git add`.
4. Publique, com as notas em português e inglês:

```powershell
.\publicar.ps1 1.2.3 "O que mudou" "What changed"
```

O script muda a versão no projeto, compila, monta o zip e o instalador, faz o commit e a tag, envia ao GitHub e cria a página da versão com três arquivos:

| Arquivo | Uso |
|---|---|
| `MacBar-Instalador.exe` | Para quem instala pela primeira vez |
| `MacBar.zip` | Para quem não quer instalador e para as atualizações |
| `versao.json` | Versão, notas e SHA-256. É por ele que o app descobre a novidade |

Quem já usa o MacBar vê uma seta azul na barra. Por isso, publique só o que já pode chegar a todo mundo: o aviso aparece para quem está em qualquer versão anterior.

Se o script parar no meio, veja em que passo foi. Antes do commit, basta corrigir e rodar de novo. Depois da tag, ele recusa o mesmo número: termine à mão o envio ou a página da versão, ou use o número seguinte.
