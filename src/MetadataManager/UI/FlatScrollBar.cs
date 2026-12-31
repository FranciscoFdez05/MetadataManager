using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace MetadataManager.UI
{
    /// <summary>
    /// Barra de desplazamiento fina para una tabla. Se coloca encima de la de Windows, que sigue llevando
    /// la cuenta de la posición, y continúa los colores de la cabecera y del fondo.
    /// </summary>
    [DesignerCategory("Code")]
    internal sealed class FlatScrollBar : Control
    {
        private readonly DataGridView _grid;
        private readonly ScrollBar _native;
        private (int Value, int Maximum, int Page) _drawn;
        private int _wheel;
        private int? _grip;
        private bool _hover;

        private FlatScrollBar(DataGridView grid, ScrollBar native)
        {
            _grid = grid;
            _native = native;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        /// <summary>Hay que llamarlo antes que a <see cref="RoundedCorners.Attach"/>, cuyas esquinas van por encima.</summary>
        public static void Attach(DataGridView grid)
        {
            if (grid.Parent is not { } parent) throw new ArgumentException("La tabla no tiene contenedor.", nameof(grid));

            var native = grid.Controls.OfType<VScrollBar>().Single();
            var bar = new FlatScrollBar(grid, native);
            parent.Controls.Add(bar);
            bar.BringToFront();

            native.VisibleChanged += (_, _) => bar.Place();
            native.SizeChanged += (_, _) => bar.Place();
            native.LocationChanged += (_, _) => bar.Place();
            grid.LocationChanged += (_, _) => bar.Place();
            grid.Scroll += (_, _) => bar.Track();
            grid.Paint += (_, _) => bar.Track();
            bar.Place();
        }

        private int HeaderHeight => _grid.ColumnHeadersVisible ? _grid.ColumnHeadersHeight : 0;

        /// <summary>Con contraste alto se deja a la vista la barra de Windows.</summary>
        private void Place()
        {
            Bounds = new Rectangle(_grid.Left + _native.Left, _grid.Top + _native.Top, _native.Width, _native.Height);
            Visible = _native.Visible && !SystemInformation.HighContrast;
        }

        private void Track()
        {
            if (_drawn != (_native.Value, _native.Maximum, _native.LargeChange)) Invalidate();
        }

        private Rectangle Thumb
        {
            get
            {
                int margin = LogicalToDeviceUnits(4), top = HeaderHeight + margin, length = Height - top - margin;
                int total = _native.Maximum - _native.Minimum + 1, page = _native.LargeChange;
                if (length <= 0 || total <= page) return Rectangle.Empty;

                int size = Math.Min(length, Math.Max(LogicalToDeviceUnits(28), (int)((long)length * page / total)));
                int offset = (int)((long)(length - size) * (_native.Value - _native.Minimum) / (total - page));
                int width = LogicalToDeviceUnits(_hover || _grip is not null ? 8 : 6);
                return new Rectangle((Width - width) / 2, top + Math.Min(offset, length - size), width, size);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            _drawn = (_native.Value, _native.Maximum, _native.LargeChange);
            e.Graphics.Clear(Palette.Surface);
            using (var header = new SolidBrush(Palette.HeaderBack)) e.Graphics.FillRectangle(header, 0, 0, Width, HeaderHeight);

            var thumb = Thumb;
            if (thumb.IsEmpty) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            Color color = _hover || _grip is not null ? Palette.StrongBorder : Palette.Mix(Palette.Surface, Palette.StrongBorder, 0.6f);
            using var brush = new SolidBrush(color);
            e.Graphics.FillRoundedRectangle(brush, thumb, new Size(thumb.Width, thumb.Width));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var thumb = Thumb;
            if (e.Button != MouseButtons.Left || thumb.IsEmpty || e.Y < HeaderHeight) return;

            if (e.Y >= thumb.Top && e.Y < thumb.Bottom) _grip = e.Y - thumb.Top;
            else ScrollRows(e.Y < thumb.Top ? -PageRows : PageRows);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_grip is not { } grip) return;

            int margin = LogicalToDeviceUnits(4), top = HeaderHeight + margin, room = Height - top - margin - Thumb.Height;
            if (room <= 0) return;
            float part = Math.Clamp((e.Y - grip - top) / (float)room, 0, 1);
            GoToRow((int)Math.Round(part * LastFirstRow));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _grip = null;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture) return;
            _grip = null;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int lines = SystemInformation.MouseWheelScrollLines;

            // Los paneles táctiles envían fracciones de paso: se acumulan hasta completar uno.
            _wheel += e.Delta;
            int steps = _wheel / SystemInformation.MouseWheelScrollDelta;
            _wheel -= steps * SystemInformation.MouseWheelScrollDelta;
            if (steps != 0) ScrollRows(-steps * (lines < 0 ? PageRows : lines));
        }

        private int PageRows => Math.Max(1, _grid.DisplayedRowCount(includePartialRow: false));

        /// <summary>Primera fila visible cuando la tabla está al final.</summary>
        private int LastFirstRow => Math.Max(0, _grid.RowCount - PageRows);

        private void ScrollRows(int rows) => GoToRow(_grid.FirstDisplayedScrollingRowIndex + rows);

        private void GoToRow(int row)
        {
            if (_grid.RowCount == 0 || !_grid.Enabled) return;
            row = Math.Clamp(row, 0, LastFirstRow);
            if (row != _grid.FirstDisplayedScrollingRowIndex) _grid.FirstDisplayedScrollingRowIndex = row;
        }
    }
}
