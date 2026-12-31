using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MetadataManager.UI
{
    /// <summary>Lleva un cambio de tema a una ventana que ya está abierta.</summary>
    internal static class ThemeSwitch
    {
        private const int ImmersiveDarkMode = 20;   // DWMWA_USE_IMMERSIVE_DARK_MODE
        private const int CaptionColor = 35;        // DWMWA_CAPTION_COLOR, desde Windows 11; antes se ignora
        private const int DefaultCaptionColor = -1;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RecreateHandle")]
        private static extern void RecreateHandle(Control control);

        /// <summary>
        /// Windows Forms solo elige el tema de un control nativo al crearlo: los que tienen partes dibujadas
        /// por Windows se vuelven a crear y conservan su contenido. La ventana no, para que no parpadee.
        /// </summary>
        public static void Refresh(Form form)
        {
            if (!form.IsHandleCreated) return;

            StyleTitleBar(form);
            RefreshChildren(form);
            form.Invalidate(invalidateChildren: true);
        }

        /// <summary>La barra de título continúa el fondo de la ventana.</summary>
        public static void StyleTitleBar(Form form)
        {
            int dark = Application.IsDarkModeEnabled ? 1 : 0;
            int caption = SystemInformation.HighContrast ? DefaultCaptionColor : ColorTranslator.ToWin32(Palette.Chrome);
            _ = DwmSetWindowAttribute(form.Handle, ImmersiveDarkMode, ref dark, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, CaptionColor, ref caption, sizeof(int));
        }

        private static void RefreshChildren(Control parent)
        {
            foreach (var control in parent.Controls.Cast<Control>().ToArray())
            {
                RefreshChildren(control);
                if (control.IsHandleCreated && control is ListView or ScrollBar or TextBoxBase or ComboBox or ProgressBar) RecreateHandle(control);
            }
        }
    }
}
