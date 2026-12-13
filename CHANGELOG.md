# Changelog

Todas as alteracoes relevantes deste projeto serao documentadas neste arquivo.

## [1.2] - 2026-12-13

### Adicionado

- Links relativos para arquivos Markdown e de texto abrem em novas abas, mantendo o documento de origem aberto.
- Cada aba tem um botão × para fechar apenas aquela aba, com confirmação quando há alterações pendentes. O atalho `Ctrl+W` fecha a aba atual.
- O modo código ganhou uma barra de edição com ícones para título, negrito, itálico, lista, link e código.
- O menu Modelos insere estruturas prontas para documento, ata de reunião, checklist, tabela e bloco de código.
- A prévia exibe o estado dos itens de checklist.
- Os arquivos `examples/teste-abas.md` e `examples/documento-referenciado.md` demonstram a abertura por link.

### Alterado

- A barra principal passou a usar ícones com dicas que identificam cada ação.
- A exportação para PDF usa cabeçalho vazio e mostra apenas o número da página no rodapé. O estilo de impressão preserva as cores do realce de sintaxe.

### Testes

- A suíte verifica a abertura de referências, o fechamento individual de abas e o fluxo de edição, salvamento e prévia de um modelo de tabela.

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
