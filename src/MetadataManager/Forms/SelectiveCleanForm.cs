using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Elige qué tipos de datos se quitan en la limpieza selectiva.</summary>
    internal sealed class SelectiveCleanForm : Form
    {
        private readonly Button _accept = new() { Name = "buttonClean" };
        private readonly List<(PrivacyKind Kind, CheckBox Box)> _boxes = new();

        public SelectiveCleanForm()
        {
            DialogLayout.Configure(this, Strings.TitleSelective);

            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
            layout.Controls.Add(DialogLayout.Hint(Strings.SelectiveHint, LogicalToDeviceUnits(380)));

            foreach (var kind in Enum.GetValues<PrivacyKind>())
            {
                // Lo más delicado viene marcado: es el motivo habitual para usar este diálogo.
                var box = new CheckBox
                {
                    Name = "check" + kind,
                    Text = PrivacyAnalyzer.Describe(kind),
                    AutoSize = true,
                    Checked = kind is PrivacyKind.Location or PrivacyKind.SerialNumber
                };
                box.CheckedChanged += (_, _) => _accept.Enabled = Kinds.Count > 0;
                _boxes.Add((kind, box));
                layout.Controls.Add(box);
            }

            layout.Controls.Add(DialogLayout.Buttons(this, _accept, Strings.ButtonClean));
            Controls.Add(layout);
        }

        public IReadOnlySet<PrivacyKind> Kinds => _boxes.Where(item => item.Box.Checked).Select(item => item.Kind).ToHashSet();
    }
}
