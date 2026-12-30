using Microsoft.Win32;
using MetadataManager.Resources;
using MetadataManager.Services;

namespace MetadataManager.UI
{
    /// <summary>
    /// Entrada «Limpiar metadatos» del menú contextual del Explorador. Se registra solo para el usuario
    /// actual (HKCU), sin permisos de administrador, y se quita por completo al desactivarla.
    /// </summary>
    internal sealed class ExplorerMenu
    {
        /// <summary>Argumento con el que el Explorador lanza la aplicación.</summary>
        public const string CleanArgument = "--limpiar";

        /// <summary>Igual, pero seguido del nombre de un perfil.</summary>
        public const string ProfileArgument = "--limpiar-perfil";

        private const string DefaultKey = @"Software\Classes\*\shell\MetadataManager.Limpiar";
        private readonly string _key;

        /// <summary>Submenú con un elemento por perfil. El desinstalador lo borra junto con la entrada principal.</summary>
        private string ProfilesKey => _key + ".Perfiles";

        public ExplorerMenu(string key = DefaultKey) => _key = key;

        public bool IsRegistered
        {
            get
            {
                using var key = Registry.CurrentUser.OpenSubKey(_key + @"\command");
                return key is not null;
            }
        }

        public void Register(string executable, IReadOnlyList<CleanProfile> profiles)
        {
            RegisterProfiles(executable, profiles);

            using var key = Registry.CurrentUser.CreateSubKey(_key);
            key.SetValue("MUIVerb", Strings.ExplorerVerb);
            key.SetValue("Icon", $"\"{executable}\"");

            // Sin esto el Explorador oculta la entrada al seleccionar más de 15 archivos.
            key.SetValue("MultiSelectModel", "Player");

            using var command = key.CreateSubKey("command");
            command.SetValue(null, $"\"{executable}\" {CleanArgument} \"%1\"");
        }

        /// <summary>Rehace el submenú cuando cambian los perfiles; no hace nada si el menú está desactivado.</summary>
        public void UpdateProfiles(IReadOnlyList<CleanProfile> profiles)
        {
            if (RegisteredExecutable is string executable) RegisterProfiles(executable, profiles);
        }

        public void Unregister()
        {
            Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(ProfilesKey, throwOnMissingSubKey: false);
        }

        /// <summary>
        /// Corrige la entrada si el programa se movió de carpeta, porque apuntaría a un ejecutable que ya no
        /// existe, y añade el submenú de perfiles si la creó una versión que no lo tenía.
        /// </summary>
        public void Repair(string executable, IReadOnlyList<CleanProfile> profiles)
        {
            if (!IsRegistered) return;

            if (RegisteredExecutable is not string current || !File.Exists(current))
            {
                Register(executable, profiles);
                return;
            }

            using var existing = Registry.CurrentUser.OpenSubKey(ProfilesKey);
            if (existing is null) RegisterProfiles(current, profiles);
        }

        private string? RegisteredExecutable
        {
            get
            {
                using var command = Registry.CurrentUser.OpenSubKey(_key + @"\command");
                string[]? parts = (command?.GetValue(null) as string)?.Split('"');
                return parts?.Length > 1 ? parts[1] : null;
            }
        }

        private void RegisterProfiles(string executable, IReadOnlyList<CleanProfile> profiles)
        {
            Registry.CurrentUser.DeleteSubKeyTree(ProfilesKey, throwOnMissingSubKey: false);
            if (profiles.Count == 0) return;

            using var key = Registry.CurrentUser.CreateSubKey(ProfilesKey);
            key.SetValue("MUIVerb", Strings.ExplorerProfilesVerb);
            key.SetValue("Icon", $"\"{executable}\"");
            key.SetValue("MultiSelectModel", "Player");

            // Vacío: los elementos del submenú son los de la subclave «shell».
            key.SetValue("SubCommands", string.Empty);

            for (int i = 0; i < profiles.Count; i++)
            {
                // El Explorador los ordena por el nombre de la clave.
                using var item = key.CreateSubKey($@"shell\{i:000}");
                item.SetValue("MUIVerb", profiles[i].Name.Replace("&", "&&", StringComparison.Ordinal));
                item.SetValue("MultiSelectModel", "Player");

                using var command = item.CreateSubKey("command");
                command.SetValue(null, $"\"{executable}\" {ProfileArgument} \"{profiles[i].Name}\" \"%1\"");
            }
        }
    }
}
