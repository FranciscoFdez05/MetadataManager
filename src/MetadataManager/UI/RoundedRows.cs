using System.Drawing.Drawing2D;

namespace MetadataManager.UI
{
    /// <summary>
    /// Dibuja las filas de la tabla de metadatos: las categorías como bandas de lado a lado con su flecha,
    /// un lápiz en los valores que se pueden editar y la fila elegida con las esquinas redondeadas.
    /// </summary>
    internal static class RoundedRows
    {
        private const int Radius = 8, ArrowSpace = 22, PencilSpace = 30, PencilSize = 12;

        /// <summary>Solo hace falta llamarlo una vez por tabla.</summary>
        public static void Attach(DataGridView grid) => grid.CellPainting += OnCellPainting;

        private static void OnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.Graphics is not { } graphics || e.CellStyle is not { } style) return;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            int radius = grid.LogicalToDeviceUnits(Radius);
            var bounds = e.CellBounds;
            var row = grid.Rows[e.RowIndex];
            var cell = row.Cells[e.ColumnIndex];
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color back = row.HasDefaultCellStyle && !row.DefaultCellStyle.BackColor.IsEmpty ? row.DefaultCellStyle.BackColor : grid.BackgroundColor;

            using (var brush = new SolidBrush(back)) graphics.FillRectangle(brush, bounds);

            // La última línea de píxeles es la de separación entre filas.
            using (var brush = new SolidBrush(grid.GridColor)) graphics.FillRectangle(brush, bounds.Left, bounds.Bottom - 1, bounds.Width, 1);

            if (selected)
            {
                // La forma continúa en las celdas vecinas; el recorte oculta esas esquinas.
                int left = e.ColumnIndex > 0 ? radius : 0, right = e.ColumnIndex < grid.ColumnCount - 1 ? radius : 0;
                var shape = Rectangle.FromLTRB(bounds.Left - left, bounds.Top, bounds.Right + right, bounds.Bottom - 1);

                var state = graphics.Save();
                graphics.SetClip(bounds, CombineMode.Intersect);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                using (var brush = new SolidBrush(style.SelectionBackColor)) graphics.FillRoundedRectangle(brush, shape, new Size(radius * 2, radius * 2));
                graphics.Restore(state);
            }

            var padding = style.Padding;
            float middle = bounds.Top + (bounds.Height - 1) / 2f;

            if (cell is CategoryCell category)
            {
                float scale = grid.DeviceDpi / 96f;
                var center = new PointF(bounds.Left + grid.LogicalToDeviceUnits(ArrowSpace) / 2f + scale, middle);
                FlatPaint.Arrow(graphics, center, scale, selected ? style.SelectionForeColor : style.ForeColor, category.Collapsed);
                style.Padding = new Padding(grid.LogicalToDeviceUnits(ArrowSpace), padding.Top, padding.Right, padding.Bottom);
            }
            else if (!cell.ReadOnly)
            {
                int space = grid.LogicalToDeviceUnits(PencilSpace), size = grid.LogicalToDeviceUnits(PencilSize);
                var icon = Glyphs.Get(Glyph.Edit, size, selected ? style.SelectionForeColor : Palette.StrongBorder);
                graphics.DrawImage(icon, new Rectangle(bounds.Right - (space + icon.Width) / 2, (int)(middle - icon.Height / 2f), icon.Width, icon.Height));
                style.Padding = new Padding(padding.Left, padding.Top, space, padding.Bottom);
            }

            e.Paint(e.ClipBounds, DataGridViewPaintParts.ContentForeground | DataGridViewPaintParts.ErrorIcon | DataGridViewPaintParts.Focus);
            e.Handled = true;
        }
    }
}
