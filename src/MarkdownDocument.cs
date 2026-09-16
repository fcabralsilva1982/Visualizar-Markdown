using System;
using System.IO;
using System.Text;

namespace DM8MarkdownViewer
{
    /// <summary>
    /// Servico de documento: I/O e estado sujo fora do Form (S1).
    /// Mantem o <see cref="ViewerForm"/> apenas com layout/eventos e
    /// permite testar persistencia sem criar janela.
    /// </summary>
    public static class DocumentStore
    {
        public static string NormalizeLineEndings(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        }

        public static bool ComputeIsDirty(string current, string saved)
        {
            return !String.Equals(NormalizeLineEndings(current), NormalizeLineEndings(saved), StringComparison.Ordinal);
        }

        public static string LoadText(string path)
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }

        /// <summary>
        /// Gravacao temporaria + substituicao atomica quando possivel.
        /// </summary>
        public static void SaveAtomic(string path, string content)
        {
            var temporaryFile = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporaryFile, content ?? "", new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temporaryFile, path, null);
                else
                {
                    File.Move(temporaryFile, path);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
