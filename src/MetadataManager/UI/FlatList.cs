using System.Runtime.InteropServices;

namespace MetadataManager.UI
{
    /// <summary>
    /// Da a una lista en modo detalle el mismo aspecto que la tabla de metadatos. Las filas y el fondo se
    /// pintan aquí porque el tema oscuro de Windows añade líneas verticales que no se pueden desactivar.
    /// </summary>
    internal sealed class FlatList : NativeWindow
    {
        private const int WmPaint = 0x000F;
        private const int LvmGetHeader = 0x1000 + 31;
        private const int RowHeight = 23;

        private readonly ListView _list;
        private readonly HeaderWindow _header;

        /// <summary>El alto de fila de una lista solo se puede cambiar con el tamaño de sus iconos.</summary>
        private readonly ImageList _rowHeight = new();

        private FlatList(ListView list)
        {
            _list = list;
            _header = new HeaderWindow(list);
            SetRowHeight();

            list.OwnerDraw = true;
            list.GridLines = false;
            list.SmallImageList = _rowHeight;
            list.DrawColumnHeader += OnDrawColumnHeader;
            list.DrawSubItem += OnDrawSubItem;
            list.DpiChangedAfterParent += (_, _) => SetRowHeight();
            list.HandleCreated += (_, _) => AttachHandles();
            list.HandleDestroyed += (_, _) => { ReleaseHandle(); _header.ReleaseHandle(); };
            list.Disposed += (_, _) => _rowHeight.Dispose();
            if (list.IsHandleCreated) AttachHandles();
        }

        /// <summary>Solo hace falta llamarlo una vez por lista.</summary>
        public static void Attach(ListView list) => _ = new FlatList(list);

        private void AttachHandles()
        {
            AssignHandle(_list.Handle);
            IntPtr header = SendMessage(_list.Handle, LvmGetHeader, IntPtr.Zero, IntPtr.Zero);
            if (header != IntPtr.Zero) _header.AssignHandle(header);
        }

        /// <summary>Prolonga la cabecera más allá de la última columna, donde Windows no avisa para pintarla.</summary>
        private sealed class HeaderWindow : NativeWindow
        {
            private readonly ListView _list;

            public HeaderWindow(ListView list) => _list = list;

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != WmPaint || !GetClientRect(m.HWnd, out var area)) return;

                int left = _list.Columns.Cast<ColumnHeader>().Sum(column => column.Width);
                if (left >= area.Right) return;

                using var graphics = Graphics.FromHwnd(m.HWnd);
                using var brush = new SolidBrush(Palette.HeaderBack);
                graphics.FillRectangle(brush, left, 0, area.Right - left, area.Bottom);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out NativeRectangle rectangle);

        private void SetRowHeight() => _rowHeight.ImageSize = new Size(1, _list.LogicalToDeviceUnits(RowHeight));

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WmPaint && Application.IsDarkModeEnabled) CoverColumnLines(m.HWnd);
        }

        /// <summary>Las filas ya tapan las líneas verticales de Windows; falta la zona vacía que queda debajo.</summary>
        private void CoverColumnLines(IntPtr window)
        {
            int top = 0;
            if (_list.Items.Count > 0) top = _list.GetItemRect(_list.Items.Count - 1).Bottom;
            else if (GetClientRect(SendMessage(window, LvmGetHeader, IntPtr.Zero, IntPtr.Zero), out var header)) top = header.Bottom;

            var client = _list.ClientRectangle;
            if (top >= client.Bottom) return;

            using var graphics = Graphics.FromHwnd(window);
            using var brush = new SolidBrush(_list.BackColor);
            graphics.FillRectangle(brush, 0, top, client.Width, client.Bottom - top);
        }

        private void OnDrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var back = new SolidBrush(Palette.HeaderBack)) e.Graphics.FillRectangle(back, e.Bounds);
            DrawText(e.Graphics, e.Header?.Text, e.Bounds, e.Header, Palette.SecondaryText);
        }

        private void OnDrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
        {
            if (e.Item is not { } item || e.SubItem is not { } cell || e.Header is null) return;

            // Los límites de la primera celda que da Windows Forms son los de toda la fila.
            var bounds = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Header.Width, e.Bounds.Height);
            bool selected = item.Selected;

            using (var back = new SolidBrush(selected ? Palette.SelectionBack : _list.BackColor)) e.Graphics.FillRectangle(back, bounds);

            Color color = !_list.Enabled ? Palette.DisabledText : selected ? Palette.SelectionText : item.UseItemStyleForSubItems ? item.ForeColor : cell.ForeColor;
            DrawText(e.Graphics, cell.Text, bounds, e.Header, color);

            // Marca de la fila con el foco del teclado, que puede no ser una de las seleccionadas.
            if (!_list.Focused || !item.Focused) return;

            using var pen = new Pen(Palette.Accent);
            e.Graphics.DrawLine(pen, bounds.Left, bounds.Top, bounds.Right - 1, bounds.Top);
            e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
            if (e.ColumnIndex == 0) e.Graphics.DrawLine(pen, bounds.Left, bounds.Top, bounds.Left, bounds.Bottom - 1);
            if (e.ColumnIndex == _list.Columns.Count - 1) e.Graphics.DrawLine(pen, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom - 1);
        }

        private void DrawText(Graphics graphics, string? text, Rectangle bounds, ColumnHeader? header, Color color)
        {
            var alignment = header?.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
            TextRenderer.DrawText(graphics, text, _list.Font, Rectangle.Inflate(bounds, -_list.LogicalToDeviceUnits(4), 0), color,
                alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
