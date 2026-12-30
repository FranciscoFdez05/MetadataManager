using System.Globalization;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Limpieza lanzada desde el menú del Explorador: confirma, muestra el progreso y el resultado.</summary>
    internal sealed class QuickCleanForm : Form
    {
        private readonly IReadOnlyList<string> _paths;
        private readonly CleanOptions _options;
        private readonly CancellationTokenSource _cancellation = new();
        private readonly ProgressBar _progress = new() { AccessibleName = Strings.AccessibleProgress, Width = 360 };
        private readonly Label _label = new() { AutoSize = true, MaximumSize = new Size(360, 0), Margin = new Padding(3, 3, 3, 8) };

        public QuickCleanForm(IReadOnlyList<string> paths, CleanOptions options)
        {
            _paths = paths;
            _options = options;

            DialogLayout.Configure(this, "MetadataManager");
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;

            _progress.Maximum = Math.Max(1, paths.Count);
            _label.Text = string.Format(CultureInfo.CurrentCulture, Strings.StatusCleaning, Path.GetFileName(paths[0]), 0, paths.Count);

            var cancel = new Button { Text = Strings.ButtonCancel, AutoSize = true, Anchor = AnchorStyles.Right };
            cancel.Click += (_, _) => _cancellation.Cancel();

            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
            layout.Controls.Add(_label);
            layout.Controls.Add(_progress);
            layout.Controls.Add(cancel);
            Controls.Add(layout);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();

            try
            {
                if (!CleanPrompt.Confirm(this, _paths.Count, _options)) return;

                int done = 0;
                var progress = new Progress<CleanResult>(result =>
                {
                    if (IsDisposed) return;
                    _progress.Value = Math.Min(++done, _progress.Maximum);
                    _label.Text = string.Format(CultureInfo.CurrentCulture, Strings.StatusCleaning, Path.GetFileName(result.Path), done, _paths.Count);
                });

                var results = await Task.Run(() => CleanBatch.RunAsync(_paths, _options, progress, _cancellation.Token)).ConfigureAwait(true);
                if (IsDisposed || results.Count == 0) return;

                using var report = new CleanResultForm(results);
                report.ShowDialog(this);
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
                MessageBox.Show(this, $"{Strings.ErrorClean}:\n\n{ex.Message}", Strings.TitleError, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Close();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _cancellation.Cancel();
            base.OnFormClosing(e);
        }
    }

    /// <summary>Pregunta previa a cualquier limpieza: cuántos archivos, con qué medios y qué pasa con los originales.</summary>
    internal static class CleanPrompt
    {
        public static bool Confirm(IWin32Window owner, int count, CleanOptions options)
        {
            string engine = options.UseExifTool && ExifTool.IsAvailable ? Strings.MsgCleanExifTool : Strings.MsgCleanNoExifTool;

            string mode = options.OutputMode switch
            {
                CleanOutputMode.Backup => Strings.MsgModeBackup,
                CleanOutputMode.Copy => Strings.MsgModeCopy,
                _ => Strings.MsgModeOverwrite
            };

            string text = string.Format(CultureInfo.CurrentCulture, Strings.MsgCleanConfirm, count, engine, mode);

            if (options.Kinds is not null)
            {
                string kinds = string.Join(", ", options.Kinds.Order().Select(PrivacyAnalyzer.Describe));
                text = string.Format(CultureInfo.CurrentCulture, Strings.MsgSelective, kinds) + "\n\n" + text;
            }

            return MessageBox.Show(owner, text, Strings.TitleClean, MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }
}
