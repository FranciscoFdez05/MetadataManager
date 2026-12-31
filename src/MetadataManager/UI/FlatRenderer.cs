using System.Drawing.Imaging;

namespace MetadataManager.UI
{
    /// <summary>
    /// Dibuja menús y barras planos con los colores de <see cref="Palette"/>. Los consulta al pintar,
    /// así que un cambio de tema solo necesita repintar.
    /// </summary>
    internal sealed class FlatRenderer : ToolStripProfessionalRenderer
    {
        private const float DisabledOpacity = 0.4f;

        /// <summary>Botón de la acción más importante, relleno con el color de acento.</summary>
        public ToolStripItem? Primary { get; init; }

        public FlatRenderer() => RoundedEdges = false;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.ToolStrip is ToolStripDropDown ? Palette.Card : Palette.Chrome);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Palette.Border);
            if (e.ToolStrip is StatusStrip) e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
            if (e.ToolStrip is not ToolStripDropDown) return;

            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            // Sin franja lateral: el menú tiene un único fondo.
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            var (back, border, _) = FlatPaint.ButtonColors(item == Primary, item.Enabled, item.Selected, item.Pressed);
            FlatPaint.Box(e.Graphics, new Rectangle(Point.Empty, item.Size), back, border, FlatPaint.Radius * (item.Owner?.DeviceDpi ?? 96) / 96f);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) => DrawHighlight(e);

        private static void DrawHighlight(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            bool open = item is ToolStripMenuItem { DropDown.Visible: true };
            if (!item.Enabled || !(item.Selected || item.Pressed || open)) return;

            var bounds = new Rectangle(Point.Empty, item.Size);
            if (item.IsOnDropDown) bounds.Inflate(-3, -1);
            FlatPaint.Box(e.Graphics, bounds, Palette.Hover, Palette.Hover, 4 * (item.Owner?.DeviceDpi ?? 96) / 96f);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Palette.Border);
            int width = e.Item.Width, height = e.Item.Height;

            if (e.Vertical) e.Graphics.DrawLine(pen, width / 2, 4, width / 2, height - 5);
            else e.Graphics.DrawLine(pen, 8, height / 2, width - 9, height / 2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var item = e.Item;
            if (item is ToolStripButton)
            {
                var (_, _, buttonText) = FlatPaint.ButtonColors(item == Primary, item.Enabled, item.Selected, item.Pressed);
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, buttonText, e.TextFormat);
                return;
            }

            bool link = item is ToolStripStatusLabel { IsLink: true };
            Color color = !item.Enabled ? Palette.DisabledText
                : link ? e.TextColor
                : item is ToolStripStatusLabel ? Palette.SecondaryText
                : item.Selected || item.Pressed ? Palette.HoverText
                : Palette.Text;

            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, color, e.TextFormat);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item?.Enabled == false ? Palette.DisabledText : Palette.Text;
            base.OnRenderArrow(e);
        }

        /// <summary>El icono desactivado se atenúa: el gris de Windows Forms no se distingue sobre fondo oscuro.</summary>
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Image is null) return;

            if (e.Item.Enabled)
            {
                e.Graphics.DrawImage(e.Image, e.ImageRectangle);
                return;
            }

            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = DisabledOpacity });
            e.Graphics.DrawImage(e.Image, e.ImageRectangle, 0, 0, e.Image.Width, e.Image.Height, GraphicsUnit.Pixel, attributes);
        }
    }
}
