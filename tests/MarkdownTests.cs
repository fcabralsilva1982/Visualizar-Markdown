using System;
using DM8MarkdownViewer;

public static class MarkdownTests
{
    private static int failures;

    [STAThread]
    public static int Main()
    {
        AssertContains(Markdown.ToHtml("<script>alert(1)</script>"), "&lt;script&gt;", "HTML bruto deve ser escapado");

        var unsafeLink = Markdown.ToHtml("[abrir](javascript:alert)");
        AssertContains(unsafeLink, "Link bloqueado", "Link javascript deve ser bloqueado");
        AssertDoesNotContain(unsafeLink, "href=\"javascript:", "Link javascript nao pode chegar ao href");

        var remoteImage = Markdown.ToHtml("![pixel](https://example.test/pixel.png)");
        AssertContains(remoteImage, "imagem externa bloqueada", "Imagem remota deve ser bloqueada");
        AssertDoesNotContain(remoteImage, "<img", "Imagem remota nao pode gerar requisicao automatica");

        AssertContains(Markdown.ToHtml("[site](https://example.test)"), "href=\"https://example.test\"", "Link HTTPS deve ser permitido");
        AssertContains(Markdown.ToHtml("![local](images/local.png)"), "<img alt=\"local\"", "Imagem relativa deve ser permitida");
        AssertContains(Markdown.ToHtml("![fora](../segredo.png)"), "imagem externa bloqueada", "Imagem fora da pasta deve ser bloqueada");

        var fence = new string('`', 3);
        var highlighted = Markdown.ToHtml(fence + "javascript\nconst url = \"http://example.test/1\";\n" + fence);
        AssertContains(highlighted, "<span class=\"tok-str\">&quot;http://example.test/1&quot;</span>", "URL em string deve permanecer um unico token");
        AssertDoesNotContain(highlighted, "tok-com\">//example", "URL em string nao pode virar comentario");

        var table = Markdown.ToHtml("| A | B |\n| --- | --- |\n| 1 | 2 |");
        AssertContains(table, "<table>", "Tabela simples deve ser renderizada");
        var checklist = Markdown.ToHtml("- [ ] Pendente\n- [x] Concluída");
        AssertContains(checklist, "disabled aria-label=\"Pendente\"", "Checklist deve mostrar a tarefa pendente");
        AssertContains(checklist, "disabled checked", "Checklist deve mostrar a tarefa concluída");

        // S2: limites documentados do parser interno.
        var escapedPipe = Markdown.ToHtml("| A | B |\n| --- | --- |\n| a \\| b | 2 |");
        AssertContains(escapedPipe, "a | b", "Pipe escapado deve permanecer na mesma celula");
        AssertDoesNotContain(escapedPipe, "a \\| b", "Pipe escapado nao deve vazar backslash");

        var parenUrl = Markdown.ToHtml("[doc](https://example.test/a_(b))");
        AssertDoesNotContain(parenUrl, "javascript:", "URL com parenteses nao pode virar esquema ativo");
        AssertContains(parenUrl, "<a href=", "URL com parenteses deve gerar link sem quebrar o parser");

        var escape = Markdown.ToHtml("\\*nao enfase\\*");
        AssertContains(escape, "<em>", "Escapes \\* nao sao expandidos: enfase ainda aplica (limite documentado)");

        // S1: servico de documento testavel sem UI.
        if (DocumentStore.ComputeIsDirty("a\r\nb", "a\nb")) { failures++; Console.Error.WriteLine("FALHOU: normalizacao de quebra de linha"); }
        if (!DocumentStore.ComputeIsDirty("editado", "original")) { failures++; Console.Error.WriteLine("FALHOU: edicao deve marcar dirty"); }
        if (DocumentStore.ComputeIsDirty("igual", "igual")) { failures++; Console.Error.WriteLine("FALHOU: conteudo igual nao deve marcar dirty"); }

        var tempFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mdtest-" + System.Guid.NewGuid().ToString("N") + ".md");
        try
        {
            DocumentStore.SaveAtomic(tempFile, "conteudo");
            var loaded = DocumentStore.LoadText(tempFile);
            if (loaded != "conteudo") { failures++; Console.Error.WriteLine("FALHOU: SaveAtomic/LoadText roundtrip"); }
        }
        finally
        {
            try { System.IO.File.Delete(tempFile); } catch { }
        }

        // Exportacao PDF: cabecalho vazio e rodape so com o numero a direita.
        if (ViewerForm.BuildPrintHeader() != "") { failures++; Console.Error.WriteLine("FALHOU: cabecalho de impressao deve ser vazio"); }
        AssertContains(ViewerForm.BuildPrintFooter(), "&p", "Rodape deve conter o numero da pagina");
        AssertDoesNotContain(ViewerForm.BuildPrintFooter(), "&u", "Rodape nao pode conter URL (about:blank)");
        AssertDoesNotContain(ViewerForm.BuildPrintFooter(), "&d", "Rodape nao pode conter data");
        AssertDoesNotContain(ViewerForm.BuildPrintFooter(), "&P", "Rodape nao pode usar formato Page X of Y");
        var printCss = ViewerForm.BuildPrintCss();
        AssertContains(printCss, "@page", "CSS de impressao deve definir @page");
        AssertContains(printCss, "@media print", "CSS de impressao deve ter bloco print");
        AssertContains(printCss, "margin:0 !important", "CSS print deve zerar margem do layout de tela");
        AssertContains(printCss, "padding:0 !important", "CSS print deve zerar padding de 96px da tela");
        AssertContains(printCss, "page-break-inside:avoid", "CSS print deve evitar quebrar pre/tabela no meio");
        AssertContains(printCss, ".tok-key", "CSS print deve preservar cor de destaque de palavra-chave");
        AssertContains(printCss, ".tok-str", "CSS print deve preservar cor de destaque de string");
        AssertContains(printCss, "print-color-adjust:exact", "CSS print deve pedir fidelidade de cor");
        AssertContains(printCss, ".quote-mark", "CSS print deve preservar marca de aspas simples");
        AssertContains(printCss, "blockquote{background:#e8e8e8", "CSS print deve manter cinza claro na citacao");

        // Marca de destaque em aspas simples.
        var quoted = Markdown.ToHtml("Use 'destaque' aqui.");
        AssertContains(quoted, "<span class=\"quote-mark\">destaque</span>", "Palavra entre aspas simples deve virar marca cinza");
        var quotedLink = Markdown.ToHtml("[ver 'guia'](https://example.test)");
        AssertContains(quotedLink, "href=\"https://example.test\"", "Aspas no texto do link nao podem quebrar o href");

        // Bloco cercado deve sair como <pre> (fundo cinza via CSS de tela e print).
        var fenced = Markdown.ToHtml(fence + "\ncodigo\n" + fence);
        AssertContains(fenced, "<pre>", "Bloco cercado deve renderizar <pre> com marcador cinza");

        TestLinkedTabs();
        TestEditingToolbar();

        Console.WriteLine(failures == 0 ? "Todos os testes passaram." : failures + " teste(s) falharam.");
        return failures == 0 ? 0 : 1;
    }

