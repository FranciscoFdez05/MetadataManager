using System.Runtime.InteropServices;

namespace MetadataManager.UI
{
    /// <summary>
    /// Pinta el borde de un cuadro de texto, o un desplegable cerrado completo, igual en reposo, con el ratón
    /// encima y con el foco. Windows Forms cambia de aspecto en cada caso y deja el elegido resaltado en azul.
    /// </summary>
    internal sealed class FlatField : NativeWindow
    {
        private const int WmPaint = 0x000F;
        private const int WmNcPaint = 0x0085;

        private readonly Control _control;
        private bool _hover;

        private FlatField(Control control)
        {
            _control = control;
            control.HandleCreated += (_, _) => AssignHandle(control.Handle);
            control.HandleDestroyed += (_, _) => ReleaseHandle();
            control.MouseEnter += (_, _) => SetHover(true);
            control.MouseLeave += (_, _) => SetHover(false);
            control.GotFocus += (_, _) => Redraw();
            control.LostFocus += (_, _) => Redraw();
            if (control.IsHandleCreated) AssignHandle(control.Handle);
        }

        public static void Attach(ComboBox combo)
        {
            FlatDropDown.Attach(combo);
            _ = new FlatField(combo);
        }

        internal const TextFormatFlags TextStyle = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        /// <param name="textBox">Con <see cref="BorderStyle.FixedSingle"/>.</param>
        public static void Attach(TextBox textBox) => _ = new FlatField(textBox);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr context);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr window, IntPtr rectangle, IntPtr region, uint flags);

        private void SetHover(bool hover)
        {
            _hover = hover;
            Redraw();
        }

        private void Redraw()
        {
            const uint invalidate = 0x1, frame = 0x400;
            if (_control.IsHandleCreated) _ = RedrawWindow(_control.Handle, IntPtr.Zero, IntPtr.Zero, invalidate | frame);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (_control is ComboBox combo ? m.Msg != WmPaint : m.Msg is not (WmPaint or WmNcPaint)) return;

            IntPtr context = GetWindowDC(m.HWnd);
            if (context == IntPtr.Zero) return;

            try
            {
                using var graphics = Graphics.FromHdc(context);
                var bounds = new Rectangle(0, 0, _control.Width, _control.Height);
                Color border = _control.ContainsFocus ? Palette.Accent : _hover && _control.Enabled ? Palette.StrongBorder : Palette.Border;

                if (_control is ComboBox box)
                {
                    DrawCombo(graphics, box, bounds, border);
                    return;
                }

                using var pen = new Pen(border);
                graphics.DrawRectangle(pen, 0, 0, bounds.Width - 1, bounds.Height - 1);

                // Sin el píxel de cada esquina, el borde acompaña a los campos redondeados.
                using var corner = new SolidBrush(_control.Parent?.BackColor ?? Palette.Chrome);
                foreach (int x in new[] { 0, bounds.Width - 1 })
                {
                    foreach (int y in new[] { 0, bounds.Height - 1 }) graphics.FillRectangle(corner, x, y, 1, 1);
                }
            }
            finally
            {
                _ = ReleaseDC(m.HWnd, context);
            }
        }

        private static void DrawCombo(Graphics graphics, ComboBox combo, Rectangle bounds, Color border)
        {
            bool editable = combo.DropDownStyle != ComboBoxStyle.DropDownList;

            if (editable)
            {
                // El texto lo pinta el cuadro de edición que lleva dentro: no hay que taparlo.
                var info = new FlatDropDown.ComboInfo { Size = Marshal.SizeOf<FlatDropDown.ComboInfo>() };
                if (FlatDropDown.GetComboBoxInfo(combo.Handle, ref info)) graphics.ExcludeClip(Rectangle.FromLTRB(info.ItemLeft, info.ItemTop, info.ItemRight, info.ItemBottom));
            }

            using (var outside = new SolidBrush(combo.Parent?.BackColor ?? Palette.Chrome)) graphics.FillRectangle(outside, bounds);
            FlatPaint.Box(graphics, combo, bounds, Palette.Surface, border);

            Color color = combo.Enabled ? Palette.Text : Palette.DisabledText;
            int arrowArea = combo.LogicalToDeviceUnits(24), margin = combo.LogicalToDeviceUnits(8);

            if (!editable)
            {
                TextRenderer.DrawText(graphics, combo.Text, combo.Font, new Rectangle(margin, 0, bounds.Width - arrowArea - margin, bounds.Height), color, TextStyle);
            }

            FlatPaint.Arrow(graphics, new PointF(bounds.Width - arrowArea / 2f, bounds.Height / 2f), combo.DeviceDpi / 96f, combo.Enabled ? Palette.SecondaryText : color);
        }
    }
}
