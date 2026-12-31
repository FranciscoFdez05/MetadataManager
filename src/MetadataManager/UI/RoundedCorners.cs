using System.ComponentModel;

namespace MetadataManager.UI
{
    /// <summary>
    /// Redondea un control nativo tapando sus cuatro esquinas. Recortarlo con <see cref="Control.Region"/> dejaría
    /// el borde dentado, y pintar encima no alcanza a sus cabeceras ni a sus barras de desplazamiento.
    /// </summary>
    internal static class RoundedCorners
    {
        /// <param name="content">Ya colocado en un contenedor que no reparta a sus hijos en celdas.</param>
        public static void Attach(Control content)
        {
            if (content.Parent is not { } parent) throw new ArgumentException("El control no tiene contenedor.", nameof(content));

            var corners = new[] { new Corner(content, false, false), new Corner(content, true, false), new Corner(content, false, true), new Corner(content, true, true) };
            parent.Controls.AddRange(corners);
            foreach (var corner in corners) corner.BringToFront();

            void Place()
            {
                foreach (var corner in corners) corner.Place();
            }

            parent.Layout += (_, _) => Place();
            Place();
        }

        [DesignerCategory("Code")]
        private sealed class Corner : Control
        {
            private readonly Control _content;
            private readonly bool _right, _bottom;

            /// <summary>Parte de cada píxel que queda fuera de la curva, de 0 a 1.</summary>
            private float[,] _outside = new float[0, 0];

            public Corner(Control content, bool right, bool bottom)
            {
                _content = content;
                _right = right;
                _bottom = bottom;
                TabStop = false;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
                SetStyle(ControlStyles.Selectable, false);
            }

            public void Place()
            {
                int side = _content.LogicalToDeviceUnits(FlatPaint.Radius);
                if (_outside.GetLength(0) != side) BuildShape(side);
                SetBounds(_right ? _content.Right - side : _content.Left, _bottom ? _content.Bottom - side : _content.Top, side, side);
            }

            private void BuildShape(int side)
            {
                const int samples = 8;
                _outside = new float[side, side];
                var region = new Region(Rectangle.Empty);

                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        // Distancia al centro de la curva, que está en el vértice interior.
                        int column = _right ? x : side - 1 - x, row = _bottom ? y : side - 1 - y, count = 0;
                        for (int i = 0; i < samples * samples; i++)
                        {
                            float dx = column + (i % samples + 0.5f) / samples, dy = row + (i / samples + 0.5f) / samples;
                            if (dx * dx + dy * dy > side * side) count++;
                        }

                        _outside[x, y] = count / (float)(samples * samples);
                        if (count > 0) region.Union(new Rectangle(x, y, 1, 1));
                    }
                }

                var previous = Region;
                Region = region;
                previous?.Dispose();
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color outside = Parent?.BackColor ?? Palette.Chrome;
                Color inside = !_bottom && (_content is ListView or DataGridView) ? Palette.HeaderBack : Palette.Surface;

                for (int y = 0; y < _outside.GetLength(1); y++)
                {
                    for (int x = 0; x < _outside.GetLength(0); x++)
                    {
                        if (_outside[x, y] == 0) continue;
                        using var brush = new SolidBrush(Palette.Mix(inside, outside, _outside[x, y]));
                        e.Graphics.FillRectangle(brush, x, y, 1, 1);
                    }
                }
            }

            /// <summary>El ratón pasa al control que hay debajo.</summary>
            protected override void WndProc(ref Message m)
            {
                const int hitTest = 0x0084, transparent = -1;
                if (m.Msg == hitTest) m.Result = transparent;
                else base.WndProc(ref m);
            }
        }
    }
}