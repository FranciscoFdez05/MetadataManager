using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Resultado de editar un archivo del lote.</summary>
    /// <param name="Undo">Cómo deshacerlo; null si no llegó a modificarse.</param>
    public sealed record BatchEditResult(string Path, string? Error, UndoRestore? Undo);

    /// <summary>
    /// Escribe las mismas etiquetas en muchos archivos, o desplaza sus fechas de captura.
    /// Necesita ExifTool. Antes de tocar cada archivo guarda una copia para poder deshacer.
    /// </summary>
    public static class BatchTagEditor
    {
        /// <summary>Etiquetas de lista: cada elemento se escribe por separado.</summary>
        private const string KeywordsTag = "XMP:Subject";

        /// <summary>Órdenes de ExifTool para asignar valores. Un valor vacío borra la etiqueta.</summary>
        public static IReadOnlyList<string> BuildAssignments(IEnumerable<KeyValuePair<string, string>> values)
        {
            var arguments = new List<string>();

            foreach (var (tag, value) in values)
            {
                string[] items = tag == KeywordsTag
                    ? value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    : new[] { value.Trim() };

                if (items.Length == 0) items = new[] { string.Empty };
                arguments.AddRange(items.Select(item => $"-{tag}={item}"));
            }

            return arguments;
        }

        /// <summary>Orden de ExifTool que suma o resta un intervalo a las fechas de captura.</summary>
        public static IReadOnlyList<string> BuildShift(TimeSpan shift)
        {
            var amount = shift.Duration();
            string sign = shift < TimeSpan.Zero ? "-" : "+";

            return new[]
            {
                string.Format(CultureInfo.InvariantCulture, "-AllDates{0}=0:0:{1} {2}:{3}:{4}",
                    sign, amount.Days, amount.Hours, amount.Minutes, amount.Seconds)
            };
        }

        /// <summary>Aplica las órdenes a cada archivo. Un fallo no detiene el resto; al cancelar se devuelve lo ya hecho.</summary>
        public static async Task<IReadOnlyList<BatchEditResult>> ApplyAsync(
            IReadOnlyList<string> paths,
            IReadOnlyList<string> arguments,
            UndoStore store,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(paths);
            string executable = ExifTool.Locate() ?? throw new InvalidOperationException(CoreStrings.EditExifToolUnavailable);
            var results = new List<BatchEditResult>();

            foreach (string path in paths)
            {
                if (cancellationToken.IsCancellationRequested) break;

                results.Add(await ApplyOneAsync(executable, path, arguments, store).ConfigureAwait(false));
                progress?.Report(results.Count);
            }

            return results;
        }

        private static async Task<BatchEditResult> ApplyOneAsync(string executable, string path, IReadOnlyList<string> arguments, UndoStore store)
        {
            if (!ExifWritableTags.SupportsWriting(path)) return new BatchEditResult(path, CoreStrings.BatchUnsupported, null);

            string? backup = null;

            try
            {
                var before = MetadataService.Read(path);
                backup = store.Save(path);

                // No se pasa el token: cortar ExifTool a media escritura no aporta nada y el archivo es uno solo.
                var result = await ExifTool.WriteAsync(executable, path, arguments).ConfigureAwait(false);

                // ExifTool termina bien aunque no haya encontrado nada que cambiar.
                string? error = !result.Success ? result.Message
                    : MetadataComparer.Compare(before, MetadataService.Read(path)).Count == 0 ? CoreStrings.BatchNoChanges
                    : null;

                if (error is null) return new BatchEditResult(path, null, new UndoRestore(path, backup, FileStamp.Of(path)));

                File.Delete(backup);
                return new BatchEditResult(path, error, null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new BatchEditResult(path, ex.Message, null);
            }
        }
    }
}
