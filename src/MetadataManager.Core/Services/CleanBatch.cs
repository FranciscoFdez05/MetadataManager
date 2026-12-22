using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MetadataManager.Services
{
    /// <summary>Limpieza de varios archivos a la vez, compartida por la ventana principal y el menú del Explorador.</summary>
    public static class CleanBatch
    {
        /// <summary>Suficiente para solapar disco y ExifTool sin saturar el equipo.</summary>
        private static readonly int Parallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

        /// <summary>
        /// Limpia los archivos y devuelve los resultados en el orden recibido. Al cancelar no lanza:
        /// devuelve los que dio tiempo a terminar.
        /// </summary>
        /// <param name="progress">Recibe cada resultado en cuanto termina.</param>
        public static async Task<IReadOnlyList<CleanResult>> RunAsync(
            IReadOnlyList<string> paths,
            CleanOptions options,
            IProgress<CleanResult>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(paths);
            var results = new CleanResult?[paths.Count];

            try
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, paths.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellationToken },
                    async (index, token) =>
                    {
                        var result = await MetadataCleaner.CleanAsync(paths[index], options, token).ConfigureAwait(false);
                        results[index] = result;
                        progress?.Report(result);
                    }).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Lo terminado se conserva.
            }

            return results.OfType<CleanResult>().ToList();
        }

        /// <summary>Pasos para deshacer una limpieza. Si se sobrescribió sin copia no hay nada que restaurar.</summary>
        public static IEnumerable<UndoStep> BuildUndo(IEnumerable<CleanResult> results)
        {
            foreach (var result in results.Where(result => result.Success && System.IO.File.Exists(result.OutputPath)))
            {
                var stamp = FileStamp.Of(result.OutputPath);

                if (result.BackupPath is not null) yield return new UndoRestore(result.OutputPath, result.BackupPath, stamp);
                else if (!string.Equals(result.Path, result.OutputPath, StringComparison.OrdinalIgnoreCase)) yield return new UndoCreatedCopy(result.OutputPath, stamp);
            }
        }
    }
}
