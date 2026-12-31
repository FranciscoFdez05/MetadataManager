namespace MetadataManager.UI
{
    /// <summary>
    /// Da a un diálogo el aspecto de la ventana principal. Los controles siguen siendo los de Windows Forms,
    /// con su teclado y su accesibilidad: solo se pinta encima al terminar de dibujarse.
    /// </summary>
    internal static class FlatDialog
    {
        public static void Attach(Form form)
        {
            form.HandleCreated += (_, _) => ThemeSwitch.StyleTitleBar(form);
            form.Load += (_, _) =>
            {
                form.BackColor = Palette.Chrome;
                form.ForeColor = Palette.Text;
                form.SuspendLayout();
                StyleChildren(form, form);
                form.ResumeLayout(performLayout: true);
            };
        }

        private static void StyleChildren(Control parent, Form form)
        {
            foreach (var control in parent.Controls.Cast<Control>().ToArray())
            {
                switch (control)
                {
                    case Button button:
                        if (button.AutoSize) button.MinimumSize = new Size(button.LogicalToDeviceUnits(88), button.LogicalToDeviceUnits(30));
                        button.FlatStyle = FlatStyle.Flat;   // con el estilo normal, el tema oscuro de Windows Forms no avisa al pintar
                        button.Paint += (_, e) => DrawButton(e.Graphics, button, form.AcceptButton == button);
                        break;

                    case CheckBox or RadioButton:
                        control.Paint += (_, e) => DrawOption(e.Graphics, (ButtonBase)control);
                        break;

                    case GroupBox group:
                        group.BackColor = Palette.Card;
                        group.Paint += (_, e) => DrawGroup(e.Graphics, group);
                        break;

                    case TextBox text:
                        SetColors(text);
                        text.BorderStyle = BorderStyle.FixedSingle;
                        FlatField.Attach(text);
                        break;

                    case ComboBox combo:
                        SetColors(combo);
                        FlatField.Attach(combo);
                        break;

                    case ListView list:
                        SetColors(list);
                        list.BorderStyle = BorderStyle.None;
                        break;

                    case NumericUpDown number:
                        SetColors(number);
                        number.BorderStyle = BorderStyle.FixedSingle;
                        continue;   // sus piezas internas se dibujan solas

                    case PictureBox:
                        control.BackColor = Palette.Surface;
                        break;

                    case Label when control.ForeColor == SystemColors.GrayText:
                        control.ForeColor = Palette.SecondaryText;
                        break;
                }

                StyleChildren(control, form);
            }
        }

        private static void SetColors(Control control)
        {
            control.BackColor = Palette.Surface;
            control.ForeColor = Palette.Text;
        }

        private static bool IsHovered(Control control) =>
            control.Enabled && control.ClientRectangle.Contains(control.PointToClient(Control.MousePosition));

        private static void DrawButton(Graphics graphics, Button button, bool primary)
        {
            bool hover = IsHovered(button);
            var (back, border, text) = FlatPaint.ButtonColors(primary, button.Enabled, hover, hover && Control.MouseButtons == MouseButtons.Left);

            graphics.Clear(button.Parent?.BackColor ?? Palette.Chrome);
            FlatPaint.Box(graphics, button, button.ClientRectangle, back, button.Focused && button.Enabled && !primary ? Palette.Accent : border);
            TextRenderer.DrawText(graphics, button.Text, button.Font, button.ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            if (primary && button.Focused)
            {
                FlatPaint.Box(graphics, button, Rectangle.Inflate(button.ClientRectangle, -2, -2), Color.Transparent, text, FlatPaint.Radius - 2);
            }
        }

        private static void DrawOption(Graphics graphics, ButtonBase option)
        {
            var radio = option as RadioButton;
            bool isChecked = radio?.Checked ?? ((CheckBox)option).Checked;
            int side = option.LogicalToDeviceUnits(14);
            var box = new Rectangle(0, (option.Height - side) / 2, side, side);

            Color back = isChecked ? option.Enabled ? Palette.Accent : Palette.DisabledText : IsHovered(option) ? Palette.Hover : Palette.Surface;
            Color border = isChecked ? back : option.Enabled ? Palette.StrongBorder : Palette.Border;
            Color mark = option.Enabled ? Palette.OnAccent : Palette.Card;

            graphics.Clear(option.Parent?.BackColor ?? Palette.Chrome);
            FlatPaint.Box(graphics, option, box, back, border, radio is null ? 3 : 7);

            if (isChecked)
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                if (radio is not null)
                {
                    using var dot = new SolidBrush(mark);
                    graphics.FillEllipse(dot, box.X + side * 0.29f, box.Y + side * 0.29f, side * 0.38f, side * 0.38f);
                }
                else
                {
                    using var pen = new Pen(mark, side / 8f);
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(box.X + side * 0.22f, box.Y + side * 0.48f),
                        new PointF(box.X + side * 0.41f, box.Y + side * 0.66f),
                        new PointF(box.X + side * 0.73f, box.Y + side * 0.29f)
                    });
                }
            }

            int left = side + option.LogicalToDeviceUnits(5);
            var text = new Rectangle(left, 0, option.Width - left, option.Height);
            TextRenderer.DrawText(graphics, option.Text, option.Font, text, option.Enabled ? Palette.Text : Palette.DisabledText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (!option.Focused) return;

            using var focus = new Pen(Palette.Accent);
            int line = Math.Min(option.Height - 1, (option.Height + option.Font.Height) / 2);
            graphics.DrawLine(focus, left, line, option.Width - 2, line);
        }

        private static void DrawGroup(Graphics graphics, GroupBox group)
        {
            graphics.Clear(group.Parent?.BackColor ?? Palette.Chrome);
            FlatPaint.Box(graphics, group, group.ClientRectangle, Palette.Card, Palette.Border, 8);
            using var font = new Font(group.Font, FontStyle.Bold);
            TextRenderer.DrawText(graphics, group.Text, font, new Point(group.LogicalToDeviceUnits(14), group.LogicalToDeviceUnits(10)), Palette.Text, TextFormatFlags.NoPadding);
        }
    }
}
