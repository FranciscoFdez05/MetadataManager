using System.Globalization;
using MetadataManager.Resources;
using MetadataManager.Services;

namespace MetadataManager
{
    public partial class MainForm
    {
        private async void OnCleanRequested(object? sender, EventArgs e) => await CleanSelectedAsync(null).ConfigureAwait(true);

        private async void OnSelectiveCleanRequested(object? sender, EventArgs e)
        {
            if (_isBusy) return;

            using var dialog = new SelectiveCleanForm(_settings.Profiles);
            var answer = dialog.ShowDialog(this);
            if (dialog.ProfilesChanged) SaveProfiles(dialog.Profiles);
            if (answer == DialogResult.OK) await CleanSelectedAsync(dialog.Kinds).ConfigureAwait(true);
        }

        /// <param name="kinds">Tipos de datos que se quitan; null los quita todos.</param>
        private async Task CleanSelectedAsync(IReadOnlySet<PrivacyKind>? kinds)
        {
            if (_isBusy) return;
            var paths = SelectedFilePaths();

            if (paths.Count == 0)
            {
                MessageBox.Show(this, Strings.MsgSelectFileToClean, Strings.TitleClean,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var options = _settings.ToCleanOptions();
            options.Kinds = kinds;
            if (!CleanPrompt.Confirm(this, paths.Count, options)) return;

            try
            {
                var token = await BeginOperationAsync(paths.Count).ConfigureAwait(true);
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusCleaning, Path.GetFileName(paths[0]), 0, paths.Count));

                int completed = 0;
                var progress = new Progress<CleanResult>(result =>
                {
                    if (!_isBusy) return;
                    statusProgress.Value = Math.Min(++completed, statusProgress.Maximum);
                    SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusCleaning, Path.GetFileName(result.Path), completed, paths.Count));
                });

                var results = await Task.Run(() => CleanBatch.RunAsync(paths, options, progress, token)).ConfigureAwait(true);

                _undo.Push(kinds is null ? Strings.TitleClean : Strings.TitleSelective, CleanBatch.BuildUndo(results));
                SetBusy(false, 0);
                RefreshItems(results.Select(result => result.Path));

                // En modo copia el archivo limpio es nuevo: se añade a la lista al terminar.
                var created = results
                    .Where(result => result.Success && !string.Equals(result.OutputPath, result.Path, StringComparison.OrdinalIgnoreCase))
                    .Select(result => result.OutputPath)
                    .ToList();

                if (created.Count > 0) await AddPathsAsync(created).ConfigureAwait(true);
                await LoadSelectedMetadataAsync().ConfigureAwait(true);

                // La recarga escribe su propio estado: el de la limpieza se pone al final.
                SetStatus(token.IsCancellationRequested
                    ? Strings.StatusCleanCancelled
                    : string.Format(CultureInfo.CurrentCulture, Strings.StatusCleanDone, CleanResultForm.Summarize(results)));

                if (results.Count == 0) return;
                using var report = new CleanResultForm(results);
                report.ShowDialog(this);
            }
            catch (Exception ex)
            {
                ShowError(Strings.ErrorClean, ex);
            }
            finally
            {
                if (_isBusy) SetBusy(false, 0);
            }
        }

        private void OnDetectExifToolRequested(object? sender, EventArgs e)
        {
            ExifTool.ResetCache();
            UpdateExifToolStatus();

            string? path = ExifTool.Locate();

            if (path is not null)
            {
                MessageBox.Show(this,
                    string.Format(CultureInfo.CurrentCulture, Strings.MsgExifToolFound, path),
                    Strings.TitleExifTool, MessageBoxButtons.OK, MessageBoxIcon.Information);

                _ = LoadSelectedMetadataAsync();
                return;
            }

            // Sin herramienta: se ofrece la descarga, y luego podrá conectarse a mano.
            var answer = MessageBox.Show(this, Strings.MsgExifToolDownload, Strings.TitleExifTool,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes) StartProcess("https://exiftool.org/");
        }

        /// <summary>
        /// Permite señalar a mano el ejecutable de ExifTool cuando no está en el PATH.
        /// La ruta se valida ejecutándolo y se recuerda entre sesiones.
        /// </summary>
        private void OnConnectExifToolRequested(object? sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Title = Strings.DialogSelectExifTool,
                Filter = Strings.FilterExifTool,
                CheckFileExists = true,
                InitialDirectory = GetExifToolFolder()
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            if (!ExifTool.TryConnect(dialog.FileName, out string detail))
            {
                MessageBox.Show(this,
                    string.Format(CultureInfo.CurrentCulture, Strings.MsgExifToolInvalid, detail),
                    Strings.TitleExifTool, MessageBoxButtons.OK, MessageBoxIcon.Error);

                UpdateExifToolStatus();
                return;
            }

            _settings.ExifToolPath = dialog.FileName;
            SettingsService.Save(_settings);
            UpdateExifToolStatus();

            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, Strings.MsgExifToolConnected, detail, dialog.FileName),
                Strings.TitleExifTool, MessageBoxButtons.OK, MessageBoxIcon.Information);

            // Con ExifTool disponible aparecen etiquetas editables: se recarga la vista.
            _ = LoadSelectedMetadataAsync();
        }

        private string GetExifToolFolder()
        {
            string? current = _settings.ExifToolPath ?? ExifTool.Locate();

            try
            {
                if (current is not null && File.Exists(current)) return Path.GetDirectoryName(current) ?? string.Empty;
            }
            catch (ArgumentException)
            {
                // Ruta inservible: se abre el diálogo en la carpeta por defecto.
            }

            return _settings.LastFolder ?? string.Empty;
        }
    }
}
