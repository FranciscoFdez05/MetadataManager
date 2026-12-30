using System.Globalization;
using MetadataManager.Cli.Resources;
using MetadataManager.Services;

namespace MetadataManager.Cli
{
    internal enum Command
    {
        Help,
        Version,
        Licenses,
        Clean,
        Analyze
    }

    /// <summary>La orden no se entiende. El mensaje se muestra tal cual.</summary>
    internal sealed class UsageException : Exception
    {
        public UsageException(string message) : base(message)
        {
        }
    }

    /// <summary>Orden ya interpretada. Todas las palabras se aceptan en español y en inglés.</summary>
    internal sealed class CommandOptions
    {
        /// <summary>Nombre de cada tipo de dato en la línea de comandos y en el JSON; no cambia con el idioma.</summary>
        public static readonly IReadOnlyDictionary<PrivacyKind, string> KindNames = new Dictionary<PrivacyKind, string>
        {
            [PrivacyKind.Location] = "ubicacion",
            [PrivacyKind.Person] = "personas",
            [PrivacyKind.SerialNumber] = "serie",
            [PrivacyKind.Comment] = "comentarios",
            [PrivacyKind.Device] = "dispositivo",
            [PrivacyKind.Software] = "programa",
            [PrivacyKind.Date] = "fechas"
        };

        private static readonly Dictionary<string, PrivacyKind> KindAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["location"] = PrivacyKind.Location,
            ["ubicación"] = PrivacyKind.Location,
            ["people"] = PrivacyKind.Person,
            ["serial"] = PrivacyKind.SerialNumber,
            ["comments"] = PrivacyKind.Comment,
            ["device"] = PrivacyKind.Device,
            ["software"] = PrivacyKind.Software,
            ["dates"] = PrivacyKind.Date
        };

        public Command Command { get; private set; }

        public List<string> Paths { get; } = new();

        public bool Recursive { get; private set; }

        public bool Json { get; private set; }

        /// <summary>Por defecto se crea una copia: es el único modo que no toca los originales.</summary>
        public CleanOptions Clean { get; } = new() { OutputMode = CleanOutputMode.Copy };

        public static CommandOptions Parse(IReadOnlyList<string> args, IReadOnlyList<CleanProfile> profiles)
        {
            var options = new CommandOptions();
            if (args.Count == 0) return options;

            options.Command = args[0].ToLowerInvariant() switch
            {
                "limpiar" or "clean" => Command.Clean,
                "analizar" or "analyze" => Command.Analyze,
                "ayuda" or "help" or "--ayuda" or "--help" or "-h" or "-?" or "/?" => Command.Help,
                "--version" or "--versión" => Command.Version,
                "licencias" or "licenses" => Command.Licenses,
                _ => throw new UsageException(Format(CliStrings.UnknownCommand, args[0]))
            };

            if (options.Command is not (Command.Clean or Command.Analyze)) return options;

            bool onlyPaths = false;

            for (int i = 1; i < args.Count; i++)
            {
                string argument = args[i];

                if (onlyPaths || !argument.StartsWith('-'))
                {
                    options.Paths.Add(argument);
                    continue;
                }

                string Value() => ++i < args.Count ? args[i] : throw new UsageException(Format(CliStrings.MissingValue, argument));

                switch (argument.ToLowerInvariant())
                {
                    case "--":
                        onlyPaths = true;   // para rutas que empiezan por guion
                        break;

                    case "--ayuda" or "--help" or "-h":
                        options.Command = Command.Help;
                        return options;

                    case "--recursivo" or "--recursive" or "-r":
                        options.Recursive = true;
                        break;

                    case "--json":
                        options.Json = true;
                        break;

                    default:
                        if (options.Command != Command.Clean || !options.ReadCleanOption(argument, Value, profiles))
                        {
                            throw new UsageException(Format(CliStrings.UnknownOption, argument));
                        }

                        break;
                }
            }

            if (options.Paths.Count == 0) throw new UsageException(CliStrings.MissingPaths);
            return options;
        }

        private bool ReadCleanOption(string argument, Func<string> value, IReadOnlyList<CleanProfile> profiles)
        {
            switch (argument.ToLowerInvariant())
            {
                case "--modo" or "--mode":
                    string mode = value();
                    Clean.OutputMode = mode.ToLowerInvariant() switch
                    {
                        "copia" or "copy" => CleanOutputMode.Copy,
                        "bak" => CleanOutputMode.Backup,
                        "sobrescribir" or "overwrite" => CleanOutputMode.Overwrite,
                        _ => throw new UsageException(Format(CliStrings.InvalidMode, mode))
                    };
                    return true;

                case "--perfil" or "--profile":
                    string name = value();
                    var profile = CleanProfile.Find(profiles, name)
                        ?? throw new UsageException(Format(CliStrings.UnknownProfile, name, string.Join(", ", profiles.Select(item => $"«{item.Name}»"))));
                    SetKinds(profile.Kinds);
                    return true;

                case "--tipos" or "--kinds":
                    SetKinds(ParseKinds(value()));
                    return true;

                case "--fecha" or "--date":
                    string date = value();
                    if (!DateTime.TryParseExact(date, new[] { "yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    {
                        throw new UsageException(Format(CliStrings.InvalidDate, date));
                    }

                    Clean.StandardDate = DateTime.SpecifyKind(parsed, DateTimeKind.Local);
                    return true;

                case "--conservar-fechas" or "--keep-dates":
                    Clean.ResetFileDates = false;
                    return true;

                case "--sin-exiftool" or "--no-exiftool":
                    Clean.UseExifTool = false;
                    return true;

                default:
                    return false;
            }
        }

        private void SetKinds(IReadOnlySet<PrivacyKind> kinds)
        {
            if (Clean.Kinds is not null) throw new UsageException(CliStrings.KindsTwice);
            Clean.Kinds = kinds;
        }

        private static HashSet<PrivacyKind> ParseKinds(string text)
        {
            var kinds = new HashSet<PrivacyKind>();

            foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var known = KindNames.Where(item => string.Equals(item.Value, part, StringComparison.OrdinalIgnoreCase)).ToList();

                if (known.Count > 0) kinds.Add(known[0].Key);
                else if (KindAliases.TryGetValue(part, out var kind)) kinds.Add(kind);
                else throw new UsageException(Format(CliStrings.UnknownKind, part, string.Join(", ", KindNames.Values)));
            }

            return kinds.Count > 0 ? kinds : throw new UsageException(Format(CliStrings.UnknownKind, text, string.Join(", ", KindNames.Values)));
        }

        internal static string Format(string format, params object?[] arguments) =>
            string.Format(CultureInfo.CurrentCulture, format, arguments);
    }
}
