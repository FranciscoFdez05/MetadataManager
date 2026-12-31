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

        /// <summary>Con el contraste alto de Windows mandan los colores que haya elegido el usuario.</summary>
        private static Color Pick(Color dark, Color light, Color highContrast) =>
            SystemInformation.HighContrast ? highContrast : Dark ? dark : light;

        /// <summary>Las ventanas ya abiertas necesitan además <see cref="ThemeSwitch.Refresh"/>.</summary>
        public static void Apply(AppTheme theme) => Application.SetColorMode(theme switch
        {
            AppTheme.Light => SystemColorMode.Classic,
            AppTheme.Dark => SystemColorMode.Dark,
            _ => SystemColorMode.System
        });

        private static Color Hex(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));

        /// <summary>Con <paramref name="amount"/> 0 queda el fondo y con 1 el color.</summary>
        public static Color Mix(Color back, Color color, float amount) => Color.FromArgb(
            (int)(back.R + (color.R - back.R) * amount),
            (int)(back.G + (color.G - back.G) * amount),
            (int)(back.B + (color.B - back.B) * amount));

        /// <summary>Fondo de la ventana y de sus barras.</summary>
        public static Color Chrome => Pick(Hex(0x0F1420), Hex(0xF3F5F8), SystemColors.Control);

        /// <summary>Fondo de las tarjetas y de los menús desplegados.</summary>
        public static Color Card => Pick(Hex(0x171E2C), Color.White, SystemColors.Control);

        /// <summary>Fondo de las listas, la tabla y los campos.</summary>
        public static Color Surface => Pick(Hex(0x101623), Hex(0xF8FAFC), SystemColors.Window);

        public static Color HeaderBack => Pick(Hex(0x1D2636), Hex(0xEAEEF4), SystemColors.Control);

        public static Color Border => Pick(Hex(0x2B3546), Hex(0xD9DFE7), SystemColors.WindowText);

        /// <summary>Borde de las casillas y de lo que está bajo el ratón: se distingue más que <see cref="Border"/>.</summary>
        public static Color StrongBorder => Pick(Hex(0x718097), Hex(0x7F8B9C), SystemColors.WindowText);

        public static Color Grid => Pick(Hex(0x1C2433), Hex(0xE6EAF0), SystemColors.WindowText);

        public static Color Text => Pick(Hex(0xE5E9F0), Hex(0x1A2230), SystemColors.WindowText);

        public static Color SecondaryText => Pick(Hex(0x9AA6B8), Hex(0x5B6678), SystemColors.WindowText);

        public static Color DisabledText => Pick(Hex(0x647086), Hex(0x98A2B1), SystemColors.GrayText);

        public static Color Hover => Pick(Hex(0x232D3F), Hex(0xEAEEF4), SystemColors.Highlight);

        /// <summary>Texto sobre <see cref="Hover"/>.</summary>
        public static Color HoverText => SystemInformation.HighContrast ? SystemColors.HighlightText : Text;

        /// <summary>Botones corrientes: en oscuro, azulados para distinguirse de las tarjetas.</summary>
        public static Color ButtonBack => Pick(Hex(0x1A2742), Color.White, SystemColors.Control);

        public static Color ButtonHover => Pick(Hex(0x243762), Hex(0xEAEEF4), SystemColors.Highlight);

        public static Color ButtonBorder => Pick(Hex(0x30456F), Hex(0xD9DFE7), SystemColors.WindowText);

        public static Color ButtonHoverBorder => Pick(Hex(0x5580D0), Hex(0x7F8B9C), SystemColors.WindowText);

        /// <summary>En oscuro queda casi al nivel del fondo, para que no destaque más que un botón activo.</summary>
        public static Color ButtonDisabledBack => Pick(Hex(0x131A28), Hex(0xF4F6F9), SystemColors.Control);

        public static Color ButtonDisabledBorder => Pick(Hex(0x222B3B), Hex(0xD9DFE7), SystemColors.GrayText);

        public static Color ButtonIcon => Pick(Hex(0x7FB2FF), Hex(0x5B6678), SystemColors.WindowText);

        /// <summary>Acción principal, casillas marcadas y borde de lo que tiene el foco.</summary>
        public static Color Accent => Pick(Hex(0x2563EB), Hex(0x2563EB), SystemColors.Highlight);

        public static Color AccentHover => Pick(Hex(0x3B74F0), Hex(0x1D4ED8), SystemColors.Highlight);

        public static Color OnAccent => SystemInformation.HighContrast ? SystemColors.HighlightText : Color.White;

        public static Color SelectionBack => Pick(Hex(0x1E3F86), Hex(0xD3E2FD), SystemColors.Highlight);

        public static Color SelectionText => Pick(Color.White, Hex(0x14306B), SystemColors.HighlightText);

        /// <summary>Fondo de un valor mientras se edita.</summary>
        public static Color EditableCell => Pick(Hex(0x1A2742), Color.White, SystemColors.Window);

        public static Color CategoryBack => Pick(Hex(0x182338), Hex(0xE8EFFB), SystemColors.Control);

        public static Color CategoryFore => Pick(Hex(0x6CB0FF), Hex(0x1D5FD1), SystemColors.ControlText);

        public static Color Error => Pick(Hex(0xFF8A80), Hex(0xC42B1C), SystemColors.WindowText);

        public static Color Warning => Pick(Hex(0xF0B252), Hex(0x9D5D00), SystemColors.WindowText);

        public static Color Success => Pick(Hex(0x5CCB7A), Hex(0x107C10), SystemColors.WindowText);

        public static Color Link => Pick(Hex(0x6CB0FF), Hex(0x1D5FD1), SystemColors.HotTrack);

        /// <summary>La tabla dibuja sus cabeceras con el estilo de Windows, que no tiene versión oscura.</summary>
        public static void Style(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.BackgroundColor = Surface;
            grid.GridColor = Grid;

            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = Text;
            grid.DefaultCellStyle.SelectionBackColor = SelectionBack;
            grid.DefaultCellStyle.SelectionForeColor = SelectionText;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);

            var header = grid.ColumnHeadersDefaultCellStyle;
            header.BackColor = header.SelectionBackColor = HeaderBack;
            header.ForeColor = header.SelectionForeColor = SecondaryText;
            header.Padding = new Padding(4, 4, 4, 4);
        }
    }
}
