using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Estado de un archivo justo después de una operación, para saber si alguien lo ha tocado desde entonces.</summary>
    public readonly record struct FileStamp(long Length, DateTime LastWriteUtc)
    {
        public static FileStamp Of(string path)
        {
            var info = new FileInfo(path);
            return new FileStamp(info.Length, info.LastWriteTimeUtc);
        }
    }

    /// <summary>Un paso reversible sobre un archivo.</summary>
    /// <param name="Path">Archivo tal como quedó tras la operación.</param>
    public abstract record UndoStep(string Path);

    /// <summary>Se renombró: deshacer le devuelve <paramref name="OriginalPath"/>.</summary>
    public sealed record UndoRename(string Path, string OriginalPath) : UndoStep(Path);

    /// <summary>Se modificó: deshacer pone en su lugar <paramref name="BackupPath"/>.</summary>
    public sealed record UndoRestore(string Path, string BackupPath, FileStamp Stamp) : UndoStep(Path);

    /// <summary>Se creó una copia: deshacer la elimina. El original nunca se tocó.</summary>
    public sealed record UndoCreatedCopy(string Path, FileStamp Stamp) : UndoStep(Path);

    public sealed record UndoOperation(string Description, IReadOnlyList<UndoStep> Steps);

    /// <summary>Resultado de deshacer un paso; <paramref name="Error"/> es null si salió bien.</summary>
    public sealed record UndoResult(UndoStep Step, string? Error);

    /// <summary>
    /// Operaciones que se pueden deshacer, de la más reciente a la más antigua. Dura lo que la sesión.
    /// </summary>
    public sealed class UndoHistory
    {
        private readonly Stack<UndoOperation> _operations = new();

        public UndoOperation? Last => _operations.TryPeek(out var operation) ? operation : null;

        public void Push(string description, IEnumerable<UndoStep> steps)
        {
            var list = steps.ToList();
            if (list.Count > 0) _operations.Push(new UndoOperation(description, list));
        }

        /// <summary>Deshace la última operación. Un paso que falla no impide los demás.</summary>
        public IReadOnlyList<UndoResult> UndoLast()
        {
            if (!_operations.TryPop(out var operation)) return Array.Empty<UndoResult>();

            var results = operation.Steps.Reverse().Select(step => new UndoResult(step, TryUndo(step))).ToList();

            // Lo que no se pudo deshacer (archivo abierto, disco desconectado) queda para reintentarlo.
            var failed = results.Where(result => result.Error is not null).Select(result => result.Step).Reverse().ToList();
            if (failed.Count > 0) _operations.Push(operation with { Steps = failed });

            return results;
        }

        /// <summary>Olvida la última operación, por ejemplo si ya no se puede deshacer.</summary>
        public void DiscardLast() => _operations.TryPop(out _);

        private static string? TryUndo(UndoStep step)
        {
            try
            {
                if (!File.Exists(step.Path)) return CoreStrings.CleanFileMissing;

                switch (step)
                {
                    case UndoRename rename:
                        File.Move(rename.Path, rename.OriginalPath, overwrite: false);
                        break;

                    case UndoRestore restore:
                        if (!File.Exists(restore.BackupPath)) return CoreStrings.UndoBackupMissing;
                        if (FileStamp.Of(restore.Path) != restore.Stamp) return CoreStrings.UndoModified;
                        DateTime creation = File.GetCreationTimeUtc(restore.BackupPath);
                        SafeFileWriter.SwapByRenaming(restore.BackupPath, restore.Path);
                        RestoreCreationTime(restore.Path, creation);
                        break;

                    case UndoCreatedCopy copy:
                        if (FileStamp.Of(copy.Path) != copy.Stamp) return CoreStrings.UndoModified;
                        File.Delete(copy.Path);
                        break;
                }

                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Windows puede asignar a un archivo recién renombrado la fecha de creación del que tenía antes
        /// ese nombre («tunneling» de NTFS), que aquí es la ya normalizada: se vuelve a poner la original.
        /// </summary>
        private static void RestoreCreationTime(string path, DateTime creationUtc)
        {
            try
            {
                File.SetCreationTimeUtc(path, creationUtc);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // El contenido ya está restaurado: no se da por fallido solo por la fecha.
            }
        }
    }

    /// <summary>
    /// Copias temporales para deshacer las ediciones por lotes. Contienen los metadatos originales,
    /// así que se guardan en la carpeta local del usuario y se borran al cerrar la aplicación.
    /// </summary>
    public sealed class UndoStore : IDisposable
    {
        private readonly string _root;
        private readonly string _folder;
        private int _counter;

        public UndoStore(string? root = null)
        {
            _root = root ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MetadataManager", "deshacer");
            _folder = Path.Combine(_root, Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Copia el archivo y devuelve la ruta de la copia. Lanza si no hay espacio.</summary>
        public string Save(string path)
        {
            Directory.CreateDirectory(_folder);

            int number = System.Threading.Interlocked.Increment(ref _counter);
            string copy = Path.Combine(_folder, number.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(path));

            File.Copy(path, copy, overwrite: true);
            File.SetCreationTime(copy, File.GetCreationTime(path));
            return copy;
        }

        /// <summary>Borra las copias de sesiones que terminaron sin limpiar, por ejemplo tras un cierre forzado.</summary>
        public void PurgeAbandoned()
        {
            if (!Directory.Exists(_root)) return;

            foreach (string folder in Directory.GetDirectories(_root))
            {
                if (int.TryParse(Path.GetFileName(folder), out int id) && !IsRunning(id)) TryDelete(folder);
            }
        }

        private static bool IsRunning(int id)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return true;
            }
        }

        private static void TryDelete(string folder)
        {
            try
            {
                foreach (string file in Directory.GetFiles(folder)) File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Se volverá a intentar en el próximo arranque.
            }
        }

        public void Dispose()
        {
            if (Directory.Exists(_folder)) TryDelete(_folder);
        }
    }
}
