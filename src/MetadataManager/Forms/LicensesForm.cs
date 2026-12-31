using MetadataManager.Resources;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Licencia del programa y avisos de los componentes que lleva dentro.</summary>
    internal sealed class LicensesForm : Form
    {
        public LicensesForm()
        {
            Text = Strings.TitleLicenses;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(LogicalToDeviceUnits(720), LogicalToDeviceUnits(520));
            MinimumSize = new Size(420, 300);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            FlatDialog.Attach(this);
            ShowInTaskbar = false;
            Padding = new Padding(10);

            var text = new TextBox
            {
                Name = "textLicenses",
                AccessibleName = Strings.TitleLicenses,
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                MaxLength = 0,
                Text = Read("LICENSE") + "\r\n\r\n" + Read("THIRD-PARTY-NOTICES.txt")
            };
            text.Select(0, 0);

            var close = new Button { Text = Strings.ButtonClose, AutoSize = true, DialogResult = DialogResult.OK };
            AcceptButton = close;
            CancelButton = close;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            buttons.Controls.Add(close);

            Controls.Add(text);
            Controls.Add(buttons);
        }

        private static string Read(string resource)
        {
            using var stream = typeof(LicensesForm).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException(resource);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().ReplaceLineEndings("\r\n");
        }
    }
}
