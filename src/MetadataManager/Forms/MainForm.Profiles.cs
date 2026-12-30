using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    public partial class MainForm
    {
        private readonly ToolStripMenuItem _menuProfiles = new() { Name = "menuProfiles" };
        private readonly ToolStripMenuItem _listMenuProfiles = new() { Name = "listMenuProfiles" };

        /// <summary>Submenú «Limpiar con perfil», en Herramientas y en el menú contextual de la lista.</summary>
        private void InitializeProfileMenus()
        {
            var tools = menuTools.DropDownItems;
            var context = listContextMenu.Items;
            tools.Insert(tools.IndexOf(menuSelectiveClean) + 1, _menuProfiles);
            context.Insert(context.IndexOf(listMenuSelectiveClean) + 1, _listMenuProfiles);
            FillProfileMenus();
        }

        private void FillProfileMenus()
        {
            foreach (var menu in new[] { _menuProfiles, _listMenuProfiles })
            {
                foreach (var old in menu.DropDownItems.Cast<ToolStripItem>().ToList()) old.Dispose();

                foreach (var profile in _settings.Profiles)
                {
                    // Un «&» en el nombre se vería como un subrayado.
                    var item = new ToolStripMenuItem(profile.Name.Replace("&", "&&", StringComparison.Ordinal))
                    {
                        ToolTipText = string.Join(", ", profile.Kinds.Order().Select(PrivacyAnalyzer.Describe))
                    };
                    item.Click += async (_, _) => await CleanSelectedAsync(profile.Kinds).ConfigureAwait(true);
                    menu.DropDownItems.Add(item);
                }

                menu.Visible = _settings.Profiles.Count > 0;
            }
        }

        private void SaveProfiles(IReadOnlyList<CleanProfile> profiles)
        {
            _settings.Profiles = profiles;
            SettingsService.Save(_settings);
            FillProfileMenus();

            try
            {
                new ExplorerMenu().UpdateProfiles(profiles);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                ShowError(Strings.OptionsExplorerMenu, ex);
            }
        }
    }
}
