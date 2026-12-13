using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DM8MarkdownViewer
{
    static class Program
    {
        public const string AppVersion = "1.2";

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ViewerForm(args.Length > 0 ? args[0] : null));
        }
    }

    public class ViewerForm : Form
    {
        private readonly ClosableTabs tabs = new ClosableTabs { Dock = DockStyle.Fill };

        public ViewerForm(string initialFile)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            Text = "Markdown Viewer " + Program.AppVersion;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // The app can run without a window icon if Windows cannot extract it.
            }
            Width = 1180;
            Height = 820;
            MinimumSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(tabs);
            tabs.CloseRequested += CloseTab;

            var tabMenu = new ContextMenuStrip();
            tabMenu.Items.Add("Fechar aba (Ctrl+W)", null, (s, e) => CloseActiveTab());
            tabs.ContextMenuStrip = tabMenu;
            tabs.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                for (int i = 0; i < tabs.TabCount; i++)
                {
                    if (tabs.GetTabRect(i).Contains(e.Location))
                    {
                        tabs.SelectedIndex = i;
                        break;
                    }
                }
            };

            FormClosing += (s, e) =>
            {
                foreach (TabPage tab in tabs.TabPages)
                {
                    var document = (DocumentView)tab.Controls[0];
                    if (!document.ConfirmDiscardChanges())
                    {
                        tabs.SelectedTab = tab;
                        e.Cancel = true;
                        return;
                    }
                }
            };
            OpenTab(File.Exists(initialFile) ? initialFile : null);
        }

        internal void OpenTab(string path, bool plainText = false)
        {
            var view = new DocumentView(this) { Dock = DockStyle.Fill };
            var tab = new TabPage("Inicio");
            tab.Controls.Add(view);
            tabs.TabPages.Add(tab);
            tabs.SelectedTab = tab;

            if (String.IsNullOrEmpty(path))
            {
                view.ShowWelcome();
                return;
            }

            if (!view.LoadFile(path, plainText))
            {
                tabs.TabPages.Remove(tab);
                tab.Dispose();
                if (tabs.TabCount == 0) OpenTab(null);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != (Keys.Control | Keys.W)) return base.ProcessCmdKey(ref msg, keyData);
            CloseActiveTab();
            return true;
        }

        private void CloseActiveTab()
        {
            CloseTab(tabs.SelectedTab);
        }

        private void CloseTab(TabPage tab)
        {
            if (tab == null || !((DocumentView)tab.Controls[0]).ConfirmDiscardChanges()) return;
            tabs.TabPages.Remove(tab);
            tab.Dispose();
            if (tabs.TabCount == 0) OpenTab(null);
        }

        public static string BuildPrintHeader() { return DocumentView.BuildPrintHeader(); }
        public static string BuildPrintFooter() { return DocumentView.BuildPrintFooter(); }
        public static string BuildPrintCss() { return DocumentView.BuildPrintCss(); }
    }

    internal sealed class ClosableTabs : TabControl
    {
        private const int LeftButtonDown = 0x0201;
        private const int LeftButtonUp = 0x0202;
        private TabPage pressedClose;

        internal event Action<TabPage> CloseRequested;

        public ClosableTabs()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
            Padding = new Point(18, 4);
        }

        private Rectangle CloseBounds(Rectangle tab)
        {
            var size = Font.Height + 2;
            return new Rectangle(tab.Right - size - 4, tab.Top + (tab.Height - size) / 2, size, size);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            var bounds = e.Bounds;
            var close = CloseBounds(bounds);
            e.Graphics.FillRectangle(e.Index == SelectedIndex ? SystemBrushes.Window : SystemBrushes.Control, bounds);
            var text = Rectangle.FromLTRB(bounds.Left + 7, bounds.Top, close.Left - 3, bounds.Bottom);
            TextRenderer.DrawText(e.Graphics, TabPages[e.Index].Text, Font, text, SystemColors.ControlText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, "×", Font, close, SystemColors.ControlText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && e.Index == SelectedIndex && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, text);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == LeftButtonDown || message.Msg == LeftButtonUp)
            {
                var coordinates = message.LParam.ToInt64();
                var point = new Point(unchecked((short)coordinates), unchecked((short)(coordinates >> 16)));
                if (message.Msg == LeftButtonUp && pressedClose != null)
                {
                    var tab = pressedClose;
                    pressedClose = null;
                    Capture = false;
                    var index = TabPages.IndexOf(tab);
                    if (index >= 0 && CloseBounds(GetTabRect(index)).Contains(point) && CloseRequested != null)
                        CloseRequested(tab);
                    return;
                }

                if (message.Msg == LeftButtonDown)
                {
                    for (int i = 0; i < TabCount; i++)
                    {
                        if (!CloseBounds(GetTabRect(i)).Contains(point)) continue;
                        pressedClose = TabPages[i];
                        Capture = true;
                        return;
                    }
                }
            }
            base.WndProc(ref message);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) pressedClose = null;
            base.OnMouseCaptureChanged(e);
        }
    }

    internal class DocumentView : UserControl
    {
        private readonly WebBrowser browser = new WebBrowser();
        private readonly Label title = new Label();
        private readonly Button openButton = new Button();
        private readonly Button reloadButton = new Button();
        private readonly Button themeButton = new Button();
        private readonly Button codeButton = new Button();
        private readonly Button saveButton = new Button();
        private readonly Button pdfButton = new Button();
        private readonly ToolStrip editTools = new ToolStrip();
        private readonly ToolTip toolbarTips = new ToolTip();
        private readonly Dictionary<string, Bitmap> toolbarIcons = new Dictionary<string, Bitmap>();
        private string currentFile;
        private string currentMarkdown = "";
        private string savedMarkdown = "";
        private bool darkTheme = false;
        private bool codeMode = false;
        private bool isDirty = false;

        private readonly ViewerForm owner;
        private bool plainText;

        public DocumentView(ViewerForm owner)
        {
            this.owner = owner;

            var toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 44;
            toolbar.BackColor = Color.FromArgb(243, 243, 243);

            SetToolbarButton(openButton, "Abrir .md", "\uE8B7");
            openButton.Click += (s, e) => OpenMarkdownFile();

            SetToolbarButton(reloadButton, "Recarregar", "\uE72C");
            reloadButton.Enabled = false;
            reloadButton.Click += (s, e) => ReloadCurrentFile();

            SetToolbarButton(themeButton, "Tema escuro", "\uE708");
            themeButton.Click += (s, e) =>
            {
                CaptureEditorText();
                darkTheme = !darkTheme;
                SetToolbarButton(themeButton, darkTheme ? "Tema claro" : "Tema escuro", darkTheme ? "\uE706" : "\uE708");
                if (!String.IsNullOrEmpty(currentFile)) RenderCurrent();
                else browser.DocumentText = WelcomeHtml();
            };

            SetToolbarButton(codeButton, "Modo código", "\uE943");
            codeButton.Enabled = false;
            codeButton.Click += (s, e) =>
            {
                CaptureEditorText();
                codeMode = !codeMode;
                SetToolbarButton(codeButton, codeMode ? "Modo preview" : "Modo código", codeMode ? "\uE890" : "\uE943");
                saveButton.Enabled = codeMode && !String.IsNullOrEmpty(currentFile);
                RenderCurrent();
            };

            SetToolbarButton(saveButton, "Salvar", "\uE74E");
            saveButton.Enabled = false;
            saveButton.Click += (s, e) => SaveCurrentMarkdown();

            SetToolbarButton(pdfButton, "Exportar PDF", "\uE749");
            pdfButton.Enabled = false;
            pdfButton.Click += (s, e) => ExportCurrentViewToPdf();

            title.AutoSize = false;
            var buttons = new[] { openButton, reloadButton, themeButton, codeButton, saveButton, pdfButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].SetBounds(12 + i * 40, 7, 34, 30);
                toolbar.Controls.Add(buttons[i]);
            }
            title.Left = 260;
            title.Top = 12;
            title.Height = 20;
            title.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            title.Width = Math.Max(0, toolbar.ClientSize.Width - title.Left - 12);
            title.AutoEllipsis = true;
            title.Text = "Nenhum arquivo aberto";
            title.ForeColor = Color.FromArgb(80, 80, 80);

            toolbar.Resize += (s, e) => title.Width = Math.Max(0, toolbar.ClientSize.Width - title.Left - 12);
            toolbar.Controls.Add(title);

            editTools.Dock = DockStyle.Top;
            editTools.GripStyle = ToolStripGripStyle.Hidden;
            editTools.Visible = false;
            AddEditButton("Título", "H", "# Título", heading => "# " + heading);
            AddEditButton("Negrito", "\uE8DD", "**texto**", text => "**" + text + "**");
            AddEditButton("Itálico", "\uE8DB", "*texto*", text => "*" + text + "*");
            AddEditButton("Lista", "\uE8FD", "- Primeiro item\n- Segundo item", text => "- " + text);
            AddEditButton("Link", "\uE71B", "[Texto do link](arquivo.md)", text => "[" + text + "](arquivo.md)");
            AddEditButton("Código", "\uE943", "`codigo`", text => "`" + text + "`");

            editTools.Items.Add(new ToolStripSeparator());
            var templates = new ToolStripDropDownButton
            {
                AccessibleName = "Modelos",
                ToolTipText = "Modelos",
                Image = ToolbarIcon("\uE8C8"),
                DisplayStyle = ToolStripItemDisplayStyle.Image
            };
            AddTemplate(templates, "Documento", "# Título do documento\n\n## Resumo\n\nEscreva o resumo aqui.\n\n## Detalhes\n\nAdicione os detalhes.");
            AddTemplate(templates, "Ata de reunião", "# Ata de reunião\n\n- Data: \n- Participantes: \n\n## Pauta\n\n- \n\n## Decisões\n\n- \n\n## Próximas ações\n\n- [ ] Ação — responsável — prazo");
            AddTemplate(templates, "Checklist", "## Checklist\n\n- [ ] Primeira tarefa\n- [ ] Segunda tarefa");
            AddTemplate(templates, "Tabela", "| Item | Descrição |\n| --- | --- |\n| Primeiro item | Preencha aqui |");
            AddTemplate(templates, "Bloco de código", "```text\nInsira o código aqui\n```");
            editTools.Items.Add(templates);

            browser.Dock = DockStyle.Fill;
            browser.AllowWebBrowserDrop = false;
            browser.IsWebBrowserContextMenuEnabled = true;
            browser.WebBrowserShortcutsEnabled = true;
            browser.Navigating += BrowserNavigating;
            browser.DocumentCompleted += (s, e) =>
            {
                var document = browser.Document;
                if (document == null) return;
                foreach (HtmlElement link in document.Links)
                {
                    var reference = link.GetAttribute("data-local-reference");
                    if (String.IsNullOrEmpty(reference)) continue;
                    link.Click += (element, click) =>
                    {
                        click.ReturnValue = false;
                        if (String.IsNullOrEmpty(currentFile)) return;
                        var directory = new Uri(Path.GetDirectoryName(currentFile) + Path.DirectorySeparatorChar);
                        Uri target;
                        if (Uri.TryCreate(new Uri(directory.AbsoluteUri), reference, out target))
                            OpenLocalLink(target);
                    };
                }
            };

            Controls.Add(browser);
            Controls.Add(editTools);
            Controls.Add(toolbar);
        }

        internal void ShowWelcome()
        {
            browser.DocumentText = WelcomeHtml();
        }

        private void OpenMarkdownFile()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Abrir arquivo Markdown";
                dialog.Filter = "Markdown (*.md;*.markdown;*.mdown)|*.md;*.markdown;*.mdown|Todos os arquivos (*.*)|*.*";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    if (!ConfirmDiscardChanges()) return;
                    LoadFile(dialog.FileName, false);
                }
            }
        }

        private void ReloadCurrentFile()
        {
            if (String.IsNullOrEmpty(currentFile) || !ConfirmDiscardChanges()) return;
            LoadFile(currentFile, plainText);
        }

        internal bool LoadFile(string path, bool asPlainText)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path))
            {
                MessageBox.Show(this, "Arquivo não encontrado.", "Erro ao abrir", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            try
            {
                var loadedMarkdown = DocumentStore.LoadText(path);
                plainText = asPlainText;
                currentFile = Path.GetFullPath(path);
                currentMarkdown = loadedMarkdown;
                savedMarkdown = loadedMarkdown;
                isDirty = false;
                reloadButton.Enabled = true;
                codeButton.Enabled = !plainText;
                if (plainText)
                {
                    codeMode = false;
                    SetToolbarButton(codeButton, "Modo código", "\uE943");
                }
                pdfButton.Enabled = true;
                saveButton.Enabled = codeMode;
                UpdateTitle();
                RenderCurrent();
                return true;
            }
            catch (IOException ex)
            {
                MessageBox.Show(this, "Nao foi possivel abrir o arquivo.\n\n" + ex.Message, "Erro ao abrir", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(this, "Nao foi possivel abrir o arquivo.\n\n" + ex.Message, "Erro ao abrir", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (NotSupportedException ex)
            {
                MessageBox.Show(this, "Nao foi possivel abrir o arquivo.\n\n" + ex.Message, "Erro ao abrir", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }

        private void RenderCurrent()
        {
            if (String.IsNullOrEmpty(currentFile)) return;
            editTools.Visible = codeMode;
            if (plainText)
                browser.DocumentText = BuildHtml("<pre class=\"source-code\">" + WebUtility.HtmlEncode(currentMarkdown) + "</pre>", null);
            else if (codeMode)
                browser.DocumentText = BuildHtml("<pre id=\"markdown-editor\" class=\"source-code\" contenteditable=\"true\">" + WebUtility.HtmlEncode(currentMarkdown) + "</pre>", Path.GetDirectoryName(currentFile));
            else
                browser.DocumentText = BuildHtml(Markdown.ToHtml(currentMarkdown), Path.GetDirectoryName(currentFile));
        }

        private void SetToolbarButton(Button button, string label, string symbol)
        {
            button.AccessibleName = label;
            button.Image = ToolbarIcon(symbol);
            toolbarTips.SetToolTip(button, label);
        }

        private Bitmap ToolbarIcon(string symbol)
        {
            Bitmap icon;
            if (toolbarIcons.TryGetValue(symbol, out icon)) return icon;
            icon = new Bitmap(20, 20);
            using (var graphics = Graphics.FromImage(icon))
            using (var font = symbol == "H"
                ? new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel)
                : new Font("Segoe MDL2 Assets", 16, GraphicsUnit.Pixel))
            {
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var alignment = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString(symbol, font, SystemBrushes.ControlText, new RectangleF(0, 0, 20, 20), alignment);
            }
            toolbarIcons.Add(symbol, icon);
            return icon;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            toolbarTips.Dispose();
            foreach (var icon in toolbarIcons.Values) icon.Dispose();
            toolbarIcons.Clear();
        }

        private void AddEditButton(string label, string symbol, string sample, Func<string, string> formatSelection)
        {
            var button = new ToolStripButton
            {
                AccessibleName = label,
                ToolTipText = label,
                Image = ToolbarIcon(symbol),
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                Padding = new Padding(5, 2, 5, 2)
            };
            button.Click += (s, e) => InsertMarkdown(selection =>
                String.IsNullOrEmpty(selection) ? sample : formatSelection(selection));
            editTools.Items.Add(button);
        }

        private void AddTemplate(ToolStripDropDownButton menu, string label, string template)
        {
            menu.DropDownItems.Add(label, null, (s, e) => InsertMarkdown(selection =>
                selection + (currentMarkdown.Length == 0 ? "" : "\n\n") + template + "\n\n"));
        }

        private void InsertMarkdown(Func<string, string> format)
        {
            if (!codeMode || browser.Document == null) return;
            var editor = browser.Document.GetElementById("markdown-editor");
            if (editor == null) return;

            CaptureEditorText();
            var selection = InvokeDom(browser.Document.Window.DomWindow, "getSelection", BindingFlags.InvokeMethod);
            object range = null;
            if (Convert.ToInt32(InvokeDom(selection, "rangeCount", BindingFlags.GetProperty)) > 0)
            {
                var selectedRange = InvokeDom(selection, "getRangeAt", BindingFlags.InvokeMethod, 0);
                var ancestor = InvokeDom(selectedRange, "commonAncestorContainer", BindingFlags.GetProperty);
                if (Object.Equals(ancestor, editor.DomElement) ||
                    (bool)InvokeDom(editor.DomElement, "contains", BindingFlags.InvokeMethod, ancestor))
                    range = selectedRange;
            }

            if (range == null)
            {
                range = InvokeDom(browser.Document.DomDocument, "createRange", BindingFlags.InvokeMethod);
                InvokeDom(range, "selectNodeContents", BindingFlags.InvokeMethod, editor.DomElement);
                InvokeDom(range, "collapse", BindingFlags.InvokeMethod, false);
            }

            var selected = InvokeDom(range, "toString", BindingFlags.InvokeMethod) as string;
            var inserted = browser.Document.CreateElement("span");
            inserted.InnerHtml = WebUtility.HtmlEncode(format(DocumentStore.NormalizeLineEndings(selected))).Replace("\n", "<br>");
            InvokeDom(range, "deleteContents", BindingFlags.InvokeMethod);
            InvokeDom(range, "insertNode", BindingFlags.InvokeMethod, inserted.DomElement);
            browser.Focus();
            InvokeDom(range, "setStartAfter", BindingFlags.InvokeMethod, inserted.DomElement);
            InvokeDom(range, "collapse", BindingFlags.InvokeMethod, false);
            InvokeDom(selection, "removeAllRanges", BindingFlags.InvokeMethod);
            InvokeDom(selection, "addRange", BindingFlags.InvokeMethod, range);
            CaptureEditorText();
        }

        private static object InvokeDom(object target, string member, BindingFlags action, params object[] arguments)
        {
            try { return target.GetType().InvokeMember(member, action, null, target, arguments); }
            catch (System.Runtime.InteropServices.COMException ex) { throw new InvalidOperationException(member, ex); }
        }

        private void SaveCurrentMarkdown()
        {
            if (String.IsNullOrEmpty(currentFile) || !codeMode || browser.Document == null) return;
            CaptureEditorText();
            try
            {
                DocumentStore.SaveAtomic(currentFile, currentMarkdown);
                savedMarkdown = currentMarkdown;
                isDirty = false;
                UpdateTitle("salvo");
            }
            catch (IOException ex)
            {
                MessageBox.Show(this, "Nao foi possivel salvar o arquivo.\n\n" + ex.Message, "Erro ao salvar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(this, "Nao foi possivel salvar o arquivo.\n\n" + ex.Message, "Erro ao salvar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (NotSupportedException ex)
            {
                MessageBox.Show(this, "Nao foi possivel salvar o arquivo.\n\n" + ex.Message, "Erro ao salvar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportCurrentViewToPdf()
        {
            if (browser.Document == null) return;
            if (codeMode) CaptureEditorText();
            var savedHeader = ReadPageSetup("header");
            var savedFooter = ReadPageSetup("footer");
            ApplyExportPageSetup();
            try
            {
                browser.ShowPrintDialog();
            }
            finally
            {
                RestorePageSetup("header", savedHeader);
                RestorePageSetup("footer", savedFooter);
            }
        }

        // Cabecalho vazio: remove titulo/about:blank do topo.
        public static string BuildPrintHeader()
        {
            return "";
        }

        // Rodape so com o numero, alinhado a direita: sem URL (about:blank),
        // sem data e sem o formato "Page X of Y".
        public static string BuildPrintFooter()
        {
            return "&b&b&p";
        }

        private static void ApplyExportPageSetup()
        {
            WritePageSetup("header", BuildPrintHeader());
            WritePageSetup("footer", BuildPrintFooter());
        }

        private static string ReadPageSetup(string name)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\PageSetup", false))
                    return key != null ? (key.GetValue(name) as string) : null;
            }
            catch
            {
                return null;
            }
        }

        private static void WritePageSetup(string name, string value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\PageSetup"))
                    key.SetValue(name, value, RegistryValueKind.String);
            }
            catch
            {
                // Impressao segue com o PageSetup atual do IE.
            }
        }

        private static void RestorePageSetup(string name, string savedValue)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\PageSetup"))
                {
                    if (savedValue == null)
                        key.DeleteValue(name, false);
                    else
                        key.SetValue(name, savedValue, RegistryValueKind.String);
                }
            }
            catch
            {
            }
        }

        private void CaptureEditorText()
        {
            if (!codeMode || browser.Document == null) return;
            var editor = browser.Document.GetElementById("markdown-editor");
            if (editor == null) return;
            currentMarkdown = editor.InnerText ?? "";
            isDirty = DocumentStore.ComputeIsDirty(currentMarkdown, savedMarkdown);
            UpdateTitle();
        }

        internal bool ConfirmDiscardChanges()
        {
            CaptureEditorText();
            if (!isDirty) return true;
            return MessageBox.Show(this, "Ha alteracoes nao salvas. Deseja descarta-las?", "Alteracoes nao salvas", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void UpdateTitle(string status = null)
        {
            if (String.IsNullOrEmpty(currentFile)) return;
            var marker = isDirty ? " *" : "";
            title.Text = currentFile + marker + (String.IsNullOrEmpty(status) ? "" : " - " + status);
            var tab = (TabPage)Parent;
            tab.Text = Path.GetFileName(currentFile) + marker;
        }

        private void BrowserNavigating(object sender, WebBrowserNavigatingEventArgs e)
        {
            if (e.Url == null || e.Url.Scheme == "about") return;
            e.Cancel = true;
            if (e.Url.IsFile)
            {
                OpenLocalLink(e.Url);
                return;
            }
            if (e.Url.Scheme != Uri.UriSchemeHttp && e.Url.Scheme != Uri.UriSchemeHttps && e.Url.Scheme != Uri.UriSchemeMailto)
            {
                ShowBlockedLink();
                return;
            }

            TryOpenExternal(e.Url.AbsoluteUri);
        }

        private void OpenLocalLink(Uri target)
        {
            if (!IsSafeLocalFile(target))
            {
                ShowBlockedLink();
                return;
            }

            var path = target.LocalPath;
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".md":
                case ".markdown":
                case ".mdown":
                    owner.BeginInvoke((Action)(() => owner.OpenTab(path)));
                    break;
                case ".txt":
                case ".csv":
                case ".tsv":
                case ".log":
                case ".json":
                case ".xml":
                case ".yaml":
                case ".yml":
                case ".ini":
                    owner.BeginInvoke((Action)(() => owner.OpenTab(path, true)));
                    break;
                default:
                    TryOpenExternal(path);
                    break;
            }
        }

        private void ShowBlockedLink()
        {
            MessageBox.Show(this, "Este tipo de link foi bloqueado por seguranca.", "Link bloqueado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private bool IsSafeLocalFile(Uri uri)
        {
            if (uri == null || !uri.IsFile || uri.IsUnc || String.IsNullOrEmpty(currentFile)) return false;
            var baseDirectory = Path.GetFullPath(Path.GetDirectoryName(currentFile) + Path.DirectorySeparatorChar);
            try
            {
                var target = Path.GetFullPath(uri.LocalPath);
                return target.StartsWith(baseDirectory, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        private void TryOpenExternal(string target)
        {
            try
            {
                Process.Start(target);
            }
            catch (InvalidOperationException)
            {
                MessageBox.Show(this, "Nao foi possivel abrir o link no aplicativo padrao.", "Erro ao abrir link", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(this, "Nao foi possivel abrir o link no aplicativo padrao.", "Erro ao abrir link", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string WelcomeHtml()
        {
            return BuildHtml("<h1>Markdown Viewer " + Program.AppVersion + "</h1><p>Abra um arquivo <code>.md</code> para visualizar com um estilo inspirado no preview do VS Code.</p><p>Tambem e possivel arrastar o arquivo para cima do executavel ou usar <code>Abrir com...</code> no Windows.</p><p>Para exportar em PDF, use <code>Exportar PDF</code> e escolha <code>Microsoft Print to PDF</code>.</p>", null);
        }

        internal string BuildHtml(string body, string basePath)
        {
            return "<!doctype html><html><head><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\"><meta charset=\"utf-8\">" + BuildBaseTag(basePath) +
                "<style>" + BuildScreenCss() + BuildPrintCss() + "</style></head><body><div class=\"markdown-body\">" + body + "</div></body></html>";
        }

        private string BuildBaseTag(string basePath)
        {
            if (String.IsNullOrEmpty(basePath)) return "";
            return "<base href=\"" + WebUtility.HtmlEncode(new Uri(basePath + Path.DirectorySeparatorChar).AbsoluteUri) + "\">";
        }

        private string BuildScreenCss()
        {
            var bg = darkTheme ? "#1e1e1e" : "#f3f3f3";
            var pageBg = darkTheme ? "#252526" : "#ffffff";
            var fg = darkTheme ? "#d4d4d4" : "#24292f";
            var muted = darkTheme ? "#858585" : "#57606a";
            var border = darkTheme ? "#3c3c3c" : "#d0d7de";
            var codeBg = darkTheme ? "#252526" : "#e8e8e8";
            var link = darkTheme ? "#4ea3ff" : "#0969da";

            return
                "html,body{margin:0;padding:0;background:" + bg + ";color:" + fg + ";}" +
                "body{font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Arial,sans-serif;font-size:14px;line-height:1.6;}" +
                ".markdown-body{width:624px;min-height:850px;margin:32px auto 56px;padding:96px;background:" + pageBg + ";border:1px solid " + border + ";}" +
                "h1,h2,h3,h4,h5,h6{font-weight:600;line-height:1.25;margin:24px 0 16px;color:" + fg + ";}" +
                "h1{font-size:2em;padding-bottom:.3em;border-bottom:1px solid " + border + ";}h2{font-size:1.5em;padding-bottom:.3em;border-bottom:1px solid " + border + ";}h3{font-size:1.25em;}" +
                "p,ul,ol,pre,table,blockquote{margin-top:0;margin-bottom:16px;}a{color:" + link + ";text-decoration:none;}a:hover{text-decoration:underline;}" +
                "code{font-family:Consolas,'Courier New',monospace;background:" + codeBg + ";border-radius:4px;padding:.18em .35em;font-size:85%;}" +
                ".quote-mark{background:#e8e8e8;color:#24292f;padding:.1em .35em;border-radius:3px;border:1px solid #d5d5d5;}" +
                "pre{background:" + codeBg + ";border:1px solid " + border + ";border-radius:6px;overflow:auto;padding:16px;}pre code{padding:0;background:transparent;border-radius:0;font-size:13px;}" +
                ".tok-key{color:#0000ff;font-weight:600;}.tok-str{color:#a31515;}.tok-com{color:#008000;}.tok-num{color:#098658;}.tok-tag{color:#800000;}.tok-attr{color:#ff0000;}.tok-var{color:#795e26;font-weight:600;}.tok-op{color:#666666;}.tok-punc{color:#666666;}" +
                ".lang-label{float:right;color:" + muted + ";font-family:Consolas,'Courier New',monospace;font-size:11px;margin-top:-8px;margin-right:-4px;}" +
                ".source-code{white-space:pre-wrap;word-wrap:break-word;line-height:1.5;outline:none;cursor:text;}" +
                ".source-code:focus{border-color:" + link + ";}" +
                "blockquote{padding:.8em 1em;color:#24292f;background:#e8e8e8;border-left:.25em solid #999;border-radius:3px;}" +
                "table{border-collapse:collapse;width:100%;}th,td{border:1px solid " + border + ";padding:6px 13px;}" +
                "img{max-width:100%;}hr{height:4px;padding:0;margin:24px 0;background:" + border + ";border:0;}";
        }

        public static string BuildPrintCss()
        {
            return
                "@page{size:A4;margin:15mm;}" +
                "@media print{" +
                "*{-webkit-print-color-adjust:exact !important;print-color-adjust:exact !important;}" +
                "html,body{background:#fff !important;color:#000 !important;}" +
                ".markdown-body{width:auto !important;min-height:0 !important;margin:0 !important;padding:0 !important;border:0 !important;background:#fff !important;color:#000 !important;}" +
                "h1,h2,h3{page-break-after:avoid;}h1,h2,h3,h4,h5,h6,p,li{color:#000 !important;}" +
                "pre,blockquote,table,img{page-break-inside:avoid;}" +
                "blockquote{background:#e8e8e8 !important;color:#000 !important;border-left:.25em solid #999 !important;border-radius:3px !important;padding:.8em 1em !important;}" +
                "pre{white-space:pre-wrap !important;word-wrap:break-word !important;overflow:visible !important;background:#e8e8e8 !important;border:1px solid #999 !important;}" +
                "pre code{background:transparent !important;}" +
                "code{font-family:Consolas,'Courier New',monospace;background:#e8e8e8 !important;}" +
                ".quote-mark{background:#e8e8e8 !important;color:#000 !important;padding:.1em .35em !important;border-radius:3px !important;border:1px solid #999 !important;}" +
                ".tok-key{color:#0000ff !important;font-weight:600;}.tok-str{color:#a31515 !important;}.tok-com{color:#008000 !important;}.tok-num{color:#098658 !important;}.tok-tag{color:#800000 !important;}.tok-attr{color:#ff0000 !important;}.tok-var{color:#795e26 !important;font-weight:600;}.tok-op,.tok-punc{color:#666 !important;}" +
                "thead{display:table-header-group;}tr{page-break-inside:avoid;}" +
                "a{color:#000 !important;text-decoration:none !important;}" +
                ".lang-label{display:none !important;}" +
                "}";
        }
    }

    public static class Markdown
    {
        public static string ToHtml(string markdown)
        {
            var lines = markdown.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var html = new StringBuilder();
            var codeBuffer = new StringBuilder();
            string codeLanguage = "";
            bool inCode = false, inUl = false, inOl = false, inBlockquote = false, inParagraph = false, inTable = false;
            var paragraph = new StringBuilder();

            Action flushParagraph = () =>
            {
                if (inParagraph)
                {
                    html.Append("<p>").Append(Inline(paragraph.ToString().Trim())).AppendLine("</p>");
                    paragraph.Clear();
                    inParagraph = false;
                }
            };
            Action closeLists = () =>
            {
                if (inUl) { html.AppendLine("</ul>"); inUl = false; }
                if (inOl) { html.AppendLine("</ol>"); inOl = false; }
            };
            Action closeBlockquote = () =>
            {
                if (inBlockquote) { html.AppendLine("</blockquote>"); inBlockquote = false; }
            };
            Action closeTable = () =>
            {
                if (inTable) { html.AppendLine("</tbody></table>"); inTable = false; }
            };

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("```"))
                {
                    flushParagraph(); closeLists(); closeBlockquote(); closeTable();
                    if (!inCode)
                    {
                        codeLanguage = line.Trim().Substring(3).Trim().ToLowerInvariant();
                        codeBuffer.Clear();
                        inCode = true;
                    }
                    else
                    {
                        html.Append(RenderCodeBlock(codeBuffer.ToString(), codeLanguage));
                        codeBuffer.Clear();
                        codeLanguage = "";
                        inCode = false;
                    }
                    continue;
                }
                if (inCode)
                {
                    codeBuffer.AppendLine(line);
                    continue;
                }

                if (String.IsNullOrWhiteSpace(line))
                {
                    flushParagraph(); closeLists(); closeBlockquote(); closeTable();
                    continue;
                }

                if (Regex.IsMatch(line, @"^\s*(-{3,}|\*{3,}|_{3,})\s*$"))
                {
                    flushParagraph(); closeLists(); closeBlockquote(); closeTable();
                    html.AppendLine("<hr>");
                    continue;
                }

                var heading = Regex.Match(line, @"^(#{1,6})\s+(.+)$");
                if (heading.Success)
                {
                    flushParagraph(); closeLists(); closeBlockquote(); closeTable();
                    int level = heading.Groups[1].Value.Length;
                    html.Append("<h").Append(level).Append(">").Append(Inline(heading.Groups[2].Value.Trim())).Append("</h").Append(level).AppendLine(">");
                    continue;
                }

                if (line.TrimStart().StartsWith(">"))
                {
                    flushParagraph(); closeLists(); closeTable();
                    if (!inBlockquote) { html.AppendLine("<blockquote>"); inBlockquote = true; }
                    html.Append("<p>").Append(Inline(line.TrimStart().TrimStart('>').Trim())).AppendLine("</p>");
                    continue;
                }
                closeBlockquote();

                var unordered = Regex.Match(line, @"^\s*[-+*]\s+(.+)$");
                if (unordered.Success)
                {
                    flushParagraph(); closeTable();
                    if (!inUl) { closeLists(); html.AppendLine("<ul>"); inUl = true; }
                    var item = unordered.Groups[1].Value.Trim();
                    var task = Regex.Match(item, @"^\[([ xX])\](?:\s+|$)(.*)$");
                    html.Append("<li>");
                    if (task.Success)
                    {
                        html.Append(task.Groups[1].Value == " "
                            ? "<input type=\"checkbox\" disabled aria-label=\"Pendente\"> "
                            : "<input type=\"checkbox\" disabled checked aria-label=\"Concluída\"> ");
                        item = task.Groups[2].Value;
                    }
                    html.Append(Inline(item)).AppendLine("</li>");
                    continue;
                }

                var ordered = Regex.Match(line, @"^\s*\d+\.\s+(.+)$");
                if (ordered.Success)
                {
                    flushParagraph(); closeTable();
                    if (!inOl) { closeLists(); html.AppendLine("<ol>"); inOl = true; }
                    html.Append("<li>").Append(Inline(ordered.Groups[1].Value.Trim())).AppendLine("</li>");
                    continue;
                }
                closeLists();

                if (LooksLikeTableHeader(lines, i))
                {
                    flushParagraph(); closeTable();
                    html.AppendLine("<table><thead><tr>");
                    foreach (var cell in SplitTable(line)) html.Append("<th>").Append(Inline(cell.Trim())).AppendLine("</th>");
                    html.AppendLine("</tr></thead><tbody>");
                    i++;
                    inTable = true;
                    continue;
                }

                if (inTable && line.Contains("|"))
                {
                    html.AppendLine("<tr>");
                    foreach (var cell in SplitTable(line)) html.Append("<td>").Append(Inline(cell.Trim())).AppendLine("</td>");
                    html.AppendLine("</tr>");
                    continue;
                }
                closeTable();

                if (inParagraph) paragraph.Append(" ");
                paragraph.Append(line.Trim());
                inParagraph = true;
            }

            flushParagraph(); closeLists(); closeBlockquote(); closeTable();
            if (inCode) html.Append(RenderCodeBlock(codeBuffer.ToString(), codeLanguage));
            return html.ToString();
        }

        private static string RenderCodeBlock(string code, string language)
        {
            var lang = NormalizeLanguage(language);
            var label = String.IsNullOrEmpty(lang) ? "" : "<span class=\"lang-label\">" + WebUtility.HtmlEncode(lang) + "</span>";
            return "<pre>" + label + "<code class=\"language-" + WebUtility.HtmlEncode(lang) + "\">" + Highlight(code, lang) + "</code></pre>\n";
        }

        private static string NormalizeLanguage(string language)
        {
            if (String.IsNullOrWhiteSpace(language)) return "";
            language = language.Trim().ToLowerInvariant();
            if (language == "htm") return "html";
            if (language == "mysql" || language == "mariadb" || language == "pgsql" || language == "postgres") return "sql";
            if (language == "js") return "javascript";
            if (language == "cs") return "csharp";
            if (language == "ps1") return "powershell";
            if (language == ".env" || language == "dotenv" || language == "environment") return "env";
            return language;
        }

        private static string Highlight(string code, string language)
        {
            var encoded = WebUtility.HtmlEncode(code);
            if (language == "html" || language == "xml")
                return HighlightHtml(encoded);
            if (language == "sql")
                return HighlightKeywords(encoded, @"\b(SELECT|FROM|WHERE|JOIN|INNER|LEFT|RIGHT|FULL|OUTER|ON|GROUP|BY|ORDER|HAVING|INSERT|INTO|VALUES|UPDATE|SET|DELETE|CREATE|ALTER|DROP|TABLE|VIEW|INDEX|PRIMARY|KEY|FOREIGN|REFERENCES|NOT|NULL|DEFAULT|AUTO_INCREMENT|AND|OR|IN|IS|LIKE|BETWEEN|LIMIT|OFFSET|DISTINCT|AS|CASE|WHEN|THEN|ELSE|END|COUNT|SUM|AVG|MIN|MAX)\b", true);
            if (language == "php")
                return HighlightKeywords(encoded, @"\b(function|public|private|protected|static|return|if|else|elseif|foreach|for|while|switch|case|break|continue|try|catch|throw|new|use|namespace|echo|require|include|null|true|false|array)\b", false);
            if (language == "javascript" || language == "json")
                return HighlightKeywords(encoded, @"\b(function|const|let|var|return|if|else|for|while|switch|case|break|continue|new|try|catch|throw|async|await|import|export|from|true|false|null|undefined)\b", false);
            if (language == "css")
                return HighlightKeywords(encoded, @"\b(display|position|relative|absolute|fixed|flex|grid|block|inline|none|margin|padding|border|background|color|font|width|height|min|max|content|align|justify)\b", false);
            if (language == "csharp")
                return HighlightKeywords(encoded, @"\b(using|namespace|public|private|protected|static|void|string|int|bool|var|new|return|if|else|foreach|for|while|switch|case|break|continue|try|catch|throw|null|true|false)\b", false);
            if (language == "powershell")
                return HighlightKeywords(encoded, @"\b(function|param|if|else|elseif|foreach|for|while|switch|return|try|catch|throw|Write-Host|Get-ChildItem|Get-Content|Set-Content|New-Item)\b", false);
            if (language == "env" || language == "ini")
                return HighlightEnv(encoded);
            return encoded;
        }

        private static string HighlightKeywords(string encoded, string keywordPattern, bool upperOnly)
        {
            var options = upperOnly ? RegexOptions.None : RegexOptions.IgnoreCase;
            var raw = WebUtility.HtmlDecode(encoded);
            var output = new StringBuilder();
            var tokenPattern = new Regex("(\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|//.*?$|--.*?$|#.*?$|\\b\\d+(?:\\.\\d+)?\\b|\\b[A-Za-z_][A-Za-z0-9_]*\\b)", RegexOptions.Multiline);
            int position = 0;
            foreach (Match match in tokenPattern.Matches(raw))
            {
                output.Append(WebUtility.HtmlEncode(raw.Substring(position, match.Index - position)));
                var token = match.Value;
                var encodedToken = WebUtility.HtmlEncode(token);
                if (token.StartsWith("\"") || token.StartsWith("'"))
                    output.Append("<span class=\"tok-str\">").Append(encodedToken).Append("</span>");
                else if (token.StartsWith("//") || token.StartsWith("--") || token.StartsWith("#"))
                    output.Append("<span class=\"tok-com\">").Append(encodedToken).Append("</span>");
                else if (Regex.IsMatch(token, @"^\d+(\.\d+)?$"))
                    output.Append("<span class=\"tok-num\">").Append(encodedToken).Append("</span>");
                else if (Regex.IsMatch(token, "^(?:" + keywordPattern + ")$", options))
                    output.Append("<span class=\"tok-key\">").Append(encodedToken).Append("</span>");
                else
                    output.Append(encodedToken);
                position = match.Index + match.Length;
            }
            output.Append(WebUtility.HtmlEncode(raw.Substring(position)));
            return output.ToString();
        }

        private static string HighlightHtml(string encoded)
        {
            return Regex.Replace(encoded, @"&lt;!--.*?--&gt;|&lt;/?[^&]*?&gt;", m =>
            {
                var tag = m.Value;
                if (tag.StartsWith("&lt;!--")) return "<span class=\"tok-com\">" + tag + "</span>";
                tag = Regex.Replace(tag, @"(&lt;/?)([a-zA-Z0-9:-]+)", "$1<span class=\"tok-tag\">$2</span>");
                tag = Regex.Replace(tag, @"\s([a-zA-Z_:][-a-zA-Z0-9_:.]*)(=)", " <span class=\"tok-attr\">$1</span>$2");
                return tag;
            }, RegexOptions.Singleline);
        }

        private static string HighlightEnv(string encoded)
        {
            var output = new StringBuilder();
            var lines = encoded.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            foreach (var line in lines)
            {
                if (Regex.IsMatch(line, @"^\s*(#|;|//)"))
                {
                    output.Append("<span class=\"tok-com\">").Append(line).Append("</span>").AppendLine();
                    continue;
                }

                var section = Regex.Match(line, @"^(\s*)\[([^\]]+)\](\s*)$");
                if (section.Success)
                {
                    output.Append(section.Groups[1].Value)
                        .Append("[<span class=\"tok-key\">")
                        .Append(section.Groups[2].Value)
                        .Append("</span>]")
                        .Append(section.Groups[3].Value)
                        .AppendLine();
                    continue;
                }

                var assignment = Regex.Match(line, @"^(\s*)([A-Za-z_][A-Za-z0-9_.-]*)(\s*=\s*)(.*)$");
                if (assignment.Success)
                {
                    output.Append(assignment.Groups[1].Value)
                        .Append("<span class=\"tok-var\">")
                        .Append(assignment.Groups[2].Value)
                        .Append("</span><span class=\"tok-op\">")
                        .Append(assignment.Groups[3].Value)
                        .Append("</span>")
                        .Append(HighlightEnvValue(assignment.Groups[4].Value))
                        .AppendLine();
                    continue;
                }

                output.Append(line).AppendLine();
            }
            return output.ToString();
        }

        private static string HighlightEnvValue(string value)
        {
            var comment = Regex.Match(value, @"^(.*?)(\s+(#|;|//).*)$");
            var body = comment.Success ? comment.Groups[1].Value : value;
            var suffix = comment.Success ? "<span class=\"tok-com\">" + comment.Groups[2].Value + "</span>" : "";

            if (Regex.IsMatch(body, "^(&quot;.*&quot;|'.*')$"))
                body = "<span class=\"tok-str\">" + body + "</span>";
            else if (Regex.IsMatch(body, @"^\d+(\.\d+)?$"))
                body = "<span class=\"tok-num\">" + body + "</span>";
            else if (Regex.IsMatch(body, @"^(true|false|null|yes|no|on|off)$", RegexOptions.IgnoreCase))
                body = "<span class=\"tok-key\">" + body + "</span>";

            return body + suffix;
        }

        private static bool LooksLikeTableHeader(string[] lines, int index)
        {
            if (index + 1 >= lines.Length || !lines[index].Contains("|")) return false;
            return Regex.IsMatch(lines[index + 1], @"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?\s*$");
        }

        private static IEnumerable<string> SplitTable(string line)
        {
            line = line.Trim();
            if (line.StartsWith("|")) line = line.Substring(1);
            if (line.EndsWith("|") && !line.EndsWith("\\|")) line = line.Substring(0, line.Length - 1);
            const string escapedPipe = "\u0001";
            line = line.Replace("\\|", escapedPipe);
            foreach (var part in line.Split('|'))
                yield return part.Replace(escapedPipe, "|");
        }

        private static string Inline(string text)
        {
            text = WebUtility.HtmlEncode(text);
            text = Regex.Replace(text, @"!\[([^\]]*)\]\(([^)]+)\)", RenderImage);
            text = Regex.Replace(text, @"\[([^\]]+)\]\(([^)]+)\)", RenderLink);
            var codeSpans = new List<string>();
            text = Regex.Replace(text, @"`([^`]+)`", m =>
            {
                codeSpans.Add("<code>" + m.Groups[1].Value + "</code>");
                return "" + (codeSpans.Count - 1) + "";
            });
            text = Regex.Replace(text, @"\*\*([^*]+)\*\*", "<strong>$1</strong>");
            text = Regex.Replace(text, @"__([^_]+)__", "<strong>$1</strong>");
            text = Regex.Replace(text, @"\*([^*]+)\*", "<em>$1</em>");
            text = Regex.Replace(text, @"_([^_]+)_", "<em>$1</em>");
            text = ApplyQuoteMarks(text);
            for (int i = 0; i < codeSpans.Count; i++)
                text = text.Replace("" + i + "", codeSpans[i]);
            return text;
        }

        // Palavras entre aspas simples viram marca de destaque cinza.
        // Opera so nos nos de texto (fora das tags) para nao quebrar atributos como href/src.
        private static string ApplyQuoteMarks(string html)
        {
            return Regex.Replace(html, @"(<[^>]+>)|([^<]+)", m =>
            {
                if (m.Groups[1].Success) return m.Groups[1].Value;
                return Regex.Replace(m.Groups[2].Value, @"&#39;([^&]+?)&#39;|'([^'\n]+?)'", "<span class=\"quote-mark\">$1$2</span>");
            });
        }

        private static string RenderLink(Match match)
        {
            var url = match.Groups[2].Value.Trim();
            if (!IsAllowedLink(url))
                return "<span class=\"blocked-link\" title=\"Link bloqueado\">" + match.Groups[1].Value + "</span>";
            var escapedUrl = url.Replace("_", "&#95;").Replace("*", "&#42;");
            var localReference = !url.StartsWith("#", StringComparison.Ordinal) && IsSafeRelativeUrl(url)
                ? " data-local-reference=\"" + escapedUrl + "\""
                : "";
            return "<a href=\"" + escapedUrl + "\"" + localReference + ">" + match.Groups[1].Value + "</a>";
        }

        private static string RenderImage(Match match)
        {
            var url = match.Groups[2].Value.Trim();
            if (!IsSafeRelativeUrl(url))
                return "<span class=\"blocked-link\">[imagem externa bloqueada: " + match.Groups[1].Value + "]</span>";
            return "<img alt=\"" + match.Groups[1].Value + "\" src=\"" + url + "\">";
        }

        private static bool IsAllowedLink(string url)
        {
            if (IsSafeRelativeUrl(url) || url.StartsWith("#", StringComparison.Ordinal)) return true;
            Uri uri;
            if (!Uri.TryCreate(WebUtility.HtmlDecode(url), UriKind.Absolute, out uri)) return false;
            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto;
        }

        private static bool IsSafeRelativeUrl(string url)
        {
            var decoded = WebUtility.HtmlDecode(url);
            if (String.IsNullOrWhiteSpace(decoded) || decoded.StartsWith("//") || decoded.StartsWith("\\\\") || decoded.StartsWith("/") || decoded.StartsWith("\\")) return false;
            var pathOnly = decoded.Split('?', '#')[0].Replace('\\', '/');
            foreach (var segment in pathOnly.Split('/'))
                if (segment == "..") return false;
            Uri absolute;
            return !Uri.TryCreate(decoded, UriKind.Absolute, out absolute);
        }
    }
}
