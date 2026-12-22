using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Resultado de una invocación de ExifTool.</summary>
    public readonly record struct ExifToolResult(bool Success, string Message);

    /// <summary>
    /// Envoltorio sobre la herramienta externa ExifTool, opcional pero necesaria
    /// para leer y escribir metadatos en formatos que no sabemos reescribir.
    /// </summary>
    public static class ExifTool
    {
        private static readonly object SyncRoot = new();
        private static string? _cachedPath;
        private static string? _configuredPath;
        private static bool _searched;

        /// <summary>Procesos persistentes como máximo: coincide con la limpieza en paralelo de la interfaz.</summary>
        private const int MaxSessions = 4;

        /// <summary>Plazo máximo de una orden antes de darla por colgada.</summary>
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(2);

        private static readonly ConcurrentBag<ExifToolSession> IdleSessions = new();
        private static readonly SemaphoreSlim SessionSlots = new(MaxSessions, MaxSessions);

        /// <summary>Ruta del ejecutable si está disponible; null si no se encontró.</summary>
        public static string? Locate()
        {
            lock (SyncRoot)
            {
                if (_searched) return _cachedPath;
                _searched = true;
                _cachedPath = Search();
                return _cachedPath;
            }
        }

        public static bool IsAvailable => Locate() is not null;

        /// <summary>Versión de la herramienta conectada, o null si no hay ninguna.</summary>
        public static string? Version { get; private set; }

        /// <summary>
        /// Fija manualmente el ejecutable que debe usarse. Pasa null para volver
        /// a la detección automática.
        /// </summary>
        public static void Configure(string? path)
        {
            lock (SyncRoot)
            {
                _configuredPath = string.IsNullOrWhiteSpace(path) ? null : path;
                _searched = false;
                _cachedPath = null;
                Version = null;
            }

            CloseIdleSessions();
        }

        /// <summary>
        /// Comprueba que la ruta indicada es un ExifTool utilizable y, si lo es, la deja configurada.
        /// </summary>
        /// <param name="version">Versión detectada, o el motivo del fallo.</param>
        public static bool TryConnect(string path, out string version)
        {
            version = string.Empty;

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                version = CoreStrings.ExifToolPathMissing;
                return false;
            }

            string? detected = ReadVersion(path);

            if (detected is null)
            {
                version = CoreStrings.ExifToolNoVersion;
                return false;
            }

            Configure(path);
            Locate();
            version = detected;
            return true;
        }

        /// <summary>Olvida el resultado cacheado (por ejemplo tras instalar la herramienta).</summary>
        public static void ResetCache()
        {
            lock (SyncRoot)
            {
                _searched = false;
                _cachedPath = null;
                Version = null;
            }

            CloseIdleSessions();
        }

        /// <summary>
        /// Cierra los procesos persistentes. La aplicación lo llama al salir; si no lo hiciera,
        /// ExifTool terminaría igualmente al cerrarse su entrada estándar.
        /// </summary>
        public static void Shutdown() => CloseIdleSessions();

        private static void CloseIdleSessions()
        {
            while (IdleSessions.TryTake(out var session)) session.Dispose();
        }

        private static string? Search()
        {
            // La ruta elegida por el usuario manda sobre cualquier detección automática.
            if (_configuredPath is not null && File.Exists(_configuredPath))
            {
                string? configured = ReadVersion(_configuredPath);
                if (configured is not null)
                {
                    Version = configured;
                    return _configuredPath;
                }
            }

            // Junto al ejecutable después: permite distribuir ExifTool con la aplicación.
            // El paquete oficial para Windows se llama exiftool(-k).exe.
            var candidates = new List<string>();

            foreach (string name in new[] { "exiftool.exe", "exiftool(-k).exe" })
            {
                string local = Path.Combine(AppContext.BaseDirectory, name);
                if (File.Exists(local)) candidates.Add(local);
            }

            candidates.Add("exiftool.exe");
            candidates.Add("exiftool");

            foreach (string candidate in candidates)
            {
                string? version = ReadVersion(candidate);
                if (version is null) continue;

                Version = version;
                return candidate;
            }

            return null;
        }

        /// <summary>Ejecuta <c>-ver</c> y devuelve la versión, o null si no es un ExifTool usable.</summary>
        private static string? ReadVersion(string executable)
        {
            try
            {
                using var process = Process.Start(CreateStartInfo(executable, "-ver"));
                if (process is null) return null;

                CloseInput(process);

                // Lectura asíncrona: un programa que no termine no debe saltarse el plazo de abajo.
                Task<string> reading = process.StandardOutput.ReadToEndAsync();
                _ = process.StandardError.ReadToEndAsync();

                if (!process.WaitForExit(5000))
                {
                    TryKill(process);
                    return null;
                }

                if (process.ExitCode != 0) return null;
                string output = reading.GetAwaiter().GetResult();

                // La variante exiftool(-k).exe añade un aviso de "pulse una tecla":
                // la versión es siempre la primera línea.
                string? version = output
                    .Split('\n')
                    .Select(line => line.Trim())
                    .FirstOrDefault(line => line.Length > 0);

                return string.IsNullOrEmpty(version) ? null : version;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                return null;
            }
        }

        /// <summary>
        /// Borra todos los metadatos del archivo y fija las fechas internas al valor indicado.
        /// </summary>
        /// <param name="orientation">
        /// Si es mayor que 1, la orientación se vuelve a escribir después del borrado para que
        /// la imagen no se muestre girada.
        /// </param>
        public static Task<ExifToolResult> StripAllAsync(
            string executable,
            string filePath,
            DateTime date,
            int orientation = 1,
            CancellationToken cancellationToken = default)
        {
            string stamp = date.ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture);

            var arguments = new List<string>
            {
                "-overwrite_original",
                "-P",                       // las fechas del sistema de archivos las gestiona el limpiador
                "-all=",
                "-AllDates=" + stamp
            };

            // El orden importa: ExifTool aplica las operaciones de izquierda a derecha.
            if (orientation > 1) arguments.Add("-Orientation#=" + orientation.ToString(CultureInfo.InvariantCulture));

            arguments.Add(filePath);

            return RunAsync(executable, arguments, cancellationToken);
        }

        /// <summary>
        /// Escribe una etiqueta concreta. Un valor vacío elimina la etiqueta del archivo.
        /// </summary>
        public static Task<ExifToolResult> WriteTagAsync(
            string executable,
            string filePath,
            string tag,
            string value,
            CancellationToken cancellationToken = default)
        {
            return WriteAsync(executable, filePath, new[] { $"-{tag}={value}" }, cancellationToken);
        }

        /// <summary>Aplica varias asignaciones al archivo en una sola escritura.</summary>
        /// <param name="assignments">Argumentos <c>-Etiqueta=valor</c>, <c>-Etiqueta+=...</c> o <c>-Etiqueta=</c>.</param>
        public static Task<ExifToolResult> WriteAsync(
            string executable,
            string filePath,
            IReadOnlyList<string> assignments,
            CancellationToken cancellationToken = default)
        {
            var arguments = new List<string> { "-overwrite_original", "-preserve" };
            arguments.AddRange(assignments);
            arguments.Add(filePath);

            return RunAsync(executable, arguments, cancellationToken);
        }

        /// <summary>Etiquetas que se borran en la limpieza selectiva de cada tipo de dato.</summary>
        private static readonly Dictionary<PrivacyKind, string[]> KindTags = new()
        {
            [PrivacyKind.Location] = new[]
            {
                "GPS:all", "XMP:GPSLatitude", "XMP:GPSLongitude", "XMP:GPSAltitude", "XMP:Location", "City", "Sub-location",
                "Province-State", "Country-PrimaryLocationName", "Country-PrimaryLocationCode", "XMP:State", "XMP:Country",
                "Keys:GPSCoordinates", "UserData:GPSCoordinates", "ItemList:GPSCoordinates"
            },
            [PrivacyKind.Person] = new[]
            {
                "Artist", "XPAuthor", "Copyright", "OwnerName", "By-line", "Credit", "Contact", "CopyrightNotice",
                "Writer-Editor", "XMP:Creator", "XMP:Rights", "XMP:CaptionWriter", "Author"
            },
            [PrivacyKind.SerialNumber] = new[] { "SerialNumber", "LensSerialNumber", "ImageUniqueID", "MakerNotes:all" },
            [PrivacyKind.Comment] = new[]
            {
                "UserComment", "ImageDescription", "XPComment", "XPTitle", "XPSubject", "XPKeywords", "Comment", "Caption-Abstract",
                "Keywords", "Headline", "XMP:Description", "XMP:Subject", "XMP:Title"
            },
            [PrivacyKind.Device] = new[] { "Make", "Model", "LensMake", "LensModel" },
            [PrivacyKind.Software] = new[] { "Software", "XMP:CreatorTool" },
            [PrivacyKind.Date] = new[] { "AllDates", "DateCreated", "TimeCreated" }
        };

        /// <summary>Borra solo las etiquetas de los tipos indicados.</summary>
        public static Task<ExifToolResult> StripKindsAsync(
            string executable,
            string filePath,
            IEnumerable<PrivacyKind> kinds,
            CancellationToken cancellationToken = default) =>
            WriteAsync(executable, filePath, kinds.SelectMany(kind => KindTags[kind]).Select(tag => $"-{tag}=").ToList(), cancellationToken);

        /// <summary>
        /// Ejecuta una orden en un proceso persistente del pool. Si no se puede (argumentos con saltos
        /// de línea, que el protocolo no admite, o un proceso que no arranca) se usa un proceso nuevo.
        /// </summary>
        private static async Task<ExifToolResult> RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            if (arguments.Any(argument => argument.AsSpan().IndexOfAny('\n', '\r') >= 0))
            {
                return await RunOnceAsync(executable, arguments, cancellationToken).ConfigureAwait(false);
            }

            await SessionSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
            ExifToolSession? session = null;

            try
            {
                session = TakeIdleSession(executable) ?? ExifToolSession.Start(executable);
                return await session.ExecuteAsync(arguments, CommandTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return new ExifToolResult(false, CoreStrings.ExifToolTimeout);
            }
            catch (OperationCanceledException)
            {
                return new ExifToolResult(false, CoreStrings.ExifToolTimeout);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                // El modo persistente no está disponible con este ejecutable: se recurre al clásico.
                Debug.WriteLine("exiftool -stay_open: " + ex.Message);
                session?.Dispose();
                session = null;
                return await RunOnceAsync(executable, arguments, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (session is not null)
                {
                    if (session.IsHealthy && string.Equals(session.Executable, Locate(), StringComparison.OrdinalIgnoreCase)) IdleSessions.Add(session);
                    else session.Dispose();
                }

                SessionSlots.Release();
            }
        }

        /// <summary>Saca del pool una sesión utilizable con ese ejecutable, descartando las que no lo son.</summary>
        private static ExifToolSession? TakeIdleSession(string executable)
        {
            while (IdleSessions.TryTake(out var session))
            {
                if (session.IsHealthy && string.Equals(session.Executable, executable, StringComparison.OrdinalIgnoreCase)) return session;
                session.Dispose();
            }

            return null;
        }

        /// <summary>Ejecuta una orden en un proceso propio que termina al acabar.</summary>
        private static async Task<ExifToolResult> RunOnceAsync(string executable, IEnumerable<string> arguments, CancellationToken cancellationToken)
        {
            try
            {
                using var process = Process.Start(CreateStartInfo(executable, arguments));
                if (process is null) return new ExifToolResult(false, CoreStrings.ExifToolStartFailed);

                CloseInput(process);

                // Se leen ambos flujos en paralelo: leerlos en serie puede bloquear el proceso hijo.
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromMinutes(2));

                try
                {
                    await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    TryKill(process);
                    return new ExifToolResult(false, CoreStrings.ExifToolTimeout);
                }

                string output = (await stdout.ConfigureAwait(false)).Trim();
                string error = (await stderr.ConfigureAwait(false)).Trim();

                // ExifTool devuelve 0 aunque emita avisos por la salida de error: solo manda el código.
                if (process.ExitCode == 0) return new ExifToolResult(true, error.Length > 0 ? error : output);

                Debug.WriteLine($"exiftool ({process.ExitCode}): {error}");
                return new ExifToolResult(false, error.Length > 0 ? error : string.Format(CultureInfo.CurrentCulture, CoreStrings.ExifToolExitCode, process.ExitCode));
            }
            catch (Exception ex)
            {
                return new ExifToolResult(false, ex.Message);
            }
        }

        internal static ProcessStartInfo CreateStartInfo(string executable, params string[] arguments) =>
            CreateStartInfo(executable, (IEnumerable<string>)arguments);

        /// <summary>
        /// Los argumentos se pasan de uno en uno: así no hay que entrecomillar valores
        /// que contengan espacios o comillas.
        /// </summary>
        internal static ProcessStartInfo CreateStartInfo(string executable, IEnumerable<string> arguments)
        {
            var info = new ProcessStartInfo(executable)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8
            };

            foreach (string argument in arguments) info.ArgumentList.Add(argument);

            return info;
        }

        /// <summary>
        /// Cierra la entrada estándar del proceso. La variante exiftool(-k).exe espera una
        /// pulsación antes de salir; al encontrar el fin de la entrada termina sin bloquearse.
        /// </summary>
        private static void CloseInput(Process process)
        {
            try
            {
                process.StandardInput.Close();
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
            {
                // El proceso ya cerró su entrada por su cuenta.
            }
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
            {
                // El proceso ya terminó por su cuenta.
            }
        }
    }
}
