using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using MetadataManager.Resources;
using Microsoft.Win32;

namespace MetadataManager.Services
{
    /// <summary>Forma en que está puesto el programa en el equipo, que decide cómo se actualiza.</summary>
    public enum UpdateKind
    {
        /// <summary>Compilación sin publicar o carpeta sin permiso de escritura: solo se puede abrir la página de descarga.</summary>
        Manual,

        /// <summary>Se instaló con el instalador: se ejecuta el de la versión nueva.</summary>
        Installer,

        /// <summary>Un único ejecutable: se sustituye por el nuevo.</summary>
        Portable
    }

    /// <summary>Actualización descargada y comprobada, lista para aplicarse cuando se cierre el programa.</summary>
    public sealed record PendingUpdate(UpdateKind Kind, string File, string Target)
    {
        /// <summary>
        /// Inicia la actualización, que vuelve a abrir el programa al terminar. Se llama justo antes de salir:
        /// Windows no deja sustituir un ejecutable en uso.
        /// </summary>
        public void Start()
        {
            var start = new ProcessStartInfo(File) { UseShellExecute = false };
            foreach (string argument in Arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start);
        }

        /// <summary>/REABRIR lo atiende instalador\MetadataManager.iss; el otro argumento, el propio programa.</summary>
        internal IReadOnlyList<string> Arguments => Kind == UpdateKind.Installer
            ? new[] { "/SILENT", "/NORESTART", "/REABRIR=1" }
            : new[] { UpdateInstaller.ReplaceArgument, Target };
    }

    /// <summary>
    /// Descarga la versión nueva desde las releases de GitHub, comprueba su hash con SHA256SUMS y la aplica.
    /// Las direcciones se forman aquí con el número de versión: no se usa ninguna recibida.
    /// </summary>
    public static class UpdateInstaller
    {
        /// <summary>
        /// Argumento con el que se abre el portable descargado para que sustituya al anterior. Lo escribe la
        /// versión vieja y lo lee la nueva: si se cambia, las versiones ya publicadas no podrán actualizarse.
        /// </summary>
        public const string ReplaceArgument = "--actualizar";

        private const string Releases = "https://github.com/FranciscoFdez05/MetadataManager/releases/download";
        private const string FolderPrefix = "MetadataManager-actualizacion-";

        /// <summary>Clave que crea el instalador; el identificador es el AppGuid de MetadataManager.iss.</summary>
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7C0E4B52-6A1D-4F0B-9E57-2D8B3A916F44}_is1";

        /// <summary>Tiempo máximo sin recibir datos. La descarga completa no tiene límite.</summary>
        private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

