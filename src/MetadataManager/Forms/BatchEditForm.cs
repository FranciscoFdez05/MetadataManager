using MetadataManager.Models;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>
    /// Escribe los mismos valores en varios archivos. Solo se tocan los campos marcados: así un campo
    /// vacío sin marcar significa «déjalo como está» y uno marcado, «bórralo».
    /// </summary>
    internal sealed class BatchEditForm : Form
    {
        private readonly Button _accept = new() { Name = "buttonApply" };
        private readonly ErrorProvider _errors = new();
        private readonly List<(string Tag, CheckBox Check, TextBox Text)> _fields = new();

        public BatchEditForm(int fileCount)
        {
            DialogLayout.Configure(this, string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.TitleBatchEdit, fileCount));

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12, 12, 24, 12) };
            var hint = DialogLayout.Hint(Strings.BatchEditHint, LogicalToDeviceUnits(500));
            layout.Controls.Add(hint);
            layout.SetColumnSpan(hint, 2);

            foreach (var (name, tag) in QuickEditFields.ForBatch())
            {
                var check = new CheckBox { Text = name, AutoSize = true, Anchor = AnchorStyles.Left };
                var text = new TextBox { Name = "text" + tag, AccessibleName = name, Width = LogicalToDeviceUnits(340) };

                // Escribir en un campo equivale a querer cambiarlo.
                text.TextChanged += (_, _) =>
                {
                    if (text.TextLength > 0) check.Checked = true;
                    UpdateState();
                };
                check.CheckedChanged += (_, _) => UpdateState();

                _fields.Add((tag, check, text));
                layout.Controls.Add(check);
                layout.Controls.Add(text);
            }

            var buttons = DialogLayout.Buttons(this, _accept, Strings.ButtonApply);
            layout.Controls.Add(buttons);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            UpdateState();
        }

        public IReadOnlyList<KeyValuePair<string, string>> Values =>
            _fields.Where(item => item.Check.Checked).Select(item => KeyValuePair.Create(item.Tag, item.Text.Text.Trim())).ToList();

        private void UpdateState()
        {
            bool valid = true;

            foreach (var (tag, check, text) in _fields)
            {
                string? error = check.Checked ? MetadataEditor.Validate(MetadataEditKind.ExifTag, text.Text, tag) : null;
                _errors.SetError(text, error ?? string.Empty);
                valid &= error is null;
            }

            _accept.Enabled = valid && _fields.Any(field => field.Check.Checked);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _errors.Dispose();
            base.Dispose(disposing);
        }
    }
}