    private static void TestLinkedTabs()
    {
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "md-links-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            var source = System.IO.Path.Combine(folder, "inicio.md");
            System.IO.File.WriteAllText(source, "[Abrir](guia_um_dois%20final.md)");
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "guia_um_dois final.md"), "# Guia de teste\n\n[Dados](dados.txt)");
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "dados.txt"), "<dados> & texto");
            using (var form = new ViewerForm(source))
            {
                form.Show();
                var tabs = FindControl<System.Windows.Forms.TabControl>(form);
                var browser = FindControl<System.Windows.Forms.WebBrowser>(form);
                WaitForBrowser(browser);
                if (tabs == null) { failures++; Console.Error.WriteLine("FALHOU: a janela precisa ter abas para os arquivos vinculados"); return; }
                browser.Document.Links[0].InvokeMember("click");
                var timeout = DateTime.UtcNow.AddSeconds(5);
                while (tabs.TabCount == 1 && DateTime.UtcNow < timeout)
                {
                    System.Windows.Forms.Application.DoEvents();
                    System.Threading.Thread.Sleep(10);
                }
                if (tabs.TabCount != 2 || tabs.SelectedIndex != 1)
                {
                    failures++;
                    Console.Error.WriteLine("FALHOU: clique no vinculo deve abrir e selecionar outra aba " + tabs.TabCount + "/" + tabs.SelectedIndex);
                    return;
                }
                var preview = FindControl<System.Windows.Forms.WebBrowser>(tabs.SelectedTab);
                WaitForBrowser(preview);
                AssertContains(preview.Document.Body.InnerText, "Guia de teste", "A nova aba deve mostrar o arquivo vinculado");
                preview.Document.Links[0].InvokeMember("click");
                System.Windows.Forms.Application.DoEvents();
                if (tabs.TabCount != 3 || tabs.SelectedIndex != 2)
                {
                    failures++;
                    Console.Error.WriteLine("FALHOU: vinculo de outra aba deve abrir o arquivo de texto");
                    return;
                }
                var textPreview = FindControl<System.Windows.Forms.WebBrowser>(tabs.SelectedTab);
                WaitForBrowser(textPreview);
                AssertContains(textPreview.Document.Body.InnerText, "<dados> & texto", "Arquivo de texto deve ser exibido literalmente");
                AssertContains(browser.Document.Body.InnerText, "Abrir", "A aba original deve manter seu conteudo");
                var activeTab = tabs.SelectedTab;
                var linkedTab = tabs.TabPages[1];
                ClickTabClose(tabs, 1);
                if (tabs.TabCount != 2 || tabs.TabPages.Contains(linkedTab) || tabs.SelectedTab != activeTab)
                    throw new InvalidOperationException("O × deve fechar somente a aba clicada, mantendo a aba ativa.");
                ClickTabClose(tabs, tabs.SelectedIndex);
                if (tabs.TabCount != 1 || tabs.TabPages.Contains(activeTab))
                    throw new InvalidOperationException("O × deve permitir fechar também a aba ativa.");
            }
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    private static void ClickTabClose(System.Windows.Forms.TabControl tabs, int index)
    {
        var tab = tabs.GetTabRect(index);
        var x = tab.Right - 4 - (tabs.Font.Height + 2) / 2;
        var y = tab.Top + tab.Height / 2;
        var position = new IntPtr((y << 16) | x);
        SendMessage(tabs.Handle, 0x0201, new IntPtr(1), position);
        SendMessage(tabs.Handle, 0x0202, IntPtr.Zero, position);
    }

    private static void TestEditingToolbar()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "md-editor-" + Guid.NewGuid().ToString("N") + ".md");
        System.IO.File.WriteAllText(path, "Texto existente");
        try
        {
            using (var form = new ViewerForm(path))
            {
                form.Show();
                var browser = FindControl<System.Windows.Forms.WebBrowser>(form);
                var tools = FindControl<System.Windows.Forms.ToolStrip>(form);
                WaitForBrowser(browser);
                ClickButton(form, "Modo código");
                WaitForBrowser(browser, "markdown-editor");
                if (!tools.Visible) throw new InvalidOperationException("A barra de edição deve aparecer no modo código.");
                browser.Focus();
                var editor = browser.Document.GetElementById("markdown-editor");
                editor.Focus();
                var range = InvokeDom(browser.Document.DomDocument, "createRange");
                InvokeDom(range, "selectNodeContents", editor.DomElement);
                var selection = InvokeDom(browser.Document.Window.DomWindow, "getSelection");
                InvokeDom(selection, "removeAllRanges");
                InvokeDom(selection, "addRange", range);
                foreach (System.Windows.Forms.ToolStripItem item in tools.Items)
                {
                    if (item is System.Windows.Forms.ToolStripSeparator) continue;
                    if (item.Image == null || !String.IsNullOrEmpty(item.Text) || item.ToolTipText != item.AccessibleName)
                        throw new InvalidOperationException("O botão de edição deve ter ícone e dica: " + item.AccessibleName);
                    if (item.AccessibleName == "Negrito") item.PerformClick();
                    if (item.AccessibleName == "Modelos")
                    {
                        foreach (System.Windows.Forms.ToolStripItem template in ((System.Windows.Forms.ToolStripDropDownButton)item).DropDownItems)
                            if (template.Text == "Tabela") template.PerformClick();
                    }
                }
                ClickButton(form, "Salvar");
                var saved = DocumentStore.NormalizeLineEndings(System.IO.File.ReadAllText(path));
                AssertContains(saved, "**Texto existente**", "Negrito deve envolver o texto selecionado");
                AssertContains(saved, "| Item | Descrição |\n| --- | --- |", "O modelo deve preservar as linhas do Markdown ao salvar");
                ClickButton(form, "Modo preview");
                var timeout = DateTime.UtcNow.AddSeconds(5);
                while (browser.Document.GetElementsByTagName("table").Count == 0 && DateTime.UtcNow < timeout)
                {
                    System.Windows.Forms.Application.DoEvents();
                    System.Threading.Thread.Sleep(10);
                }
                AssertContains(browser.Document.Body.InnerHtml.ToLowerInvariant(), "<table", "O modelo de tabela deve renderizar no preview");
            }
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    private static object InvokeDom(object target, string member, params object[] arguments)
    {
        return target.GetType().InvokeMember(member, System.Reflection.BindingFlags.InvokeMethod, null, target, arguments);
    }

    private static void ClickButton(System.Windows.Forms.Control parent, string text)
    {
        var tab = FindControl<System.Windows.Forms.TabControl>(parent).SelectedTab;
        foreach (System.Windows.Forms.Control child in tab.Controls[0].Controls)
            foreach (System.Windows.Forms.Control control in child.Controls)
                if (control is System.Windows.Forms.Button && control.AccessibleName == text)
                {
                    var button = (System.Windows.Forms.Button)control;
                    if (button.Image == null || !String.IsNullOrEmpty(button.Text))
                        throw new InvalidOperationException("O botão da barra deve ter somente um ícone: " + text);
                    button.PerformClick();
                    return;
                }
        throw new InvalidOperationException("Botão não encontrado: " + text);
    }

    private static T FindControl<T>(System.Windows.Forms.Control parent) where T : System.Windows.Forms.Control
    {
        foreach (System.Windows.Forms.Control child in parent.Controls)
        {
            var found = child as T ?? FindControl<T>(child);
            if (found != null) return found;
        }
        return null;
    }

    private static void WaitForBrowser(System.Windows.Forms.WebBrowser browser, string elementId = null)
    {
        var timeout = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < timeout)
        {
            System.Windows.Forms.Application.DoEvents();
            if (browser.ReadyState == System.Windows.Forms.WebBrowserReadyState.Complete &&
                browser.Document != null && browser.Document.Body != null &&
                !String.IsNullOrEmpty(browser.Document.Body.InnerText) &&
                (elementId == null || browser.Document.GetElementById(elementId) != null)) return;
            System.Threading.Thread.Sleep(10);
        }
        throw new InvalidOperationException("O navegador do visualizador nao carregou o documento.");
    }
    private static void AssertContains(string actual, string expected, string name)
    {
        if (actual.Contains(expected)) return;
        failures++;
        Console.Error.WriteLine("FALHOU: " + name + "\nEsperado: " + expected + "\nObtido: " + actual);
    }

    private static void AssertDoesNotContain(string actual, string unexpected, string name)
    {
        if (!actual.Contains(unexpected)) return;
        failures++;
        Console.Error.WriteLine("FALHOU: " + name + "\nNao esperado: " + unexpected + "\nObtido: " + actual);
    }
}
