namespace MetadataManager.UI
{
    /// <summary>Piezas comunes de los diálogos construidos por código.</summary>
    internal static class DialogLayout
    {
        /// <summary>Diálogo de tamaño fijo que se ajusta a su contenido.</summary>
        public static void Configure(Form form, string title)
        {
            form.Text = title;
            form.AutoScaleMode = AutoScaleMode.Font;
            form.AutoSize = true;
            form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.MaximizeBox = false;
            form.MinimizeBox = false;
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.CenterParent;
            FlatDialog.Attach(form);
        }

        /// <summary>Fila de botones Aceptar y Cancelar, ya enlazados con Intro y Esc.</summary>
        public static FlowLayoutPanel Buttons(Form form, Button accept, string text)
        {
            accept.Text = text;
            accept.AutoSize = true;
            accept.DialogResult = DialogResult.OK;
            var cancel = new Button { Text = Resources.Strings.ButtonCancel, AutoSize = true, DialogResult = DialogResult.Cancel };

            form.AcceptButton = accept;
            form.CancelButton = cancel;

            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 10, 0, 0)
            };
            panel.Controls.Add(cancel);
            panel.Controls.Add(accept);
            return panel;
        }

        public static Label Hint(string text, int width) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(3, 3, 3, 10)
        };
    }
}
