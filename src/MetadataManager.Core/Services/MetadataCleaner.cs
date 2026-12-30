using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Alcance conseguido al limpiar un fichero.</summary>
    public enum CleanScope
    {
        /// <summary>Se eliminaron todos los metadatos conocidos.</summary>
        Complete,

        /// <summary>Se eliminó lo que la aplicación sabe reescribir; puede quedar información residual.</summary>
        Partial,

        /// <summary>Solo se pudieron ajustar las fechas del sistema de ficheros.</summary>
        TimestampsOnly,

        /// <summary>La operación falló.</summary>
        Failed
    }

    /// <summary>Resultado de limpiar un fichero.</summary>
    /// <param name="Path">Archivo de partida.</param>
    /// <param name="OutputPath">Archivo limpio resultante (distinto del original en modo copia).</param>
    /// <param name="BackupPath">Copia de seguridad creada, si procede.</param>
    public sealed record CleanResult(
        string Path,
        string OutputPath,
        string? BackupPath,
        CleanScope Scope,
        string Message)
    {
        public bool Success => Scope != CleanScope.Failed;

        /// <summary>Qué ha cambiado exactamente en los metadatos.</summary>
        public IReadOnlyList<MetadataChange> Changes { get; init; } = Array.Empty<MetadataChange>();
    }

    /// <summary>
    /// Borrado de metadatos. Usa ExifTool cuando está disponible y, si no,
    /// aplica estrategias propias según el formato.
    /// </summary>
    public static class MetadataCleaner
    {
        /// <summary>Fecha neutra por defecto para los archivos limpiados.</summary>
        public static readonly DateTime StandardDate = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Local);

        public static async Task<CleanResult> CleanAsync(string path, CleanOptions options, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(path))
                return new CleanResult(path, path, null, CleanScope.Failed, CoreStrings.CleanFileMissing);

            string target;
            string? backup;
            var before = MetadataService.Read(path, cancellationToken);

            try
            {
                (target, backup) = PrepareTarget(path, options);
            }
            catch (Exception ex)
            {
                return new CleanResult(path, path, null, CleanScope.Failed, Format(CoreStrings.CleanCopyFailed, ex.Message));
            }

            CleanResult result;

            try
            {
                result = await CleanInPlaceAsync(target, options, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Una copia limpia a medias no debe quedarse junto al original.
                if (options.OutputMode == CleanOutputMode.Copy && target != path) TryDelete(target);
                if (backup is not null) TryDelete(backup);
                throw;
            }

            // El archivo no ha cambiado: su copia de seguridad solo estorbaría.
            if (result.Scope == CleanScope.Failed && backup is not null)
            {
                TryDelete(backup);
                backup = null;
            }

            result = result with { Path = path, OutputPath = target, BackupPath = backup };
            if (result.Success) result = Verify(result, before, options.Kinds);

            if (result.Scope == CleanScope.Failed && options.OutputMode == CleanOutputMode.Copy && target != path)
            {
                TryDelete(target);
                result = result with { OutputPath = path };
            }

            return result;
        }

        /// <summary>Compatibilidad: limpia con las opciones por defecto.</summary>
        public static Task<CleanResult> CleanAsync(string path, bool preferExifTool, CancellationToken cancellationToken = default) =>
            CleanAsync(path, new CleanOptions { UseExifTool = preferExifTool }, cancellationToken);

        /// <summary>Indica si se sabe borrar los metadatos del formato, y no solo cambiar sus fechas.</summary>
        public static bool Supports(string path, bool useExifTool) =>
            BmffCleaner.CanClean(path) || IsDocument(path) ||
            (FileTypes.IsImage(path) && Path.GetExtension(path).ToLowerInvariant() is not (".heic" or ".heif")) ||
            (useExifTool && ExifTool.IsAvailable && ExifWritableTags.SupportsWriting(path));

        /// <summary>Indica si el nombre es el de una copia creada por <see cref="CleanOutputMode.Copy"/>: «foto_limpio.jpg» o «foto_limpio (2).jpg».</summary>
        public static bool IsCleanCopy(string path) =>
            System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(path), @"_(limpio|clean)( \(\d+\))?$");

        /// <summary>
        /// Aplica el modo de salida elegido y devuelve el archivo sobre el que hay que trabajar
        /// junto a la copia de seguridad creada, si la hay.
        /// </summary>
        private static (string Target, string? Backup) PrepareTarget(string path, CleanOptions options)
        {
            switch (options.OutputMode)
            {
                case CleanOutputMode.Backup:
                    string backup = GetAvailablePath(path + ".bak");
                    File.Copy(path, backup);
                    File.SetCreationTime(backup, File.GetCreationTime(path));   // para restaurarlo tal cual
                    return (path, backup);

                case CleanOutputMode.Copy:
                    string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? Path.GetTempPath();
                    string name = Path.GetFileNameWithoutExtension(path) + CoreStrings.CleanCopySuffix + Path.GetExtension(path);
                    string copy = GetAvailablePath(Path.Combine(directory, name));
                    File.Copy(path, copy);
                    return (copy, null);

                default:
                    return (path, null);
            }
        }

        /// <summary>Añade un sufijo numérico hasta encontrar un nombre libre.</summary>
        private static string GetAvailablePath(string desired)
        {
            if (!File.Exists(desired)) return desired;

            string directory = Path.GetDirectoryName(desired) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(desired);
            string extension = Path.GetExtension(desired);

            for (int index = 2; index < 1000; index++)
            {
                string candidate = Path.Combine(directory, $"{name} ({index}){extension}");
                if (!File.Exists(candidate)) return candidate;
            }

            return Path.Combine(directory, $"{name} ({Guid.NewGuid():N}){extension}");
        }

        private static async Task<CleanResult> CleanInPlaceAsync(string path, CleanOptions options, CancellationToken cancellationToken)
        {
            // Reescribir el archivo cambia sus fechas: se guardan para poder devolverlas
            // cuando el usuario no quiere normalizarlas.
            var originalTimes = ReadFileTimes(path);
            CleanResult result;

            if (options.Kinds is not null)
            {
                result = await CleanKindsAsync(path, options, options.Kinds, cancellationToken).ConfigureAwait(false);
            }
            else if (IsDocument(path) && await CleanWithoutExifToolAsync(path, options, cancellationToken).ConfigureAwait(false) is { Scope: CleanScope.Complete } document)
            {
                // ExifTool no escribe en Office, y en los PDF añade los cambios al final: los metadatos
                // borrados siguen dentro del archivo y se pueden recuperar.
                result = document;
            }
            else if (BmffCleaner.CanClean(path) && await CleanWithoutExifToolAsync(path, options, cancellationToken).ConfigureAwait(false) is { Scope: CleanScope.Complete or CleanScope.Partial } media)
            {
                // ExifTool deja en estos formatos las fechas de cada pista y las pistas con datos de GPS.
                result = media;
            }
            else if (options.UseExifTool && ExifTool.Locate() is string exifTool)
            {
                int orientation = options.PreserveOrientation ? ReadOrientation(path) : 1;

                var stripped = await ExifTool
                    .StripAllAsync(exifTool, path, options.StandardDate, orientation, cancellationToken)
                    .ConfigureAwait(false);

                result = stripped.Success
                    ? Result(path, CleanScope.Complete, CoreStrings.CleanExifToolDone)
                    : await FallbackAsync(path, options, stripped.Message, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                result = await CleanWithoutExifToolAsync(path, options, cancellationToken).ConfigureAwait(false);
            }

            ApplyFileTimes(path, options, originalTimes, result.Success);
            return result;
        }

        private static bool IsDocument(string path) =>
            FileTypes.IsOpenXml(path) || Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Limpieza selectiva. JPEG, PDF y Office se tratan con código propio; el resto necesita ExifTool.
        /// </summary>
        private static async Task<CleanResult> CleanKindsAsync(
            string path, CleanOptions options, IReadOnlySet<PrivacyKind> kinds, CancellationToken cancellationToken)
        {
            try
            {
                if (FileTypes.IsOpenXml(path))
                {
                    await Task.Run(() => OpenXmlCleaner.Clean(path, options.StandardDate, kinds), cancellationToken).ConfigureAwait(false);
                    return Result(path, CleanScope.Complete, CoreStrings.CleanSelectiveDone);
                }

                if (IsDocument(path))
                {
                    await Task.Run(() => PdfCleaner.Clean(path, options.StandardDate, kinds), cancellationToken).ConfigureAwait(false);
                    return Result(path, CleanScope.Complete, CoreStrings.CleanSelectiveDone);
                }

                if (FileTypes.IsImage(path))
                {
                    byte[] original = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);

                    if (SelectiveJpegCleaner.Clean(original, kinds) is byte[] clean)
                    {
                        SafeFileWriter.ReplaceContents(path, clean);
                        return Result(path, CleanScope.Complete, CoreStrings.CleanSelectiveDone);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return Result(path, CleanScope.Failed, ex.Message);
            }

            if (!options.UseExifTool || ExifTool.Locate() is not string exifTool || !ExifWritableTags.SupportsWriting(path))
            {
                return Result(path, CleanScope.Failed, CoreStrings.CleanSelectiveUnsupported);
            }

            var stripped = await ExifTool.StripKindsAsync(exifTool, path, kinds, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            return stripped.Success
                ? Result(path, CleanScope.Complete, CoreStrings.CleanSelectiveDone)
                : Result(path, CleanScope.Failed, stripped.Message);
        }

        /// <summary>
        /// Vuelve a leer el archivo limpio: si todavía hay datos personales el resultado deja de
        /// darse por completo y el mensaje dice cuáles, en lugar de transmitir una falsa seguridad.
        /// </summary>
        private static CleanResult Verify(CleanResult result, IReadOnlyList<Models.MetadataEntry> before, IReadOnlySet<PrivacyKind>? kinds)
        {
            // Sin token: el archivo ya está limpio y cancelar aquí solo ocultaría el resultado.
            var after = MetadataService.Read(result.OutputPath);
            result = result with { Changes = MetadataComparer.Compare(before, after) };
            if (result.Scope != CleanScope.Complete) return result;

            // En la selectiva cuenta cualquier dato pedido que siga con su valor original; los que se
            // sustituyen por uno neutro (fechas, generador del PDF) no son un resto.
            var previous = before.Select(entry => (entry.DisplayName, entry.Value)).ToHashSet();

            var remaining = PrivacyAnalyzer.Analyze(after)
                .Where(finding => kinds is null
                    ? finding.Risk >= PrivacyRisk.Medium
                    : kinds.Contains(finding.Kind) && finding.Entries.Any(entry => previous.Contains((entry.DisplayName, entry.Value))))
                .Select(finding => PrivacyAnalyzer.Describe(finding.Kind).ToLower(System.Globalization.CultureInfo.CurrentCulture))
                .ToList();

            return remaining.Count == 0
                ? result
                : result with
                {
                    Scope = CleanScope.Partial,
                    Message = result.Message + " " + Format(CoreStrings.CleanResidual, string.Join(", ", remaining))
                };
        }

        /// <summary>Cuando ExifTool falla se reintenta con los medios propios de la aplicación.</summary>
        private static async Task<CleanResult> FallbackAsync(string path, CleanOptions options, string reason, CancellationToken cancellationToken)
        {
            var fallback = await CleanWithoutExifToolAsync(path, options, cancellationToken).ConfigureAwait(false);
            return fallback with { Message = Format(CoreStrings.CleanExifToolFailed, reason, fallback.Message) };
        }

        private static (DateTime Creation, DateTime LastWrite, DateTime LastAccess) ReadFileTimes(string path)
        {
            try
            {
                return (File.GetCreationTime(path), File.GetLastWriteTime(path), File.GetLastAccessTime(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return (DateTime.Now, DateTime.Now, DateTime.Now);
            }
        }

        private static void ApplyFileTimes(string path, CleanOptions options, (DateTime Creation, DateTime LastWrite, DateTime LastAccess) original, bool success)
        {
            if (!File.Exists(path)) return;

            if (success && options.ResetFileDates && options.Removes(PrivacyKind.Date)) MetadataEditor.SetFileTimes(path, options.StandardDate);
            else MetadataEditor.SetFileTimes(path, original.Creation, original.LastWrite, original.LastAccess);
        }

        private static Task<CleanResult> CleanWithoutExifToolAsync(string path, CleanOptions options, CancellationToken cancellationToken) =>
            Task.Run(() => CleanWithoutExifTool(path, options, cancellationToken), cancellationToken);

        private static CleanResult CleanWithoutExifTool(string path, CleanOptions options, CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                string extension = Path.GetExtension(path).ToLowerInvariant();

                CleanResult result;

                if (BmffCleaner.CanClean(path))
                {
                    result = CleanContainer(path, options, cancellationToken);
                }
                else if (FileTypes.IsImage(path))
                {
                    result = CleanImage(path, extension, options);
                }
                else if (FileTypes.IsOpenXml(path))
                {
                    OpenXmlCleaner.Clean(path, options.StandardDate);
                    result = Result(path, CleanScope.Complete, CoreStrings.CleanOfficeDone);
                }
                else if (extension == ".pdf")
                {
                    result = CleanPdf(path, options);
                }
                else
                {
                    result = Result(path, CleanScope.TimestampsOnly,
                        Format(CoreStrings.CleanUnsupported, extension));
                }

                return result;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Result(path, CleanScope.Failed, ex.Message);
            }
        }

        private static CleanResult CleanContainer(string path, CleanOptions options, CancellationToken cancellationToken)
        {
            try
            {
                return BmffCleaner.Clean(path, options.StandardDate, cancellationToken)
                    ? Result(path, CleanScope.Partial, CoreStrings.CleanContainerKeptTrack)
                    : Result(path, CleanScope.Complete, CoreStrings.CleanContainerDone);
            }
            catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or OverflowException or ArgumentException)
            {
                return Result(path, CleanScope.TimestampsOnly, CoreStrings.CleanContainerInvalid);
            }
        }

        private static CleanResult CleanPdf(string path, CleanOptions options)
        {
            try
            {
                PdfCleaner.Clean(path, options.StandardDate);
                return Result(path, CleanScope.Complete, CoreStrings.CleanPdfDone);
            }
            catch (Exception ex)
            {
                return Result(path, CleanScope.TimestampsOnly,
                    Format(CoreStrings.CleanPdfFailed, ex.Message));
            }
        }

        private static CleanResult CleanImage(string path, string extension, CleanOptions options)
        {
            byte[] original = File.ReadAllBytes(path);

            // La orientación se lee de los bytes ya cargados, sin volver a abrir el archivo.
            int orientation = 1;
            if (options.PreserveOrientation)
            {
                using var buffer = new MemoryStream(original, writable: false);
                orientation = ReadOrientation(buffer);
            }
            byte[]? stripped = LosslessImageStripper.Strip(original, orientation);

            if (stripped is not null)
            {
                SafeFileWriter.ReplaceContents(path, stripped);

                string message = orientation > 1
                    ? CoreStrings.CleanLosslessOriented
                    : CoreStrings.CleanLossless;

                return Result(path, CleanScope.Complete, message);
            }

            // Regenerar la imagen solo conserva la primera página: es preferible no tocarla.
            if (HasSeveralFrames(original))
            {
                return Result(path, CleanScope.TimestampsOnly, CoreStrings.CleanMultiPage);
            }

            if (!TryReencode(path, extension, original, orientation))
            {
                return Result(path, CleanScope.TimestampsOnly,
                    CoreStrings.CleanImageUnsupported);
            }

            return Result(path, CleanScope.Partial,
                CoreStrings.CleanReencoded);
        }

        /// <summary>Lee la orientación EXIF (1-8); devuelve 1 si no hay o no se puede leer.</summary>
        internal static int ReadOrientation(string path)
        {
            try
            {
                using var stream = SharedFile.OpenRead(path);
                return ReadOrientation(stream);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return 1;
            }
        }

        /// <summary>Lee la orientación EXIF (1-8) de un flujo ya abierto; devuelve 1 si no hay.</summary>
        internal static int ReadOrientation(Stream stream)
        {
            try
            {
                var directories = ImageMetadataReader.ReadMetadata(stream);
                var ifd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();

                if (ifd0 is not null && ifd0.TryGetInt32(ExifDirectoryBase.TagOrientation, out int orientation) &&
                    orientation is >= 1 and <= 8)
                {
                    return orientation;
                }
            }
            catch (Exception)
            {
                // Sin EXIF legible se asume orientación normal.
            }

            return 1;
        }

        /// <summary>Indica si la imagen tiene varias páginas (TIFF) o fotogramas.</summary>
        private static bool HasSeveralFrames(byte[] data)
        {
            try
            {
                using var input = new MemoryStream(data, writable: false);
                using var image = Image.FromStream(input, useEmbeddedColorManagement: false, validateImageData: false);
                return image.FrameDimensionsList.Any(id => image.GetFrameCount(new FrameDimension(id)) > 1);
            }
            catch (Exception ex) when (ex is ArgumentException or ExternalException or OutOfMemoryException)
            {
                return false;   // ilegible: TryReencode informará del fallo
            }
        }

        /// <summary>
        /// Redibuja la imagen en un mapa de bits nuevo, lo que descarta cualquier metadato.
        /// Se usa solo con formatos que no admiten borrado directo (BMP, GIF, TIFF...).
        /// </summary>
        private static bool TryReencode(string path, string extension, byte[] original, int orientation)
        {
            var format = GetImageFormat(extension);
            if (format is null) return false;

            try
            {
                using var input = new MemoryStream(original, writable: false);
                using var image = Image.FromStream(input);

                // Los formatos indexados no admiten un Graphics: se normalizan a 32 bits.
                var pixelFormat = IsIndexed(image.PixelFormat) ? PixelFormat.Format32bppArgb : image.PixelFormat;
                if (pixelFormat == PixelFormat.Format16bppGrayScale) pixelFormat = PixelFormat.Format32bppArgb;

                using var clean = new Bitmap(image.Width, image.Height, pixelFormat);
                clean.SetResolution(image.HorizontalResolution, image.VerticalResolution);

                using (var graphics = Graphics.FromImage(clean))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
                }

                // Al recomprimir se pierde el EXIF: la rotación se aplica directamente a los píxeles.
                var rotation = GetRotation(orientation);
                if (rotation != RotateFlipType.RotateNoneFlipNone) clean.RotateFlip(rotation);

                using var output = new MemoryStream();
                clean.Save(output, format);
                SafeFileWriter.ReplaceContents(path, output.ToArray());
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException or ExternalException or OutOfMemoryException or IOException)
            {
                return false;
            }
        }

        /// <summary>Traduce el valor EXIF de orientación a la transformación equivalente.</summary>
        internal static RotateFlipType GetRotation(int orientation) => orientation switch
        {
            2 => RotateFlipType.RotateNoneFlipX,
            3 => RotateFlipType.Rotate180FlipNone,
            4 => RotateFlipType.Rotate180FlipX,
            5 => RotateFlipType.Rotate90FlipX,
            6 => RotateFlipType.Rotate90FlipNone,
            7 => RotateFlipType.Rotate270FlipX,
            8 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone
        };

        private static string Format(string format, params object?[] arguments) =>
            string.Format(System.Globalization.CultureInfo.CurrentCulture, format, arguments);

        private static CleanResult Result(string path, CleanScope scope, string message) =>
            new(path, path, null, scope, message);

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Se deja el archivo: informar del fallo principal es más útil.
            }
        }

        private static bool IsIndexed(PixelFormat format) =>
            (format & PixelFormat.Indexed) != 0;

        private static ImageFormat? GetImageFormat(string extension) => extension switch
        {
            ".jpg" or ".jpeg" or ".jpe" => ImageFormat.Jpeg,
            ".png" => ImageFormat.Png,
            ".bmp" => ImageFormat.Bmp,
            ".gif" => ImageFormat.Gif,
            ".tif" or ".tiff" => ImageFormat.Tiff,
            _ => null
        };
    }
}
