using Microsoft.Win32;
using MetadataManager.Resources;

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

        private const string DefaultKey = @"Software\Classes\*\shell\MetadataManager.Limpiar";
        private readonly string _key;

        public ExplorerMenu(string key = DefaultKey) => _key = key;

        public bool IsRegistered
        {
            get
            {
                using var key = Registry.CurrentUser.OpenSubKey(_key + @"\command");
                return key is not null;
            }
        }

        public void Register(string executable)
        {
            using var key = Registry.CurrentUser.CreateSubKey(_key);
            key.SetValue("MUIVerb", Strings.ExplorerVerb);
            key.SetValue("Icon", $"\"{executable}\"");

            // Sin esto el Explorador oculta la entrada al seleccionar más de 15 archivos.
            key.SetValue("MultiSelectModel", "Player");

            using var command = key.CreateSubKey("command");
            command.SetValue(null, $"\"{executable}\" {CleanArgument} \"%1\"");
        }

        public void Unregister() => Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);

        /// <summary>Si el programa se movió de carpeta, la entrada apuntaría a un ejecutable que ya no existe.</summary>
        public void RepairIfMoved(string executable)
        {
            using (var command = Registry.CurrentUser.OpenSubKey(_key + @"\command"))
            {
                if (command?.GetValue(null) is not string current) return;

                string[] parts = current.Split('"');
                if (parts.Length > 1 && File.Exists(parts[1])) return;
            }

            Register(executable);
        }
    }
}
