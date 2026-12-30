using System.Globalization;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Suma o resta un intervalo a la fecha de captura, con un ejemplo del resultado.</summary>
    internal sealed class ShiftDatesForm : Form
    {
        private readonly Button _accept = new() { Name = "buttonApply" };
        private readonly RadioButton _forward = new() { Text = Strings.ShiftForward, AutoSize = true, Checked = true };
        private readonly RadioButton _backward = new() { Name = "radioBackward", Text = Strings.ShiftBackward, AutoSize = true };
        private readonly NumericUpDown _days = CreateNumber("numberDays", 9999);
        private readonly NumericUpDown _hours = CreateNumber("numberHours", 23);
        private readonly NumericUpDown _minutes = CreateNumber("numberMinutes", 59);
        private readonly Label _example = new() { Name = "labelExample", AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
        private readonly DateTime _sample;

        /// <param name="sample">Fecha del primer archivo, para el ejemplo.</param>
        public ShiftDatesForm(int fileCount, DateTime sample)
        {
            _sample = sample;
            DialogLayout.Configure(this, string.Format(CultureInfo.CurrentCulture, Strings.TitleShiftDates, fileCount));

            var amounts = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            foreach (var (number, unit) in new[] { (_days, Strings.UnitDays), (_hours, Strings.UnitHours), (_minutes, Strings.UnitMinutes) })
            {
                number.AccessibleName = unit;
                amounts.Controls.Add(number);
                amounts.Controls.Add(new Label { Text = unit, AutoSize = true, Margin = new Padding(0, 6, 12, 0) });
                number.ValueChanged += (_, _) => UpdateExample();
            }

            _forward.CheckedChanged += (_, _) => UpdateExample();

            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
            layout.Controls.Add(DialogLayout.Hint(Strings.ShiftHint, LogicalToDeviceUnits(400)));
            layout.Controls.Add(_forward);
            layout.Controls.Add(_backward);
            layout.Controls.Add(amounts);
            layout.Controls.Add(_example);
            layout.Controls.Add(DialogLayout.Buttons(this, _accept, Strings.ButtonApply));
            Controls.Add(layout);
            UpdateExample();
        }

        public TimeSpan Shift
        {
            get
            {
                var amount = new TimeSpan((int)_days.Value, (int)_hours.Value, (int)_minutes.Value, 0);
                return _backward.Checked ? -amount : amount;
            }
        }

        private void UpdateExample()
        {
            _accept.Enabled = Shift != TimeSpan.Zero;
            string after;

            try
            {
                after = MetadataService.FormatDate(_sample + Shift);
            }
            catch (ArgumentOutOfRangeException)
            {
                after = "—";
                _accept.Enabled = false;
            }

            _example.Text = $"{MetadataService.FormatDate(_sample)}  →  {after}";
        }

        private static NumericUpDown CreateNumber(string name, int maximum) => new() { Name = name, Maximum = maximum, Width = 60 };
    }
}
