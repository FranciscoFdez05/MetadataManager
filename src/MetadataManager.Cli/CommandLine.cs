using System.Text.Encodings.Web;
using System.Text.Json;
using MetadataManager.Cli.Resources;
using MetadataManager.Models;
using MetadataManager.Services;

namespace MetadataManager.Cli
{
    /// <summary>Ejecuta una orden. Los resultados van a la salida normal y los avisos a la de errores.</summary>
    internal sealed class CommandLine
    {
        public const int Success = 0;

        /// <summary>Algún archivo no se pudo leer o no quedó limpio del todo.</summary>
        public const int Incomplete = 1;

        public const int WrongUsage = 2;

        public const int Cancelled = 130;

        private static readonly JsonWriterOptions JsonOptions = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private readonly TextWriter _output;
        private readonly TextWriter _errors;
        private readonly IReadOnlyList<CleanProfile> _profiles;

        public CommandLine(TextWriter output, TextWriter errors, IReadOnlyList<CleanProfile> profiles)
        {
            _output = output;
            _errors = errors;
            _profiles = profiles;
        }

        public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
        {
            CommandOptions options;

            try
            {
                options = CommandOptions.Parse(args, _profiles);
            }
            catch (UsageException ex)
            {
                _errors.WriteLine(ex.Message);
                _errors.WriteLine(CliStrings.HelpHint);
                return WrongUsage;
            }

            switch (options.Command)
            {
                case Command.Clean:
                    return await CleanAsync(options, cancellationToken).ConfigureAwait(false);

                case Command.Analyze:
                    return Analyze(options, cancellationToken);

                case Command.Version:
                    _output.WriteLine(typeof(CommandLine).Assembly.GetName().Version?.ToString(3));
                    return Success;

                case Command.Licenses:
                    _output.WriteLine(ReadResource("LICENSE"));
                    _output.WriteLine(ReadResource("THIRD-PARTY-NOTICES.txt"));
                    return Success;

                default:
                    _output.WriteLine(CommandOptions.Format(CliStrings.Help, string.Join(", ", CommandOptions.KindNames.Values)));
                    return Success;
            }
        }

        private async Task<int> CleanAsync(CommandOptions options, CancellationToken cancellationToken)
        {
            var (paths, missing) = FindFiles(options, path => IsCleanable(path, options.Clean));
            if (paths.Count == 0) return Nothing(options, missing);

            var progress = options.Json ? null : new LineProgress(this);
            var results = await CleanBatch.RunAsync(paths, options.Clean, progress, cancellationToken).ConfigureAwait(false);

            if (options.Json)
            {
                WriteJson(json =>
                {
                    foreach (var result in results)
                    {
                        json.WriteStartObject();
                        json.WriteString("archivo", result.Path);
                        json.WriteString("resultado", result.Success ? result.OutputPath : null);
                        json.WriteString("copia_seguridad", result.BackupPath);
                        json.WriteString("estado", Describe(result.Scope));
                        json.WriteString("mensaje", result.Message);
                        json.WriteEndObject();
                    }
                });
            }
            else
            {
                _output.WriteLine(CommandOptions.Format(CliStrings.CleanSummary,
                    results.Count(result => result.Scope == CleanScope.Complete),
                    results.Count(result => result.Scope is CleanScope.Partial or CleanScope.TimestampsOnly),
                    results.Count(result => result.Scope == CleanScope.Failed)));
            }

            if (cancellationToken.IsCancellationRequested) return Cancelled;
            return missing || results.Any(result => result.Scope != CleanScope.Complete) ? Incomplete : Success;
        }

