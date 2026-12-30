using MetadataManager.Services;

namespace MetadataManager.UI
{
    /// <summary>
    /// Colores propios de la aplicación en claro y en oscuro. Los del sistema (<see cref="SystemColors"/>)
    /// ya cambian solos con el tema.
    /// </summary>
    internal static class Palette
    {
        private static bool Dark => Application.IsDarkModeEnabled;

        /// <summary>Debe llamarse antes de crear la primera ventana.</summary>
        public static void Apply(AppTheme theme) => Application.SetColorMode(theme switch
        {
            AppTheme.Light => SystemColorMode.Classic,
            AppTheme.Dark => SystemColorMode.Dark,
            _ => SystemColorMode.System
        });

        public static Color EditableCell => Dark ? Color.FromArgb(58, 53, 33) : Color.FromArgb(255, 251, 230);

        public static Color CategoryBack => Dark ? Color.FromArgb(38, 48, 66) : Color.FromArgb(238, 242, 248);

        public static Color CategoryFore => Dark ? Color.FromArgb(178, 204, 248) : Color.FromArgb(30, 58, 110);

        public static Color HeaderBack => Color.FromArgb(48, 48, 48);

        public static Color Grid => Color.FromArgb(70, 70, 70);

        public static Color Error => Dark ? Color.FromArgb(255, 128, 128) : Color.Firebrick;

        public static Color Warning => Dark ? Color.FromArgb(240, 180, 90) : Color.FromArgb(160, 90, 0);

        public static Color Success => Dark ? Color.FromArgb(120, 210, 140) : Color.FromArgb(0, 110, 40);

        public static Color Link => Dark ? Color.FromArgb(130, 180, 255) : Color.FromArgb(0, 80, 190);

        /// <summary>La tabla dibuja sus cabeceras con el estilo de Windows, que no tiene versión oscura.</summary>
        public static void Style(DataGridView grid)
        {
            if (!Dark) return;

            grid.EnableHeadersVisualStyles = false;
            grid.GridColor = Grid;
            grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderBack;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.WindowText;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderBack;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = SystemColors.WindowText;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        }
    }
}
