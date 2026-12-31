using System.Runtime.InteropServices;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>
    /// Vista previa ampliada en una ventana propia y redimensionable. Muestra enseguida la miniatura
    /// que ya había en pantalla y la sustituye por una versión de más resolución cuando está lista.
    /// </summary>
    internal sealed class PreviewForm : Form
    {
        private const int MaxSize = 2048;

        private readonly PictureBox _picture = new() { AccessibleName = Strings.AccessiblePreview, Dock = DockStyle.Fill };
        private readonly CancellationTokenSource _cancellation = new();
        private readonly string _path;
        private readonly bool _allowExecutable;
        private readonly RotateFlipType _rotation;
        private Image _image;

        /// <param name="initial">Miniatura actual, ya girada. La ventana se queda con ella y la libera.</param>
        /// <param name="rotation">Giro elegido por el usuario, que se aplica también a la versión grande.</param>
        public PreviewForm(string path, Image initial, RotateFlipType rotation, bool allowExecutable)
        {
            _path = path;
            _image = initial;
            _rotation = rotation;
            _allowExecutable = allowExecutable;

            Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.TitlePreview, Path.GetFileName(path));
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(LogicalToDeviceUnits(900), LogicalToDeviceUnits(650));
            MinimumSize = new Size(320, 240);
            KeyPreview = true;
            ShowInTaskbar = false;
            MinimizeBox = false;
            FlatDialog.Attach(this);

            _picture.Resize += (_, _) => UpdateSizeMode();
            Controls.Add(_picture);
            ShowImage(initial);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CancellationToken token = _cancellation.Token;

            try
            {
                var result = await Task
                    .Run(() => PreviewService.Create(_path, MaxSize, _allowExecutable, token), token)
                    .ConfigureAwait(true);

                if (token.IsCancellationRequested || result.Image is not Image larger || larger.Width * larger.Height <= _image.Width * _image.Height)
                {
                    result.Dispose();
                    return;
                }

                larger.RotateFlip(_rotation);
                ShowImage(larger);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException or ExternalException)
            {
                // Se cerró la ventana o el archivo ya no está: se queda la miniatura inicial.
            }
        }

        private void ShowImage(Image image)
        {
            var previous = _image;
            _image = image;
            _picture.Image = image;
            UpdateSizeMode();
            if (!ReferenceEquals(previous, image)) previous.Dispose();
        }

        /// <summary>Una imagen más pequeña que la ventana se centra: ampliarla solo la dejaría borrosa.</summary>
        private void UpdateSizeMode() => _picture.SizeMode = MainForm.ChooseSizeMode(_image, _picture.ClientSize);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            else base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _cancellation.Cancel();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cancellation.Cancel();
                _picture.Image = null;
                _image.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
