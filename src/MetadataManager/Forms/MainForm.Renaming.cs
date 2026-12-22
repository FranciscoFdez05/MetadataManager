using System.Globalization;
using MetadataManager.Models;
using MetadataManager.Resources;
using MetadataManager.Services;

namespace MetadataManager
{
    public partial class MainForm
    {
        /// <summary>Renombra los archivos seleccionados con un patrón, tras mostrar el resultado previsto.</summary>
        private async void OnBatchRenameRequested(object? sender, EventArgs e)
        {
            if (_isBusy) return;

            var items = SelectedItems
                .Where(item => item.Tag is FileEntry { IsFile: true, Exists: true })
                .ToDictionary(item => ((FileEntry)item.Tag!).Path, StringComparer.OrdinalIgnoreCase);

            if (items.Count == 0)
            {
                SetStatus(Strings.StatusNothingSelected);
                return;
            }

            IReadOnlyList<RenameResult> results;
            var token = await BeginOperationAsync(items.Count).ConfigureAwait(true);
            SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusRenaming, items.Count));

            try
            {
                string[] paths = items.Keys.ToArray();
                var sources = await Task.Run(() => BatchRenamer.Read(paths, token), token).ConfigureAwait(true);

                using var dialog = new RenameForm(sources, _settings.RenamePattern);
                UseWaitCursor = false;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    _ = LoadSelectedMetadataAsync();
                    return;
                }

                UseWaitCursor = true;
                _settings.RenamePattern = dialog.Pattern;
                var plan = dialog.Plan;

                var progress = CreateProgress();
                results = await Task.Run(() => BatchRenamer.Apply(plan, progress, token)).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                _ = LoadSelectedMetadataAsync();
                return;
            }
            catch (Exception ex)
            {
                ShowError(Strings.ErrorRename, ex);
                return;
            }
            finally
            {
                SetBusy(false, 0);
            }

            foreach (var result in results.Where(result => result.Error is null))
            {
                if (!items.TryGetValue(result.Step.Source, out var item) || item.Tag is not FileEntry file) continue;

                file.Path = result.Step.Destination;
                RefreshListItem(item);
            }

            _undo.Push(Strings.TitleRename, results
                .Where(result => result.Error is null)
                .Select(result => new UndoRename(result.Step.Destination, result.Step.Source)));
            UpdateCommandStates();

            await LoadSelectedMetadataAsync().ConfigureAwait(true);

            var failed = results.Where(result => result.Error is not null).ToList();
            SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusRenamed, results.Count - failed.Count, failed.Count));

            ReportFailures(Strings.TitleRename, failed.Select(result => (result.Step.Source, result.Error!)).ToList());
        }
    }
}
