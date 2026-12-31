using System.Runtime.InteropServices;

namespace MetadataManager.UI
{
    /// <summary>
    /// Lista de un desplegable con el aspecto de las tarjetas: separada del campo, con margen, esquinas redondeadas
    /// y una marca en el valor elegido. Sigue siendo la de Windows, con su teclado y su accesibilidad.
    /// </summary>
    internal sealed class FlatDropDown : NativeWindow
    {
        private const int RowHeight = 28, Inset = 4, Gap = 4, TextMargin = 8, CheckArea = 26;
        private const int MaxRows = 12;

        private readonly ComboBox _combo;
        private int _chosen = -1;
        private bool _rounded;

        private FlatDropDown(ComboBox combo)
        {
            _combo = combo;
            combo.DrawItem += OnDrawItem;
            combo.DropDown += (_, _) => Prepare();
            combo.SelectedIndexChanged += (_, _) => FollowKeyboard();
        }

        public static void Attach(ComboBox combo)
        {
            // El campo editable conserva la altura de su letra: el cuadro de edición no centra el texto.
            int height = combo.DropDownStyle == ComboBoxStyle.DropDownList ? combo.LogicalToDeviceUnits(20) : combo.Font.Height;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.ItemHeight = height;
            combo.IntegralHeight = false;
            _ = new FlatDropDown(combo);
        }

        private int Scale(int value) => _combo.LogicalToDeviceUnits(value);

        /// <summary>Se ejecuta antes de mostrarse la lista. La ventana de la lista cambia si se recrea el control.</summary>
        private void Prepare()
        {
            // Con el ratón sobre la lista, SelectedIndex sigue a la fila resaltada: hay que recordar la elegida.
            _chosen = _combo.SelectedIndex;

            var info = new ComboInfo { Size = Marshal.SizeOf<ComboInfo>() };
            if (!GetComboBoxInfo(_combo.Handle, ref info) || info.List == IntPtr.Zero) return;

            _ = SendMessage(_combo.Handle, SetItemHeight, 0, Scale(RowHeight));
            int rows = Math.Clamp(_combo.Items.Count, 1, MaxRows);
            _combo.DropDownHeight = rows * Scale(RowHeight) + 2 * (Scale(Inset) + SystemInformation.BorderSize.Height);

            int text = _combo.Items.Cast<object>().Select(item => TextRenderer.MeasureText(_combo.GetItemText(item), _combo.Font).Width).DefaultIfEmpty().Max();
            int scrollBar = _combo.Items.Count > MaxRows ? SystemInformation.VerticalScrollBarWidth : 0;
            _combo.DropDownWidth = Math.Max(_combo.Width, text + Scale(TextMargin + CheckArea + 2 * Inset) + scrollBar);

            if (Handle != info.List)
            {
                if (Handle != IntPtr.Zero) ReleaseHandle();
                AssignHandle(info.List);
            }

            // Windows 10 no redondea ventanas: allí el borde lo pinta PaintFrame.
            int corners = 2, border = ColorTranslator.ToWin32(Palette.Border);
            _rounded = DwmSetWindowAttribute(Handle, CornerPreference, ref corners, sizeof(int)) == 0
                && DwmSetWindowAttribute(Handle, BorderColor, ref border, sizeof(int)) == 0;

            _ = SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged);
        }

        /// <summary>Las flechas cambian el valor sin cerrar la lista: la marca pasa a la fila nueva.</summary>
        private void FollowKeyboard()
        {
            _chosen = _combo.SelectedIndex;
            if (Handle != IntPtr.Zero) _ = InvalidateRect(Handle, IntPtr.Zero, false);
        }

        private void OnDrawItem(object? sender, DrawItemEventArgs e)
        {
            using (var back = new SolidBrush(Palette.Card)) e.Graphics.FillRectangle(back, e.Bounds);
            if (e.Index < 0 || e.Index >= _combo.Items.Count) return;

            bool field = (e.State & DrawItemState.ComboBoxEdit) != 0;   // el campo cerrado lo termina FlatField
            bool hover = !field && (e.State & DrawItemState.Selected) != 0;
            if (hover) FlatPaint.Box(e.Graphics, _combo, e.Bounds, Palette.Hover, Palette.Hover, 4);

            Color color = hover ? Palette.HoverText : Palette.Text;
            int margin = Scale(TextMargin), check = Scale(CheckArea);
            var text = new Rectangle(e.Bounds.X + margin, e.Bounds.Y, e.Bounds.Width - margin - check, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, _combo.GetItemText(_combo.Items[e.Index]), _combo.Font, text, color, FlatField.TextStyle);

            if (field || e.Index != _chosen) return;

            var center = new PointF(e.Bounds.Right - check / 2f, e.Bounds.Y + e.Bounds.Height / 2f);
            FlatPaint.Check(e.Graphics, center, _combo.DeviceDpi / 96f, SystemInformation.HighContrast ? color : Palette.Link);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmWindowPosChanging) Place(m.LParam);

