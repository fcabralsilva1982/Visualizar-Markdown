# Arquitetura

## Visao geral

O Visualizar Markdown e um aplicativo WinForms. A classe `ViewerForm` (`src/MarkdownViewer.cs`) gerencia apenas layout/eventos e o controle `WebBrowser`; o estado e a persistencia ficam no servico `DocumentStore` (`src/MarkdownDocument.cs`); a classe `Markdown` transforma texto Markdown em HTML. Essa separacao (S1) permite testar documento e parser sem criar janela.

## Decisoes tecnicas

### WinForms e .NET Framework

O projeto usa WinForms para gerar um executavel simples e compativel com Windows sem exigir runtime moderno, Node.js ou instalador.

### Renderizacao via WebBrowser

O preview e exibido no controle `WebBrowser`. Como esse controle usa um motor antigo do Windows, o HTML/CSS gerado evita recursos modernos que podem falhar em algumas maquinas.

A navegacao e negada por padrao. Links web e de e-mail permitidos sao enviados ao aplicativo padrao do Windows; esquemas ativos, caminhos de rede e imagens remotas sao bloqueados. Imagens relativas locais podem ser exibidas.

### Parser Markdown interno

O parser cobre os elementos principais usados em documentacao operacional:

- Titulos.
- Paragrafos.
- Listas ordenadas e nao ordenadas.
- Blocos de citacao.
- Tabelas simples.
- Imagens e links.
- Codigo inline.
- Blocos de codigo com linguagem.

Ele nao pretende substituir parsers completos como Markdig. A escolha reduz dependencias e simplifica distribuicao. Markdig foi avaliado como alternativa madura e dispensado por exigir dependencia externa e runtime adicional para o escopo atual.

### Limites do parser (S2)

- Escapes inline (`\*`, `\_`, `\\`, `` \` ``): nao expandidos (exceto `\|` em tabelas); a marcacao de enfase ainda pode aplicar dentro das barras. Coberto por teste em `tests/MarkdownTests.cs`.
- URLs com parenteses balanceados (`[doc](https://host/a_(b))`): o padrao `[^)]+` encerra no primeiro `)`; o link ainda e gerado com validacao de esquema, sem XSS, mas o destino pode sair truncado. Uso com parenteses exige URL codificada (`%28`/`%29`).
- Pipes escapados em tabelas (`a \| b`): suportados via placeholder em `SplitTable`; a celula renderiza `a | b` sem quebrar colunas. Coberto por teste.
- Listas aninhadas complexas, HTML misturado e extensoes de GitHub: renderizacao parcial intencional.

### Exportacao PDF

A exportacao usa a janela de impressao do Windows. Para gerar PDF, selecione `Microsoft Print to PDF`.

## Limitacoes conhecidas

- Markdown avancado, como listas aninhadas complexas, HTML misturado e extensoes especificas de GitHub, pode renderizar parcialmente.
- O realce de sintaxe e simples e baseado em expressoes regulares.
- A exportacao PDF depende das impressoras configuradas no Windows.
- Imagens remotas nao sao carregadas; esse bloqueio e intencional para evitar requisicoes automaticas ao abrir documentos de terceiros.
