using System.Globalization;
using System.Reflection;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    public partial class MainForm
    {
        private readonly ToolStripMenuItem _menuCheckUpdates = new() { Name = "menuCheckUpdates" };
        private readonly StatusLink _statusUpdate = new() { Name = "statusUpdate", Visible = false };

        /// <summary>Sustituye a GitHub en las pruebas.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<CancellationToken, Task<Version?>> LatestVersionSource { get; set; } = token => UpdateChecker.GetLatestAsync(null, token);

        /// <summary>Sustituye a la detección y a la descarga en las pruebas.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<UpdateKind> UpdateKindSource { get; set; } = () => UpdateInstaller.Detect(Application.ExecutablePath);

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<Version, UpdateKind, IProgress<int>, CancellationToken, Task<PendingUpdate>> DownloadSource { get; set; } =
            (version, kind, progress, token) => UpdateInstaller.DownloadAsync(version, kind, Application.ExecutablePath, progress, null, token);

        /// <summary>Actualización que debe aplicar <see cref="Program"/> cuando la ventana ya se ha cerrado.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal PendingUpdate? PendingUpdate { get; private set; }

        private Version? _availableUpdate;

        private static Version CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);

        private void InitializeUpdates()
        {
            menuHelp.DropDownItems.Insert(0, _menuCheckUpdates);
            _menuCheckUpdates.Click += async (_, _) => await CheckUpdatesAsync().ConfigureAwait(true);

            statusStrip.Items.Insert(statusStrip.Items.IndexOf(statusExifTool), _statusUpdate);
            _statusUpdate.Click += async (_, _) =>
            {
                if (_availableUpdate is not null) await OfferUpdateAsync(_availableUpdate).ConfigureAwait(true);
            };
        }

        /// <summary>
        /// Consulta automática, como mucho una al día y solo si el usuario la ha activado. Si no hay
        /// conexión no se dice nada: nadie la ha pedido en ese momento.
        /// </summary>
        private async Task CheckUpdatesQuietlyAsync()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (!_settings.CheckUpdates || _settings.LastUpdateCheck == today) return;

            try
            {
                var latest = await LatestVersionSource(_closing.Token).ConfigureAwait(true);
                if (IsDisposed || _closing.IsCancellationRequested || latest is null) return;

                // Si hay una versión pendiente se vuelve a mirar en el próximo arranque, para que el aviso no desaparezca.
                if (UpdateChecker.IsNewer(latest, CurrentVersion)) ShowAvailableUpdate(latest);
                else _settings.LastUpdateCheck = today;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
            {
                System.Diagnostics.Debug.WriteLine("Actualizaciones: " + ex.Message);
            }
        }

        /// <summary>Consulta pedida desde el menú: siempre da una respuesta.</summary>
        private async Task CheckUpdatesAsync()
        {
            _menuCheckUpdates.Enabled = false;

            try
            {
                var latest = await LatestVersionSource(_closing.Token).ConfigureAwait(true);
                if (IsDisposed || _closing.IsCancellationRequested) return;

                if (latest is null)
                {
                    MessageBox.Show(this, Strings.UpdateUnknown, Strings.TitleUpdates, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!UpdateChecker.IsNewer(latest, CurrentVersion))
                {
                    MessageBox.Show(this, string.Format(CultureInfo.CurrentCulture, Strings.UpdateNone, ApplicationVersion),
                        Strings.TitleUpdates, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                ShowAvailableUpdate(latest);
                await OfferUpdateAsync(latest).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                // Se cierra la ventana.
            }
            catch (HttpRequestException ex)
            {
                if (!IsDisposed) ShowError(Strings.UpdateFailed, ex);
            }
            finally
            {
                if (!IsDisposed) _menuCheckUpdates.Enabled = true;
            }
        }

        /// <summary>Pregunta antes de descargar nada. Si esta copia no puede actualizarse sola, ofrece la página de descarga.</summary>
        private async Task OfferUpdateAsync(Version latest)
        {
            if (_isBusy) return;

            var kind = UpdateKindSource();
            string question = kind == UpdateKind.Manual ? Strings.UpdateAvailableQuestion : Strings.UpdateInstallQuestion;
            var answer = MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, question, latest.ToString(3), ApplicationVersion),
                Strings.TitleUpdates, MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if (answer != DialogResult.Yes) return;

            if (kind == UpdateKind.Manual) StartProcess(UpdateChecker.DownloadPage);
            else await InstallUpdateAsync(latest, kind).ConfigureAwait(true);
        }

        /// <summary>Descarga la versión nueva y cierra la ventana para que se pueda aplicar.</summary>
        internal async Task InstallUpdateAsync(Version latest, UpdateKind kind)
        {
            Exception? failure = null;

            try
            {
                var token = await BeginOperationAsync(100).ConfigureAwait(true);
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusUpdateDownloading, latest.ToString(3)));

                var progress = CreateProgress();
                var update = await Task.Run(() => DownloadSource(latest, kind, progress, token), token).ConfigureAwait(true);
                if (IsDisposed) return;

                token.ThrowIfCancellationRequested();
                PendingUpdate = update;
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed) SetStatus(Strings.StatusUpdateCancelled);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                failure = ex;
            }
            finally
            {
                if (_isBusy && !IsDisposed) SetBusy(false, 0);
            }

            if (IsDisposed) return;

            if (PendingUpdate is not null)
            {
                Close();
                return;
            }

            if (failure is null) return;

            SetStatus(Strings.UpdateInstallFailed);
            var answer = MessageBox.Show(this,
                $"{Strings.UpdateInstallFailed}:\n\n{failure.Message}\n\n{Strings.UpdateOpenPageQuestion}",
                Strings.TitleUpdates, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes) StartProcess(UpdateChecker.DownloadPage);
        }

        private void ShowAvailableUpdate(Version latest)
        {
            _availableUpdate = latest;
            _statusUpdate.Text = string.Format(CultureInfo.CurrentCulture, Strings.StatusUpdateAvailable, latest.ToString(3));
            _statusUpdate.ToolTipText = Strings.TipUpdateAvailable;
            _statusUpdate.Visible = true;
        }
    }
}
