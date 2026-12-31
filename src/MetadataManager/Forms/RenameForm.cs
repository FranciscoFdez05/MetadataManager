using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Elige el patrón del renombrado por lotes y muestra cómo quedará cada archivo antes de aceptar.</summary>
    internal sealed class RenameForm : Form
    {
        private readonly IReadOnlyList<RenameSource> _sources;
        private readonly TextBox _pattern = new() { Name = "textBoxPattern", AccessibleName = Strings.RenamePattern, Dock = DockStyle.Fill };
        private readonly Button _accept = new() { Name = "buttonRename", AutoSize = true, DialogResult = DialogResult.OK };
        private readonly System.Windows.Forms.Timer _delay = new() { Interval = 200 };
        private readonly ListView _list = new()
        {
            Name = "listViewPlan",
            AccessibleName = Strings.AccessiblePlan,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };

        public RenameForm(IReadOnlyList<RenameSource> sources, string pattern)
        {
            _sources = sources;

            Text = Strings.TitleRename;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(LogicalToDeviceUnits(720), LogicalToDeviceUnits(440));
            MinimumSize = new Size(480, 300);
            ShowInTaskbar = false;
            MinimizeBox = false;
            FlatDialog.Attach(this);

            FlatList.Attach(_list);
            _list.Columns.Add(Strings.RenameBefore);
            _list.Columns.Add(Strings.RenameAfter);
            _list.Resize += (_, _) => FitColumns();

            _accept.Text = Strings.ButtonRename;
            var cancel = new Button { Text = Strings.ButtonCancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            AcceptButton = _accept;
            CancelButton = cancel;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(_accept);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var hint = new Label { Text = Strings.RenameHint, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 3, 3, 8) };
            layout.Controls.Add(new Label { Text = Strings.RenamePattern, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            layout.Controls.Add(_pattern, 1, 0);
            layout.Controls.Add(hint, 1, 1);
            var frame = new Panel { Dock = DockStyle.Fill };
            frame.Controls.Add(_list);
            RoundedCorners.Attach(_list);
            layout.Controls.Add(frame, 0, 2);
            layout.SetColumnSpan(frame, 2);
            layout.Controls.Add(buttons, 0, 3);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);

            _pattern.Text = pattern;
            _pattern.TextChanged += (_, _) =>
            {
                // Hasta recalcular, la lista no corresponde al patrón escrito: no se puede aceptar.
                _accept.Enabled = false;
                _delay.Stop();
                _delay.Start();
            };
            _delay.Tick += (_, _) => UpdatePlan();

            UpdatePlan();
        }

        /// <summary>Cambios mostrados en la lista: se aplican exactamente estos.</summary>
        public IReadOnlyList<RenameStep> Plan { get; private set; } = Array.Empty<RenameStep>();

        public string Pattern => _pattern.Text.Trim();

        private void UpdatePlan()
        {
            _delay.Stop();
            Plan = BatchRenamer.Plan(_sources, Pattern);

            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.AddRange(Plan.Select(step => new ListViewItem(new[]
            {
                Path.GetFileName(step.Source),
                Path.GetFileName(step.Destination)
            })
            { ForeColor = step.HasChanges ? Palette.Text : Palette.DisabledText }).ToArray());
            _list.EndUpdate();

            _accept.Enabled = Pattern.Length > 0 && Plan.Any(step => step.HasChanges);
        }

        private void FitColumns()
        {
            int width = Math.Max(100, (_list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth) / 2);
            _list.Columns[0].Width = width;
            _list.Columns[1].Width = width;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _delay.Dispose();
            base.Dispose(disposing);
        }
    }
}
