using System.Drawing.Drawing2D;

namespace MetadataManager.UI
{
    /// <summary>Formas comunes: caja redondeada, flecha y colores de los botones.</summary>
    internal static class FlatPaint
    {
        public const int Radius = 6;

        public static void Box(Graphics graphics, Rectangle bounds, Color back, Color border, float radius)
        {
            bounds.Width--;
            bounds.Height--;
            var corner = new Size((int)(radius * 2), (int)(radius * 2));

            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(back)) graphics.FillRoundedRectangle(brush, bounds, corner);
            using (var pen = new Pen(border)) graphics.DrawRoundedRectangle(pen, bounds, corner);
            graphics.SmoothingMode = previous;
        }

        public static void Box(Graphics graphics, Control control, Rectangle bounds, Color back, Color border, int radius = Radius) =>
            Box(graphics, bounds, back, border, radius * control.DeviceDpi / 96f);

        /// <summary>Flecha de los desplegables, centrada en <paramref name="center"/>; hacia abajo o hacia la derecha.</summary>
        public static void Arrow(Graphics graphics, PointF center, float scale, Color color, bool right = false)
        {
            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.3f * scale))
            {
                PointF Turn(float x, float y) => right ? new PointF(center.X + y * scale, center.Y + x * scale) : new PointF(center.X + x * scale, center.Y + y * scale);
                graphics.DrawLines(pen, new[] { Turn(-4, -2), Turn(0, 2), Turn(4, -2) });
            }

            graphics.SmoothingMode = previous;
        }

        /// <summary>Marca de verificación, centrada en <paramref name="center"/>.</summary>
        public static void Check(Graphics graphics, PointF center, float scale, Color color)
        {
            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.6f * scale))
            {
                graphics.DrawLines(pen, new[]
                {
                    new PointF(center.X - 4.5f * scale, center.Y),
                    new PointF(center.X - 1.5f * scale, center.Y + 3 * scale),
                    new PointF(center.X + 4.5f * scale, center.Y - 3.5f * scale)
                });
            }

            graphics.SmoothingMode = previous;
        }

        public static (Color Back, Color Border, Color Text) ButtonColors(bool primary, bool enabled, bool hover, bool pressed)
        {
            if (!enabled) return (Palette.ButtonDisabledBack, Palette.ButtonDisabledBorder, Palette.DisabledText);

            var (back, border, text) = primary
                ? (hover ? Palette.AccentHover : Palette.Accent, hover ? Palette.AccentHover : Palette.Accent, Palette.OnAccent)
                : (hover ? Palette.ButtonHover : Palette.ButtonBack, hover ? Palette.ButtonHoverBorder : Palette.ButtonBorder, hover ? Palette.HoverText : Palette.Text);

            return (pressed ? Palette.Mix(back, Palette.Text, 0.12f) : back, border, text);
        }
    }
}