        public static UpdateKind Detect(string executable)
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);
            return Detect(executable, key?.GetValue("InstallLocation") as string);
        }

        internal static UpdateKind Detect(string executable, string? installLocation)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(executable))!;

            // El ejecutable único lleva las bibliotecas dentro; si están al lado, es una compilación de desarrollo.
            if (File.Exists(Path.Combine(folder, "MetadataManager.Core.dll")) || !IsWritable(folder)) return UpdateKind.Manual;

            return !string.IsNullOrWhiteSpace(installLocation)
                && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(installLocation)),
                    Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase)
                    ? UpdateKind.Installer
                    : UpdateKind.Portable;
        }

        internal static string FileName(Version version, UpdateKind kind, Architecture architecture) =>
            $"MetadataManager-{version.ToString(3)}-win-{architecture.ToString().ToLowerInvariant()}-{(kind == UpdateKind.Installer ? "setup" : "portable")}.exe";

        /// <summary>Descarga y comprueba la versión indicada. El progreso va de 0 a 100.</summary>
        /// <exception cref="HttpRequestException">No hay conexión o falta el archivo en la release.</exception>
        /// <exception cref="InvalidDataException">El archivo no coincide con el hash publicado.</exception>
        public static async Task<PendingUpdate> DownloadAsync(Version version, UpdateKind kind, string executable,
            IProgress<int>? progress = null, HttpMessageHandler? handler = null, CancellationToken cancellationToken = default)
        {
            if (kind == UpdateKind.Manual) throw new ArgumentOutOfRangeException(nameof(kind));

            string name = FileName(version, kind, RuntimeInformation.ProcessArchitecture);
            string address = $"{Releases}/v{version.ToString(3)}/";
            string folder = Directory.CreateTempSubdirectory(FolderPrefix).FullName;

            // Se reinicia con cada bloque recibido, para no esperar siempre a una conexión que se ha quedado parada.
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            stall.CancelAfter(StallTimeout);

            try
            {
                using var client = UpdateChecker.CreateClient(handler);
                string expected = FindHash(await client.GetStringAsync(address + "SHA256SUMS", stall.Token).ConfigureAwait(false), name)
                    ?? throw new InvalidDataException(CoreStrings.UpdateHashMissing);

                string file = Path.Combine(folder, name);
                string actual = await DownloadFileAsync(client, address + name, file, progress, stall).ConfigureAwait(false);
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(CoreStrings.UpdateHashMismatch);

                return new PendingUpdate(kind, file, Path.GetFullPath(executable));
            }
            catch (Exception ex)
            {
                TryDelete(folder);
                if (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
                    throw new HttpRequestException(CoreStrings.UpdateStalled, new TimeoutException(ex.Message, ex));
                throw;
            }
        }

        private static async Task<string> DownloadFileAsync(HttpClient client, string address, string path,
            IProgress<int>? progress, CancellationTokenSource stall)
        {
            stall.CancelAfter(StallTimeout);
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, stall.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            long? total = response.Content.Headers.ContentLength;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var source = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
            using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            var buffer = new byte[128 * 1024];
            long done = 0;
            int percent = 0, read;

            while ((read = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false)) > 0)
            {
                stall.CancelAfter(StallTimeout);
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), stall.Token).ConfigureAwait(false);

                done += read;
                int current = total > 0 ? (int)Math.Min(100, done * 100 / total.Value) : 0;
                if (current > percent) progress?.Report(percent = current);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }

        /// <summary>Busca un archivo en SHA256SUMS, con líneas «hash  nombre».</summary>
        internal static string? FindHash(string sums, string name)
        {
            foreach (string line in sums.Split('\n'))
            {
                string[] parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && parts[0].Length == 64 && parts[1] == name) return parts[0];
            }

            return null;
        }

        /// <summary>
        /// Pone <paramref name="source"/> en el lugar de <paramref name="target"/>. Espera a que se cierre el programa
        /// anterior, que mantiene bloqueado su ejecutable. Si no se puede, el anterior queda intacto.
        /// </summary>
        public static void Replace(string source, string target, TimeSpan wait)
        {
            // Primero se copia al lado: el cambio final es inmediato y nunca deja un ejecutable a medias.
            string temporary = target + ".nuevo";
            var elapsed = Stopwatch.StartNew();

            try
            {
                File.Copy(source, temporary, overwrite: true);

                while (true)
                {
                    try
                    {
                        File.Move(temporary, target, overwrite: true);
                        return;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && elapsed.Elapsed < wait)
                    {
                        Thread.Sleep(200);
                    }
                }
            }
            finally
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine("Actualizaciones: " + ex.Message);
                }
            }
        }

        /// <summary>Borra las descargas de actualizaciones anteriores. Las recientes pueden estar en uso.</summary>
        public static void PurgeDownloads()
        {
            try
            {
                foreach (string folder in Directory.GetDirectories(Path.GetTempPath(), FolderPrefix + "*"))
                {
                    if (Directory.GetCreationTimeUtc(folder) < DateTime.UtcNow.AddDays(-1)) TryDelete(folder);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine("Actualizaciones: " + ex.Message);
            }
        }

        private static bool IsWritable(string folder)
        {
            try
            {
                using var probe = new FileStream(Path.Combine(folder, Path.GetRandomFileName()), FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void TryDelete(string folder)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine("Actualizaciones: " + ex.Message);
            }
        }
    }
}
