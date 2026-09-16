using System;
using DM8MarkdownViewer;

public static class MarkdownTests
{
    private static int failures;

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

        Console.WriteLine(failures == 0 ? "Todos os testes passaram." : failures + " teste(s) falharam.");
        return failures == 0 ? 0 : 1;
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
