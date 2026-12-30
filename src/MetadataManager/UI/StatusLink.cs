namespace MetadataManager.UI
{
    /// <summary>
    /// Enlace de la barra de estado. Con el tema oscuro, Windows Forms apaga los colores claros al dibujar
    /// una barra y el texto apenas se lee: en ese caso se pinta aquí con el color pedido.
    /// </summary>
    internal sealed class StatusLink : ToolStripStatusLabel
    {
        public StatusLink() => IsLink = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Application.IsDarkModeEnabled)
            {
                base.OnPaint(e);
                return;
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(Point.Empty, Size), Enabled ? LinkColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }
}
