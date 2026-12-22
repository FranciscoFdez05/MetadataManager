using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace MetadataManager.Services
{
    /// <summary>Datos de un archivo que pueden formar parte de su nombre nuevo.</summary>
    /// <param name="Date">Fecha de captura o, si no la tiene, la de modificación.</param>
    public sealed record RenameSource(string Path, DateTime Date, string Camera);

    /// <summary>Cambio de nombre previsto. No toca el disco hasta <see cref="BatchRenamer.Apply"/>.</summary>
    public sealed record RenameStep(string Source, string Destination)
    {
        public bool HasChanges => !string.Equals(Source, Destination, StringComparison.Ordinal);
    }

    /// <summary>Resultado de un cambio de nombre; <paramref name="Error"/> es null si salió bien.</summary>
    public sealed record RenameResult(RenameStep Step, string? Error);

    /// <summary>
    /// Renombrado por lotes a partir de un patrón con la fecha de captura, la cámara, el nombre
    /// original y un contador. Nunca sobrescribe: si un nombre está ocupado, lo numera.
    /// </summary>
    public static partial class BatchRenamer
    {
        public const string DefaultPattern = "{fecha}_{hora}_{nombre}";

        /// <summary>Margen para la carpeta, la extensión y el número que se añade a los repetidos.</summary>
        private const int MaxNameLength = 150;

        /// <summary>Lee los datos necesarios de cada archivo. Consulta el disco: debe llamarse en segundo plano.</summary>
        public static IReadOnlyList<RenameSource> Read(IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(paths);

            return paths
                .AsParallel().AsOrdered().WithCancellation(cancellationToken)
                .Select(ReadSource)
                .ToList();
        }

        private static RenameSource ReadSource(string path)
        {
            DateTime date = File.GetLastWriteTime(path);
            string camera = string.Empty;

            try
            {
                var directories = SharedFile.ReadMetadata(path);
                camera = directories.OfType<ExifIfd0Directory>().FirstOrDefault()?.GetDescription(ExifDirectoryBase.TagModel) ?? string.Empty;

                foreach (var directory in directories.OfType<ExifSubIfdDirectory>())
                {
                    if (!directory.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out DateTime captured)) continue;
                    date = captured;
                    break;
                }
            }
            catch (Exception ex) when (ex is ImageProcessingException or IOException or UnauthorizedAccessException)
            {
                // Sin metadatos legibles se usa la fecha del archivo.
            }

            return new RenameSource(path, date, camera.Trim());
        }

        /// <summary>Calcula los nombres nuevos, en el mismo orden recibido.</summary>
        public static IReadOnlyList<RenameStep> Plan(IReadOnlyList<RenameSource> sources, string pattern)
        {
            ArgumentNullException.ThrowIfNull(sources);

            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var steps = new List<RenameStep>(sources.Count);
            int digits = Math.Max(3, sources.Count.ToString(CultureInfo.InvariantCulture).Length);

            for (int index = 0; index < sources.Count; index++)
            {
                var source = sources[index];
                string folder = Path.GetDirectoryName(source.Path) ?? string.Empty;
                string extension = Path.GetExtension(source.Path);
                string name = BuildName(source, pattern, (index + 1).ToString("D" + digits, CultureInfo.InvariantCulture));

                string destination = Path.Combine(folder, name + extension);

                for (int copy = 2; IsTaken(destination, source.Path, taken); copy++)
                {
                    destination = Path.Combine(folder, $"{name} ({copy}){extension}");
                }

                taken.Add(destination);
                steps.Add(new RenameStep(source.Path, destination));
            }

            return steps;
        }

        /// <summary>El nombre actual del propio archivo no cuenta como ocupado.</summary>
        private static bool IsTaken(string destination, string source, HashSet<string> taken)
        {
            if (taken.Contains(destination)) return true;
            if (string.Equals(destination, source, StringComparison.OrdinalIgnoreCase)) return false;

            return File.Exists(destination) || System.IO.Directory.Exists(destination);
        }

        /// <summary>Renombra los archivos. Un fallo no detiene el resto.</summary>
        public static IReadOnlyList<RenameResult> Apply(IEnumerable<RenameStep> steps, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(steps);
            var results = new List<RenameResult>();

            foreach (var step in steps.Where(step => step.HasChanges))
            {
                // Al cancelar se devuelve lo ya hecho: quien llama necesita saber las rutas nuevas.
                if (cancellationToken.IsCancellationRequested) break;

                string? error = null;

                try
                {
                    // Sin sobrescritura: si alguien ocupó el nombre entretanto, falla y no se pierde nada.
                    File.Move(step.Source, step.Destination, overwrite: false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    error = ex.Message;
                }

                results.Add(new RenameResult(step, error));
                progress?.Report(results.Count);
            }

            return results;
        }

        private static string BuildName(RenameSource source, string pattern, string number)
        {
            string original = Path.GetFileNameWithoutExtension(source.Path);

            string name = Token().Replace(pattern ?? string.Empty, match => match.Groups[1].Value.ToLowerInvariant() switch
            {
                "fecha" or "date" => source.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "hora" or "time" => source.Date.ToString("HH-mm-ss", CultureInfo.InvariantCulture),
                "camara" or "cámara" or "camera" => source.Camera,
                "nombre" or "name" => original,
                "n" => number,
                _ => match.Value
            });

            foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '-');
            if (name.Length > MaxNameLength) name = name[..MaxNameLength];

            // Un campo vacío (sin cámara) deja separadores sueltos en los extremos; Windows, además,
            // no admite puntos ni espacios al final.
            name = name.Trim(' ', '_', '-').TrimEnd('.', ' ');

            return name.Length == 0 ? original : name;
        }

        [GeneratedRegex(@"\{(\w+)\}")]
        private static partial Regex Token();
    }
}
