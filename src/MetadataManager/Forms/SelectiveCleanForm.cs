using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Elige qué tipos de datos se quitan en la limpieza selectiva y guarda la elección como perfil.</summary>
    internal sealed class SelectiveCleanForm : Form
    {
        private readonly Button _accept = new() { Name = "buttonClean" };
        private readonly ComboBox _profile = new() { Name = "comboProfile", AccessibleName = Strings.LabelProfile, MaxLength = CleanProfile.MaxNameLength };
        private readonly Button _save = new() { Name = "buttonSaveProfile", Text = Strings.ButtonSaveProfile, AutoSize = true };
        private readonly Button _delete = new() { Name = "buttonDeleteProfile", Text = Strings.ButtonDeleteProfile, AutoSize = true };
        private readonly List<(PrivacyKind Kind, CheckBox Box)> _boxes = new();
        private readonly List<CleanProfile> _profiles;

        public SelectiveCleanForm(IReadOnlyList<CleanProfile>? profiles = null)
        {
            _profiles = (profiles ?? CleanProfile.Defaults).ToList();
            DialogLayout.Configure(this, Strings.TitleSelective);

            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
            layout.Controls.Add(DialogLayout.Hint(Strings.SelectiveHint, LogicalToDeviceUnits(420)));

            _profile.Width = LogicalToDeviceUnits(200);
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            row.Controls.Add(new Label { Text = Strings.LabelProfile, AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            row.Controls.Add(_profile);
            row.Controls.Add(_save);
            row.Controls.Add(_delete);
            layout.Controls.Add(row);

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
                box.CheckedChanged += (_, _) => UpdateState();
                _boxes.Add((kind, box));
                layout.Controls.Add(box);
            }

            layout.Controls.Add(DialogLayout.Buttons(this, _accept, Strings.ButtonClean));
            Controls.Add(layout);

            FillProfiles();
            _profile.SelectedIndexChanged += (_, _) => LoadProfile();
            _profile.TextChanged += (_, _) => UpdateState();
            _save.Click += (_, _) => SaveProfile();
            _delete.Click += (_, _) => DeleteProfile();
            UpdateState();
        }

        public IReadOnlySet<PrivacyKind> Kinds => _boxes.Where(item => item.Box.Checked).Select(item => item.Kind).ToHashSet();

        /// <summary>Perfiles tras los cambios. Guardar o eliminar uno vale aunque luego no se limpie nada.</summary>
        public IReadOnlyList<CleanProfile> Profiles => _profiles;

        public bool ProfilesChanged { get; private set; }

        private void FillProfiles()
        {
            _profile.Items.Clear();
            _profile.Items.AddRange(_profiles.Select(profile => (object)profile.Name).ToArray());
        }

        private void LoadProfile()
        {
            if (_profile.SelectedItem is not string name || CleanProfile.Find(_profiles, name) is not CleanProfile profile) return;
            foreach (var (kind, box) in _boxes) box.Checked = profile.Kinds.Contains(kind);
        }

        private void SaveProfile()
        {
            string name = _profile.Text.Trim();
            var profile = new CleanProfile(name, Kinds);
            int index = _profiles.FindIndex(item => string.Equals(item.Name, name, StringComparison.CurrentCultureIgnoreCase));

            if (index >= 0) _profiles[index] = profile;
            else _profiles.Add(profile);

            ProfilesChanged = true;
            FillProfiles();
            _profile.Text = name;
            UpdateState();
        }

        private void DeleteProfile()
        {
            if (CleanProfile.Find(_profiles, _profile.Text.Trim()) is not CleanProfile profile) return;

            _profiles.Remove(profile);
            ProfilesChanged = true;
            FillProfiles();
            _profile.Text = string.Empty;
            UpdateState();
        }

        private void UpdateState()
        {
            string name = _profile.Text.Trim();
            var saved = CleanProfile.Find(_profiles, name);

            _accept.Enabled = Kinds.Count > 0;
            _delete.Enabled = saved is not null;
            _save.Enabled = Kinds.Count > 0 && CleanProfile.IsValidName(name) && (saved is null || !saved.Kinds.SetEquals(Kinds));
        }
    }
}