            base.WndProc(ref m);

            switch (m.Msg)
            {
                case WmNcCalcSize:
                    var client = Marshal.PtrToStructure<Rect>(m.LParam);
                    int inset = Scale(Inset);
                    client.Left += inset;
                    client.Top += inset;
                    client.Right -= inset;
                    client.Bottom -= inset;
                    Marshal.StructureToPtr(client, m.LParam, false);
                    break;

                case WmNcPaint:
                    IntPtr context = GetWindowDC(m.HWnd);
                    if (context == IntPtr.Zero) break;
                    PaintFrame(context);
                    _ = ReleaseDC(m.HWnd, context);
                    break;

                case WmPrint:   // la animación de apertura no usa WM_NCPAINT
                    PaintFrame(m.WParam);
                    break;
            }
        }

        /// <summary>Debajo del campo, o encima si no cabe, sin salirse de la pantalla.</summary>
        private void Place(IntPtr data)
        {
            var position = Marshal.PtrToStructure<WindowPos>(data);
            if ((position.Flags & (NoSize | NoMove)) == (NoSize | NoMove)) return;

            var field = _combo.RectangleToScreen(_combo.ClientRectangle);
            var screen = Screen.FromRectangle(field).WorkingArea;
            int gap = Scale(Gap), height = _combo.DropDownHeight, width = _combo.DropDownWidth;
            bool above = field.Bottom + gap + height > screen.Bottom && field.Top - gap - height >= screen.Top;

            position.X = Math.Max(screen.Left, Math.Min(field.Left, screen.Right - width));
            position.Y = above ? field.Top - gap - height : field.Bottom + gap;
            position.Width = width;
            position.Height = height;
            position.Flags &= ~(NoSize | NoMove);
            Marshal.StructureToPtr(position, data, false);
        }

        private void PaintFrame(IntPtr context)
        {
            if (!GetWindowRect(Handle, out var window)) return;

            int width = window.Right - window.Left, height = window.Bottom - window.Top;
            int edge = Scale(Inset) + SystemInformation.BorderSize.Width;
            bool scrollBar = _combo.Items.Count > MaxRows;

            using var graphics = Graphics.FromHdc(context);
            using var back = new SolidBrush(Palette.Card);
            graphics.FillRectangle(back, 0, 0, width, edge);
            graphics.FillRectangle(back, 0, height - edge, width, edge);
            graphics.FillRectangle(back, 0, 0, edge, height);
            if (!scrollBar) graphics.FillRectangle(back, width - edge, 0, edge, height);

            if (_rounded) return;
            using var pen = new Pen(Palette.Border);
            graphics.DrawRectangle(pen, 0, 0, width - 1, height - 1);
        }

        private const int WmNcCalcSize = 0x0083, WmNcPaint = 0x0085, WmWindowPosChanging = 0x0046, WmPrint = 0x0317;
        private const int SetItemHeight = 0x0153;                       // CB_SETITEMHEIGHT
        private const int CornerPreference = 33, BorderColor = 34;      // DWMWA_*, desde Windows 11
        private const uint NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoActivate = 0x10, FrameChanged = 0x20;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowPos
        {
            public IntPtr Window, InsertAfter;
            public int X, Y, Width, Height;
            public uint Flags;
        }

        /// <summary>COMBOBOXINFO.</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct ComboInfo
        {
            public int Size;
            public int ItemLeft, ItemTop, ItemRight, ItemBottom;
            public int ButtonLeft, ButtonTop, ButtonRight, ButtonBottom;
            public int ButtonState;
            public IntPtr Combo, Item, List;
        }

        [DllImport("user32.dll")]
        internal static extern bool GetComboBoxInfo(IntPtr combo, ref ComboInfo info);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr window, int message, nint wParam, nint lParam);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr window, IntPtr rectangle, bool erase);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Rect bounds);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr context);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}