using System.Drawing.Text;

namespace MetadataManager.UI
{
    /// <summary>Iconos disponibles; el valor es su carácter en la fuente de iconos de Windows.</summary>
    public enum Glyph
    {
        AddFile = 0xE7C3,
        AddFolder = 0xE8F4,
        Remove = 0xE74D,
        Clean = 0xEA99,
        Save = 0xE74E,
        Connect = 0xE71B,
        Options = 0xE713,
        Edit = 0xE70F,
        LightTheme = 0xE706,
        DarkTheme = 0xE708
    }

    /// <summary>
    /// Iconos de una sola tinta de «Segoe MDL2 Assets», incluida en Windows 10 y 11. Se dibujan al tamaño
    /// en píxeles de la pantalla: reescalarlos los dejaría borrosos al 125 % o al 150 %.
    /// </summary>
    public static class Glyphs
    {
        /// <summary>Tamaño de diseño: el de un icono de barra de herramientas al 100 %.</summary>
        public const int DesignSize = 16;

        private static readonly Dictionary<(Glyph, int, int), Bitmap> Cache = new();

        /// <summary>Devuelve el icono dibujado a <paramref name="size"/> píxeles de lado.</summary>
        public static Image Get(Glyph glyph, int size, Color color)
        {
            size = Math.Max(1, size);
            var key = (glyph, size, color.ToArgb());
            if (Cache.TryGetValue(key, out var cached)) return cached;

            var bitmap = new Bitmap(size, size);

            using (var graphics = Graphics.FromImage(bitmap))
            using (var font = new Font("Segoe MDL2 Assets", size, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                format.FormatFlags = (format.FormatFlags | StringFormatFlags.NoClip) & ~StringFormatFlags.LineLimit;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.DrawString(((char)glyph).ToString(), font, brush, new RectangleF(0, 0, size, size), format);
            }

            Cache[key] = bitmap;
            return bitmap;
        }
    }
}
