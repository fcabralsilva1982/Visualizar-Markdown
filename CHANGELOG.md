# Changelog

Todas as alteracoes relevantes deste projeto serao documentadas neste arquivo.

## [1.1] - 2026-09-16

### Corrigido

- Preservacao das edicoes ao alternar tema e modo de visualizacao.
- Confirmacao antes de descartar alteracoes ao recarregar, abrir outro arquivo ou fechar.
- Tratamento de erros de leitura e gravacao com salvamento por arquivo temporario.
- Realce de sintaxe sem reprocessar o HTML gerado.

### Seguranca

- Validacao dos destinos de links e imagens renderizados pelo Markdown.
- Bloqueio de `javascript:`, `data:`, `vbscript:`, caminhos UNC e imagens remotas.
- Navegacao do preview negada por padrao; links permitidos abrem no aplicativo externo.

### Testes

- Suite de regressao para escape HTML, URLs, imagens, realce e tabelas.

## [1.0] - 2026-09-16

### Adicionado

- Visualizador desktop de Markdown para Windows em WinForms.
- Preview com layout de pagina estilo Word.
- Tema claro e escuro.
- Modo codigo editavel com salvamento do arquivo `.md`.
- Realce de sintaxe para HTML, XML, SQL, PHP, JavaScript, JSON, CSS, C#, PowerShell e variaveis de ambiente.
- Exportacao para PDF pela janela de impressao do Windows.
- Icone proprio do aplicativo.
- Script de build PowerShell.
- Documentacao para publicacao no GitHub.