        private int Analyze(CommandOptions options, CancellationToken cancellationToken)
        {
            var (paths, missing) = FindFiles(options, _ => true);
            if (paths.Count == 0) return Nothing(options, missing);

            IReadOnlyList<MetadataEntry>[] files;

            try
            {
                files = MetadataService.ReadMany(paths, progress: null, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return Cancelled;
            }

            var reports = paths.Zip(files, (path, entries) => (
                Path: path,
                Findings: PrivacyAnalyzer.Analyze(entries),
                Known: PrivacyAnalyzer.IsAssessed(entries))).ToList();

            if (options.Json)
            {
                WriteJson(json =>
                {
                    foreach (var (path, findings, known) in reports)
                    {
                        json.WriteStartObject();
                        json.WriteString("archivo", path);
                        json.WriteString("riesgo", known ? Describe(PrivacyAnalyzer.OverallRisk(findings)) : null);
                        json.WriteStartArray("datos");

                        foreach (var finding in findings)
                        {
                            foreach (var entry in finding.Entries)
                            {
                                json.WriteStartObject();
                                json.WriteString("tipo", CommandOptions.KindNames[finding.Kind]);
                                json.WriteString("propiedad", entry.DisplayName);
                                json.WriteString("valor", entry.Value);
                                json.WriteEndObject();
                            }
                        }

                        json.WriteEndArray();
                        json.WriteEndObject();
                    }
                });
            }
            else
            {
                foreach (var (path, findings, known) in reports)
                {
                    _output.WriteLine($"[{(known ? DescribeForPeople(PrivacyAnalyzer.OverallRisk(findings)) : "—")}] {path}");

                    foreach (var finding in findings)
                    {
                        var values = finding.Entries.Select(entry => entry.Value).Distinct(StringComparer.OrdinalIgnoreCase);
                        _output.WriteLine($"    {PrivacyAnalyzer.Describe(finding.Kind)}: {string.Join("; ", values).ReplaceLineEndings(" ")}");
                    }
                }
            }

            return missing ? Incomplete : Success;
        }

        /// <summary>Nada que hacer: es un error solo si alguna ruta indicada no existe.</summary>
        private int Nothing(CommandOptions options, bool missing)
        {
            if (options.Json) WriteJson(_ => { });
            else _errors.WriteLine(CliStrings.NoFiles);
            return missing ? Incomplete : Success;
        }

        /// <summary>
        /// Un archivo indicado a mano se procesa siempre; los de una carpeta, solo si cumplen el filtro.
        /// </summary>
        private (List<string> Paths, bool Missing) FindFiles(CommandOptions options, Func<string, bool> filter)
        {
            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool missing = false;

            foreach (string argument in options.Paths)
            {
                try
                {
                    string path = Path.GetFullPath(argument);

                    if (File.Exists(path))
                    {
                        if (seen.Add(path)) paths.Add(path);
                        continue;
                    }

                    if (Directory.Exists(path))
                    {
                        IEnumerable<string> found = options.Recursive ? FileScanner.EnumerateFiles(path) : Directory.GetFiles(path);
                        paths.AddRange(found.Where(filter).Where(seen.Add).Order(StringComparer.OrdinalIgnoreCase));
                        continue;
                    }

                    _errors.WriteLine(CommandOptions.Format(CliStrings.NotFound, argument));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    _errors.WriteLine($"{argument}: {ex.Message}");
                }

                missing = true;
            }

            return (paths, missing);
        }

        /// <summary>
        /// En una carpeta solo se tocan los formatos que se saben limpiar y, en modo copia, se saltan
        /// las copias ya limpias: repetir la orden no debe crear copias de las copias.
        /// </summary>
        private static bool IsCleanable(string path, CleanOptions options)
        {
            if (options.OutputMode == CleanOutputMode.Copy && MetadataCleaner.IsCleanCopy(path)) return false;
            return MetadataCleaner.Supports(path, options.UseExifTool);
        }

        private void WriteJson(Action<Utf8JsonWriter> writeItems)
        {
            using var buffer = new MemoryStream();

            using (var json = new Utf8JsonWriter(buffer, JsonOptions))
            {
                json.WriteStartArray();
                writeItems(json);
                json.WriteEndArray();
            }

            _output.WriteLine(System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length));
        }

        private static string Describe(CleanScope scope) => scope switch
        {
            CleanScope.Complete => "completo",
            CleanScope.Partial => "parcial",
            CleanScope.TimestampsOnly => "solo_fechas",
            _ => "error"
        };

        private static string Describe(PrivacyRisk risk) => risk switch
        {
            PrivacyRisk.High => "alto",
            PrivacyRisk.Medium => "medio",
            PrivacyRisk.Low => "bajo",
            _ => "ninguno"
        };

        private static string DescribeForPeople(PrivacyRisk risk) => risk switch
        {
            PrivacyRisk.High => CliStrings.RiskHigh,
            PrivacyRisk.Medium => CliStrings.RiskMedium,
            PrivacyRisk.Low => CliStrings.RiskLow,
            _ => CliStrings.RiskNone
        };

        private static string ReadResource(string name)
        {
            using var stream = typeof(CommandLine).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// Escribe cada resultado en cuanto termina. Progress&lt;T&gt; no sirve aquí: sin interfaz
        /// avisa desde otro hilo y las últimas líneas podrían salir después del resumen.
        /// </summary>
        private sealed class LineProgress : IProgress<CleanResult>
        {
            private readonly CommandLine _owner;
            private readonly Lock _lock = new();

            public LineProgress(CommandLine owner) => _owner = owner;

            public void Report(CleanResult value)
            {
                bool copied = value.Success && !string.Equals(value.Path, value.OutputPath, StringComparison.OrdinalIgnoreCase);
                string name = copied ? $"{value.Path} -> {Path.GetFileName(value.OutputPath)}" : value.Path;

                lock (_lock) (value.Success ? _owner._output : _owner._errors).WriteLine($"{name}: {value.Message}");
            }
        }
    }
}
