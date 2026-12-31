using System.Globalization;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Resultado de una limpieza: cada archivo con su mensaje y, al elegirlo, qué tenía antes y qué queda.</summary>
    internal sealed class CleanResultForm : Form
    {
        private const int MaxShownValue = 300;

        private readonly ListView _files = CreateList("listViewResults", Strings.AccessibleResults);
        private readonly ListView _changes = CreateList("listViewChanges", Strings.AccessibleChanges);
        private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

        public CleanResultForm(IReadOnlyList<CleanResult> results)
        {
            Text = Strings.TitleCleanResult;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(LogicalToDeviceUnits(820), LogicalToDeviceUnits(520));
            MinimumSize = new Size(520, 360);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            FlatDialog.Attach(this);
            ShowInTaskbar = false;

            _files.Columns.Add(Strings.ColumnName, 220);
            _files.Columns.Add(Strings.ColumnResult, 560);
            _files.HideSelection = false;
            _files.MultiSelect = false;
            _files.Items.AddRange(results.Select(result => new ListViewItem(new[] { Path.GetFileName(result.Path), result.Message })
            {
                Tag = result,
                ForeColor = result.Scope switch
                {
                    CleanScope.Complete => Palette.Text,
                    CleanScope.Failed => Palette.Error,
                    _ => Palette.Warning
                }
            }).ToArray());
            _files.SelectedIndexChanged += (_, _) => ShowChanges();

            _changes.Columns.Add(Strings.ColumnProperty, 260);
            _changes.Columns.Add(Strings.ColumnBefore, 260);
            _changes.Columns.Add(Strings.ColumnAfter, 260);

            _split.Panel1.Controls.Add(_files);
            _split.Panel2.Controls.Add(_changes);
            RoundedCorners.Attach(_files);
            RoundedCorners.Attach(_changes);

            var close = new Button { Text = Strings.ButtonClose, AutoSize = true, DialogResult = DialogResult.OK };
            AcceptButton = close;
            CancelButton = close;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            buttons.Controls.Add(close);
            var summary = new Label { Dock = DockStyle.Top, AutoSize = true, Text = Summarize(results), Padding = new Padding(0, 0, 0, 8) };

            Padding = new Padding(10);
            Controls.Add(_split);
            Controls.Add(buttons);
            Controls.Add(summary);

            if (_files.Items.Count > 0) _files.Items[0].Selected = true;
        }

        public static string Summarize(IReadOnlyList<CleanResult> results) => string.Format(
            CultureInfo.CurrentCulture,
            Strings.CleanSummary,
            results.Count(result => result.Scope == CleanScope.Complete),
            results.Count(result => result.Scope is CleanScope.Partial or CleanScope.TimestampsOnly),
            results.Count(result => result.Scope == CleanScope.Failed));

        private void ShowChanges()
        {
            _changes.BeginUpdate();
            _changes.Items.Clear();

            if (_files.SelectedItems.Count > 0 && _files.SelectedItems[0].Tag is CleanResult result)
            {
                _changes.Items.AddRange(result.Changes
                    .Select(change => new ListViewItem(new[] { change.Name, Shorten(change.Before), Shorten(change.After) }))
                    .ToArray());

                if (result.Changes.Count == 0) _changes.Items.Add(new ListViewItem(Strings.NoChanges) { ForeColor = Palette.SecondaryText });
            }

            _changes.EndUpdate();
        }

        private static string Shorten(string? value) =>
            value is null ? "—" : value.Length <= MaxShownValue ? value : value[..MaxShownValue] + "…";

        private static ListView CreateList(string name, string description)
        {
            var list = new ListView
            {
                Name = name,
                AccessibleName = description,
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                ShowItemToolTips = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };

            FlatList.Attach(list);
            return list;
        }
    }
}
