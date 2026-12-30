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

        private static Version CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);

        private void InitializeUpdates()
        {
            menuHelp.DropDownItems.Insert(0, _menuCheckUpdates);
            _menuCheckUpdates.Click += async (_, _) => await CheckUpdatesAsync().ConfigureAwait(true);

            statusStrip.Items.Insert(statusStrip.Items.IndexOf(statusExifTool), _statusUpdate);
            _statusUpdate.LinkColor = Palette.Link;
            _statusCancel.LinkColor = Palette.Link;
            _statusUpdate.Click += (_, _) => StartProcess(UpdateChecker.DownloadPage);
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
                var answer = MessageBox.Show(this,
                    string.Format(CultureInfo.CurrentCulture, Strings.UpdateAvailableQuestion, latest.ToString(3), ApplicationVersion),
                    Strings.TitleUpdates, MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                if (answer == DialogResult.Yes) StartProcess(UpdateChecker.DownloadPage);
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

        private void ShowAvailableUpdate(Version latest)
        {
            _statusUpdate.Text = string.Format(CultureInfo.CurrentCulture, Strings.StatusUpdateAvailable, latest.ToString(3));
            _statusUpdate.ToolTipText = UpdateChecker.DownloadPage;
            _statusUpdate.Visible = true;
        }
    }
}
