# Relatório de Code Review — aplicação completa

**Data:** 2026-09-16  
**Arquivos analisados:** `src/MarkdownViewer.cs`, `src/Properties/AssemblyInfo.cs`, `scripts/build.ps1`, documentação e configuração do repositório  
**Revisor:** Codex

---

## Resumo executivo

| Nível | Quantidade |
|---|---:|
| 🔴 Bloqueante | 2 |
| 🟡 Importante | 3 |
| 🟢 Sugestão | 2 |

**Resultado:** REPROVADO

O projeto compila com o compilador documentado, mas há risco de perda de texto editado e o preview aceita destinos controlados pelo Markdown dentro de um `WebBrowser` legado sem política de navegação. Não foram encontrados testes automatizados.

## 🔴 Bloqueantes

### [B1] Alternar modo ou tema descarta alterações não salvas

- **Arquivo:** `src/MarkdownViewer.cs`, linhas 81–100
- **Evidência:** ao sair do modo código, `codeMode` é alterado e `RenderCurrent()` renderiza `currentMarkdown`, mas o conteúdo atual de `markdown-editor` só é copiado nas linhas 191 e 202 (Salvar/Exportar). A troca de tema é ainda mais destrutiva: chama `LoadFile(currentFile)` e relê o arquivo do disco.
- **Impacto:** texto digitado pode desaparecer sem aviso ao alternar para preview ou mudar o tema. Abrir outro arquivo, recarregar e fechar a janela também não possuem controle de estado sujo.
- **Correção:** criar um único método `CaptureEditorText()` chamado antes de qualquer rerenderização; manter uma flag `isDirty`; pedir confirmação antes de recarregar, abrir outro arquivo ou fechar; não chamar `LoadFile` para mudar tema.

### [B2] URLs não confiáveis são inseridas no navegador sem validação

- **Arquivo:** `src/MarkdownViewer.cs`, linhas 137–140 e 521–525
- **Evidência:** links e imagens são convertidos diretamente em `href`/`src`; não existe handler de `Navigating`, lista de esquemas permitidos ou bloqueio de conteúdo remoto. O escape HTML protege a estrutura do atributo, mas não torna seguro um esquema como `javascript:` nem impede imagens HTTP/UNC de serem carregadas.
- **Impacto:** um Markdown não confiável pode oferecer link com script executável no contexto do controle e pode disparar requisições externas ao abrir o preview, expondo endereço IP e potencialmente credenciais de rede em destinos UNC. Referências: CWE-79 e CWE-939.
- **Correção:** analisar URLs com `Uri.TryCreate`; permitir somente destinos explicitamente necessários (`http`/`https` abertos fora do controle e caminhos locais relativos seguros); rejeitar `javascript:`, `data:`, `vbscript:`, UNC e outros esquemas; cancelar navegação não iniciada internamente via evento `Navigating`; exigir consentimento ou bloquear imagens remotas por padrão.

## 🟡 Importantes

### [I1] Falhas de leitura e gravação encerram a aplicação e podem deixar estado incoerente

- **Arquivo:** `src/MarkdownViewer.cs`, linhas 163–174 e 186–193
- **Evidência:** `File.ReadAllText` e `File.WriteAllText` não tratam `IOException`, `UnauthorizedAccessException` ou mudanças concorrentes. Em `LoadFile`, `currentFile` e os controles são atualizados antes da leitura terminar.
- **Impacto:** arquivo bloqueado, removido, muito grande ou sem permissão pode derrubar o processo; uma leitura que falha deixa a interface apontando para um arquivo que não foi carregado corretamente.
- **Correção:** ler primeiro para variável local dentro de `try/catch`, atualizar estado apenas após sucesso e apresentar mensagem acionável. Para salvar, usar gravação temporária e substituição atômica quando possível.

### [I2] Realce por substituições sucessivas pode corromper o próprio HTML gerado

- **Arquivo:** `src/MarkdownViewer.cs`, linhas 427–433
- **Evidência:** a primeira regex insere elementos `<span>`; as regex seguintes operam também sobre esse markup recém-criado. Comentários, números e palavras-chave podem ser reconhecidos dentro de uma string já envolvida ou dentro dos próprios elementos.
- **Impacto:** trechos válidos, como uma string contendo `http://host/1`, podem produzir spans cruzados ou marcação visual incorreta.
- **Correção:** tokenizar o código antes de gerar HTML, escapando e envolvendo cada token uma única vez; no mínimo, usar placeholders imutáveis e restaurá-los ao final.

### [I3] Parser, edição e regras de segurança não têm testes automatizados

- **Arquivo:** repositório (não há projeto ou arquivos de teste)
- **Evidência:** não existem testes para `Markdown.ToHtml`, preservação de edição, URLs, tabelas, blocos de código ou falhas de I/O.
- **Impacto:** regressões de dados e de segurança podem chegar à versão distribuída sem detecção.
- **Correção:** extrair o parser para biblioteca testável e adicionar casos unitários para encoding/XSS, esquemas de URL, tabelas, cercas não fechadas, destaque e transições de estado do editor. Executar os testes no CI.

## 🟢 Sugestões

- **[S1]** `src/MarkdownViewer.cs`, linhas 25–242 — `ViewerForm` concentra layout, estado, I/O, renderização e impressão; separar serviço de documento/renderização reduz acoplamento e facilita testes.
- **[S2]** `src/MarkdownViewer.cs`, linhas 244–534 — o parser baseado em regex tem suporte propositalmente parcial, mas deveria documentar e testar limites de escapes, URLs com parênteses e pipes escapados em tabelas; alternativamente, avaliar uma biblioteca Markdown madura compatível com o alvo.

## Checklist de segurança aplicável

- [x] Texto comum e blocos de código recebem escape HTML antes da inserção.
- [ ] URLs de links e imagens são validadas por esquema e destino.
- [ ] Navegação do `WebBrowser` é negada por padrão.
- [ ] Conteúdo remoto/UNC é bloqueado ou depende de consentimento.
- [x] Não foram encontradas credenciais hardcoded.
- [x] Não foram encontradas chamadas a `eval`, shell ou execução de comandos a partir do Markdown.

## Validações executadas

- Compilação de `src/MarkdownViewer.cs` e `src/Properties/AssemblyInfo.cs` como biblioteca com o `csc.exe` do .NET Framework: **sucesso (exit code 0)**.
- Busca estática por pontos de entrada de HTML, navegação, I/O e substituições regex.
- Estado Git conferido antes da geração deste relatório: branch `main`, sem alterações.

## Limitações da revisão

- Não houve teste interativo do executável nem acionamento de links potencialmente maliciosos.
- Não houve monitoramento de tráfego para confirmar requisições de imagens HTTP/UNC.
- Não houve teste em diferentes versões/configurações do motor IE usado pelo controle `WebBrowser`.

## Próximos passos

1. Corrigir B1 e B2 antes de distribuir o executável para abrir arquivos de terceiros.
2. Adicionar testes de regressão para os dois bloqueantes.
3. Tratar I/O e substituir o pipeline de realce por tokenização segura.
4. Reexecutar build e testes interativos em Windows após as correções.
