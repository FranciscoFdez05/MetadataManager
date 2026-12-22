using System.Globalization;
using MetadataManager.Models;
using MetadataManager.Resources;
using MetadataManager.Services;

namespace MetadataManager
{
    /// <summary>Edición por lotes, corrección de fechas y deshacer.</summary>
    public partial class MainForm
    {
        private readonly UndoHistory _undo = new();
        private readonly UndoStore _undoStore = new();

        /// <summary>
        /// Reserva la ventana para una operación y espera a que nadie tenga abiertos los archivos:
        /// Windows impide renombrar o sustituir uno que se está leyendo.
        /// </summary>
        private async Task<CancellationToken> BeginOperationAsync(int total)
        {
            _operationCancellation?.Dispose();
            _operationCancellation = new CancellationTokenSource();
            _loadCancellation?.Cancel();

            SetBusy(true, total);
            await StopRiskScanAsync().ConfigureAwait(true);
            return _operationCancellation.Token;
        }

        private IProgress<int> CreateProgress() => new Progress<int>(done =>
        {
            if (_isBusy) statusProgress.Value = Math.Clamp(done, statusProgress.Value, statusProgress.Maximum);
        });

        private List<string> SelectedFilePaths() => SelectedItems
            .Select(item => item.Tag as FileEntry)
            .Where(entry => entry is { IsFile: true, Exists: true })
            .Select(entry => entry!.Path)
            .ToList();

        private async void OnBatchEditRequested(object? sender, EventArgs e)
        {
            var paths = SelectedFilePaths();
            if (_isBusy || paths.Count == 0 || !RequireExifTool()) return;

            using var dialog = new BatchEditForm(paths.Count);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            await ApplyBatchAsync(paths, BatchTagEditor.BuildAssignments(dialog.Values), Strings.UndoBatchEdit).ConfigureAwait(true);
        }

        private async void OnShiftDatesRequested(object? sender, EventArgs e)
        {
            var paths = SelectedFilePaths();
            if (_isBusy || paths.Count == 0 || !RequireExifTool()) return;

            var sample = await Task.Run(() => BatchRenamer.Read(paths.Take(1).ToList())[0].Date).ConfigureAwait(true);
            if (_isBusy || IsDisposed) return;

            using var dialog = new ShiftDatesForm(paths.Count, sample);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            await ApplyBatchAsync(paths, BatchTagEditor.BuildShift(dialog.Shift), Strings.UndoShiftDates).ConfigureAwait(true);
        }

        private bool RequireExifTool()
        {
            if (_settings.UseExifTool && ExifTool.IsAvailable) return true;

            MessageBox.Show(this, Strings.MsgNeedsExifTool, Strings.TitleExifTool, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        private async Task ApplyBatchAsync(IReadOnlyList<string> paths, IReadOnlyList<string> arguments, string description)
        {
            try
            {
                var token = await BeginOperationAsync(paths.Count).ConfigureAwait(true);
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusBatchEditing, paths.Count));

                var progress = CreateProgress();
                var results = await Task.Run(() => BatchTagEditor.ApplyAsync(paths, arguments, _undoStore, progress, token)).ConfigureAwait(true);

                _undo.Push(description, results.Select(result => result.Undo).OfType<UndoRestore>());
                SetBusy(false, 0);
                RefreshItems(paths);
                await LoadSelectedMetadataAsync().ConfigureAwait(true);

                var failed = results.Where(result => result.Error is not null).ToList();
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusBatchDone, results.Count - failed.Count, failed.Count));
                ReportFailures(description, failed.Select(result => (result.Path, result.Error!)).ToList());
            }
            catch (Exception ex)
            {
                ShowError(Strings.ErrorApply, ex);
            }
            finally
            {
                if (_isBusy) SetBusy(false, 0);
            }
        }

        private async void OnUndoRequested(object? sender, EventArgs e)
        {
            if (_isBusy || _undo.Last is not UndoOperation operation) return;

            var answer = MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, Strings.MsgUndoConfirm, operation.Description, operation.Steps.Count),
                Strings.TitleUndo, MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes) return;

            try
            {
                await BeginOperationAsync(operation.Steps.Count).ConfigureAwait(true);
                var results = await Task.Run(_undo.UndoLast).ConfigureAwait(true);
                SetBusy(false, 0);

                foreach (var result in results.Where(result => result.Error is null)) ApplyUndoToList(result.Step);
                await LoadSelectedMetadataAsync().ConfigureAwait(true);

                var failed = results.Where(result => result.Error is not null).ToList();
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusUndone, results.Count - failed.Count, failed.Count));
                if (failed.Count == 0) return;

                ReportFailures(Strings.TitleUndo, failed.Select(result => (result.Step.Path, result.Error!)).ToList());

                // Si no se pregunta, un archivo borrado a mano impediría llegar a las operaciones anteriores.
                if (MessageBox.Show(this, Strings.MsgUndoDiscard, Strings.TitleUndo, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    _undo.DiscardLast();
                }
            }
            catch (Exception ex)
            {
                ShowError(Strings.TitleUndo, ex);
            }
            finally
            {
                if (_isBusy) SetBusy(false, 0);
                UpdateCommandStates();
            }
        }

        private void ApplyUndoToList(UndoStep step)
        {
            var item = FindItem(step.Path);
            if (item?.Tag is not FileEntry file) return;

            if (step is UndoCreatedCopy)
            {
                RemoveItems(new[] { item });
                return;
            }

            if (step is UndoRename rename) file.Path = rename.OriginalPath;
            RefreshListItem(item);
        }

        private ListViewItem? FindItem(string path) => _allItems.Find(item =>
            string.Equals((item.Tag as FileEntry)?.Path, path, StringComparison.OrdinalIgnoreCase));

        private void RefreshItems(IEnumerable<string> paths)
        {
            var changed = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allItems.Where(item => item.Tag is FileEntry file && changed.Contains(file.Path)).ToList()) RefreshListItem(item);
        }

        private void ReportFailures(string title, IReadOnlyList<(string Path, string Error)> failures)
        {
            if (failures.Count == 0) return;

            string text = string.Join(Environment.NewLine, failures.Take(12).Select(item => $"• {Path.GetFileName(item.Path)}: {item.Error}"));
            if (failures.Count > 12) text += Environment.NewLine + string.Format(CultureInfo.CurrentCulture, Strings.CleanMore, failures.Count - 12);

            MessageBox.Show(this, text, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
