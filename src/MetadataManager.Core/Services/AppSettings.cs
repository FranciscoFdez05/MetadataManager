using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MetadataManager.Services
{
    /// <summary>Qué se hace con el archivo original al limpiarlo.</summary>
    public enum CleanOutputMode
    {
        /// <summary>Se sobrescribe el original.</summary>
        Overwrite,

        /// <summary>Se guarda una copia del original con extensión .bak y luego se sobrescribe.</summary>
        Backup,

        /// <summary>El original no se toca: se limpia una copia nueva junto a él.</summary>
        Copy
    }

    /// <summary>Colores de la interfaz.</summary>
    public enum AppTheme
    {
        /// <summary>El que tenga elegido Windows para las aplicaciones.</summary>
        Auto,
        Light,
        Dark
    }

    /// <summary>Preferencias persistentes de la aplicación.</summary>
    public sealed class AppSettings
    {
        /// <summary>"auto", "es" o "en".</summary>
        public string Language { get; set; } = "auto";

        public AppTheme Theme { get; set; } = AppTheme.Auto;

        /// <summary>Consulta en GitHub una vez al día si hay una versión nueva. Solo si el usuario lo activa.</summary>
        public bool CheckUpdates { get; set; }

        /// <summary>Día de la última consulta automática, en formato yyyy-MM-dd.</summary>
        public string? LastUpdateCheck { get; set; }

        private IReadOnlyList<CleanProfile>? _profiles;

        /// <summary>Perfiles de limpieza. Mientras no se cambien son los de partida, en el idioma activo.</summary>
        [JsonIgnore]
        public IReadOnlyList<CleanProfile> Profiles
        {
            get => _profiles ?? CleanProfile.Defaults;
            set => _profiles = value;
        }

        internal bool HasOwnProfiles => _profiles is not null;

        /// <summary>Fecha que se aplica a los archivos limpiados, en formato yyyy-MM-dd HH:mm:ss.</summary>
        public string NormalizationDate { get; set; } = "2000-01-01 00:00:00";

        public CleanOutputMode OutputMode { get; set; } = CleanOutputMode.Backup;

        /// <summary>Reinserta la orientación EXIF tras limpiar para que la imagen no se vea girada.</summary>
        public bool PreserveOrientation { get; set; } = true;

        /// <summary>Normaliza también las fechas del sistema de archivos.</summary>
        public bool ResetFileDates { get; set; } = true;

        public bool UseExifTool { get; set; } = true;

        /// <summary>Ruta elegida a mano para exiftool.exe; null deja la detección automática.</summary>
        public string? ExifToolPath { get; set; }

        public bool ShowThumbnail { get; set; } = true;

        public int WindowWidth { get; set; } = 1100;

        public int WindowHeight { get; set; } = 650;

        public bool WindowMaximized { get; set; }

        public int SplitterDistance { get; set; } = 340;

        public string? LastFolder { get; set; }

        /// <summary>Último patrón usado en el renombrado por lotes.</summary>
        public string RenamePattern { get; set; } = BatchRenamer.DefaultPattern;

        [JsonIgnore]
        public DateTime StandardDate =>
            DateTime.TryParseExact(NormalizationDate, "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
                ? parsed
                : new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local);

        public CleanOptions ToCleanOptions() => new()
        {
            StandardDate = StandardDate,
            PreserveOrientation = PreserveOrientation,
            ResetFileDates = ResetFileDates,
            UseExifTool = UseExifTool,
            OutputMode = OutputMode
        };

        public AppSettings Clone() => (AppSettings)MemberwiseClone();
    }

    /// <summary>
    /// Lee y escribe las preferencias en formato INI: secciones entre corchetes y
    /// pares <c>clave=valor</c>. Las claves se buscan sin distinguir mayusculas y las
    /// que falten o no se entiendan conservan su valor por defecto.
    /// </summary>
    public static class SettingsIni
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        /// <summary>Vuelca las preferencias al texto que se escribe en el archivo .ini.</summary>
        public static string Write(AppSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var text = new StringBuilder();

            text.AppendLine("; Preferencias de MetadataManager.");
            text.AppendLine("; Se reescribe al cerrar la aplicacion: los comentarios anadidos a mano se pierden.");
            text.AppendLine();

            text.AppendLine("[General]");
            text.AppendLine($"Language={settings.Language}");
            text.AppendLine($"Theme={settings.Theme}");
            text.AppendLine($"CheckUpdates={Bool(settings.CheckUpdates)}");
            text.AppendLine($"LastUpdateCheck={settings.LastUpdateCheck}");
            text.AppendLine($"ShowThumbnail={Bool(settings.ShowThumbnail)}");
            text.AppendLine($"LastFolder={settings.LastFolder}");
            text.AppendLine($"RenamePattern={settings.RenamePattern}");
            text.AppendLine();

            text.AppendLine("[Limpieza]");
            text.AppendLine($"NormalizationDate={settings.NormalizationDate}");
            text.AppendLine($"OutputMode={settings.OutputMode}");
            text.AppendLine($"PreserveOrientation={Bool(settings.PreserveOrientation)}");
            text.AppendLine($"ResetFileDates={Bool(settings.ResetFileDates)}");
            text.AppendLine();

            if (settings.HasOwnProfiles)
            {
                text.AppendLine("[Perfiles]");
                text.AppendLine($"ProfileCount={settings.Profiles.Count.ToString(CultureInfo.InvariantCulture)}");
                for (int i = 0; i < settings.Profiles.Count; i++) text.AppendLine(CultureInfo.InvariantCulture, $"Profile{i + 1}={settings.Profiles[i].Serialize()}");
                text.AppendLine();
            }

            text.AppendLine("[ExifTool]");
            text.AppendLine($"UseExifTool={Bool(settings.UseExifTool)}");
            text.AppendLine($"ExifToolPath={settings.ExifToolPath}");
            text.AppendLine();

            text.AppendLine("[Ventana]");
            text.AppendLine($"Width={settings.WindowWidth.ToString(CultureInfo.InvariantCulture)}");
            text.AppendLine($"Height={settings.WindowHeight.ToString(CultureInfo.InvariantCulture)}");
            text.AppendLine($"Maximized={Bool(settings.WindowMaximized)}");
            text.AppendLine($"SplitterDistance={settings.SplitterDistance.ToString(CultureInfo.InvariantCulture)}");

            return text.ToString();
        }

        /// <summary>Reconstruye las preferencias a partir del contenido de un archivo .ini.</summary>
        public static AppSettings Read(string content)
        {
            var settings = new AppSettings();
            var values = ParseEntries(content);

            if (values.TryGetValue("Language", out string? language) && !string.IsNullOrWhiteSpace(language))
            {
                settings.Language = language;
            }

            if (values.TryGetValue("Theme", out string? theme)
                && Enum.TryParse(theme, ignoreCase: true, out AppTheme parsedTheme) && Enum.IsDefined(parsedTheme))
            {
                settings.Theme = parsedTheme;
            }

            settings.CheckUpdates = ReadBool(values, "CheckUpdates", settings.CheckUpdates);
            settings.LastUpdateCheck = ReadPath(values, "LastUpdateCheck");
            ReadProfiles(values, settings);

            settings.ShowThumbnail = ReadBool(values, "ShowThumbnail", settings.ShowThumbnail);
            settings.LastFolder = ReadPath(values, "LastFolder");
            settings.RenamePattern = ReadPath(values, "RenamePattern") ?? settings.RenamePattern;

            if (values.TryGetValue("NormalizationDate", out string? date)
                && DateTime.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                settings.NormalizationDate = date!;
            }

            if (values.TryGetValue("OutputMode", out string? mode)
                && Enum.TryParse(mode, ignoreCase: true, out CleanOutputMode parsedMode))
            {
                settings.OutputMode = parsedMode;
            }

            settings.PreserveOrientation = ReadBool(values, "PreserveOrientation", settings.PreserveOrientation);
            settings.ResetFileDates = ReadBool(values, "ResetFileDates", settings.ResetFileDates);
            settings.UseExifTool = ReadBool(values, "UseExifTool", settings.UseExifTool);
            settings.ExifToolPath = ReadPath(values, "ExifToolPath");

            settings.WindowWidth = ReadInt(values, "Width", settings.WindowWidth);
            settings.WindowHeight = ReadInt(values, "Height", settings.WindowHeight);
            settings.WindowMaximized = ReadBool(values, "Maximized", settings.WindowMaximized);
            settings.SplitterDistance = ReadInt(values, "SplitterDistance", settings.SplitterDistance);

            return settings;
        }

        private static void ReadProfiles(IReadOnlyDictionary<string, string> values, AppSettings settings)
        {
            int count = ReadInt(values, "ProfileCount", -1);
            if (count is < 0 or > 1000) return;

            var profiles = new List<CleanProfile>();

            for (int i = 1; i <= count; i++)
            {
                if (values.TryGetValue("Profile" + i.ToString(CultureInfo.InvariantCulture), out string? text)
                    && CleanProfile.Parse(text) is CleanProfile profile
                    && CleanProfile.Find(profiles, profile.Name) is null)
                {
                    profiles.Add(profile);
                }
            }

            settings.Profiles = profiles;
        }

        /// <summary>
        /// Recorre las lineas quedandose con los pares clave=valor. Las secciones solo
        /// documentan el archivo: las claves son unicas, asi que no hacen falta para leerlas.
        /// </summary>
        private static Dictionary<string, string> ParseEntries(string content)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(content)) return values;

            foreach (string raw in content.Split('\n'))
            {
                string line = raw.Trim();

                if (line.Length == 0 || line[0] is ';' or '#' or '[') continue;

                int separator = line.IndexOf('=');
                if (separator <= 0) continue;

                // El valor puede contener '=' (rutas UNC, parametros): solo parte por el primero.
                values[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }

            return values;
        }

        private static string Bool(bool value) => value ? "true" : "false";

        private static bool ReadBool(IReadOnlyDictionary<string, string> values, string key, bool fallback) =>
            values.TryGetValue(key, out string? text) && bool.TryParse(text, out bool parsed) ? parsed : fallback;

        private static int ReadInt(IReadOnlyDictionary<string, string> values, string key, int fallback) =>
            values.TryGetValue(key, out string? text)
            && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : fallback;

        /// <summary>Una ruta vacia en el .ini equivale a "sin valor".</summary>
        private static string? ReadPath(IReadOnlyDictionary<string, string> values, string key) =>
            values.TryGetValue(key, out string? text) && !string.IsNullOrWhiteSpace(text) ? text : null;
    }

    /// <summary>
    /// Carga y guarda las preferencias en %APPDATA%\MetadataManager\settings.ini.
    /// Un archivo corrupto o inaccesible nunca impide arrancar: se usan los valores por defecto.
    /// </summary>
    public static class SettingsService
    {
        public static string FilePath => Path.Combine(SettingsFolder, "settings.ini");

        /// <summary>Preferencias de versiones anteriores a la 1.4.0, que usaban JSON.</summary>
        public static string LegacyFilePath => Path.Combine(SettingsFolder, "settings.json");

        private static string SettingsFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MetadataManager");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath)) return SettingsIni.Read(File.ReadAllText(FilePath));

                var migrated = LoadLegacy();
                if (migrated is null) return new AppSettings();

                // Se conserva el settings.json por si el usuario vuelve a una version anterior.
                Save(migrated);
                return migrated;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                Directory.CreateDirectory(SettingsFolder);

                // Se escribe aparte y se sustituye: un corte a mitad no deja las preferencias vacías.
                string temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, SettingsIni.Write(settings), Encoding.UTF8);
                File.Move(temporary, FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // No poder guardar preferencias no debe interrumpir el trabajo del usuario.
            }
        }

        /// <summary>Lee el settings.json de versiones anteriores para no perder las preferencias.</summary>
        private static AppSettings? LoadLegacy()
        {
            if (!File.Exists(LegacyFilePath)) return null;

            try
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(LegacyFilePath));
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
