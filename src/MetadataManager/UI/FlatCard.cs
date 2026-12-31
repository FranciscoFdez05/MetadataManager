using System.ComponentModel;

namespace MetadataManager.UI
{
    /// <summary>Superficie redondeada con un título (<see cref="Control.Text"/>) y un control opcional a su derecha.</summary>
    [DesignerCategory("Code")]
    internal sealed class FlatCard : Panel
    {
        /// <summary>Espacio que ocupa la cabecera, sin escalar.</summary>
        public const int HeaderHeight = 42;

        private const int Margins = 10;

        private Font? _titleFont;

        public FlatCard() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        /// <summary>Se coloca en la cabecera; también debe estar en <see cref="Control.Controls"/>.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Control? HeaderControl { get; set; }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (HeaderControl is not { } header) return;

            int right = Width - LogicalToDeviceUnits(Margins);
            header.Location = new Point(right - header.Width, (LogicalToDeviceUnits(HeaderHeight) - header.Height) / 2);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            _titleFont?.Dispose();
            _titleFont = null;
            base.OnFontChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Palette.Chrome);
            FlatPaint.Box(e.Graphics, this, ClientRectangle, Palette.Card, Palette.Border, 8);

            _titleFont ??= new Font(Font, FontStyle.Bold);
            var title = new Rectangle(LogicalToDeviceUnits(Margins + 2), 0, Width, LogicalToDeviceUnits(HeaderHeight));
            TextRenderer.DrawText(e.Graphics, Text, _titleFont, title, Palette.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _titleFont?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Borde redondeado para un cuadro de texto sin borde, que queda centrado dentro.</summary>
    [DesignerCategory("Code")]
    internal sealed class FlatFrame : Panel
    {
        public FlatFrame() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        private Control? Field => Controls.Count > 0 ? Controls[0] : null;

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control is not { } field) return;

            field.GotFocus += (_, _) => Invalidate();
            field.LostFocus += (_, _) => Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int margin = LogicalToDeviceUnits(8);
            Field?.SetBounds(margin, (Height - Field.Height) / 2, Math.Max(0, Width - margin * 2), Field.Height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Field?.Focus();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Palette.Card);
            FlatPaint.Box(e.Graphics, this, ClientRectangle, Palette.Surface, Field?.Focused == true ? Palette.Accent : Palette.Border);
        }
    }
}
