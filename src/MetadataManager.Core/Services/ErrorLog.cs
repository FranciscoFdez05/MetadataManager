using System;
using System.IO;
using System.Text;

namespace MetadataManager.Services
{
    /// <summary>
    /// Registro de errores inesperados en %APPDATA%\MetadataManager\errores.log, con la traza
    /// completa que el mensaje en pantalla no muestra. Solo se guarda en el equipo.
    /// </summary>
    public static class ErrorLog
    {
        private const long MaxBytes = 512 * 1024;
        private static readonly object SyncRoot = new();

        public static string FilePath => Path.Combine(Path.GetDirectoryName(SettingsService.FilePath)!, "errores.log");

        public static void Write(Exception? exception) => Write(FilePath, exception);

        /// <summary>Añade el error al registro. No lanza: se llama cuando ya ha fallado otra cosa.</summary>
        internal static void Write(string path, Exception? exception)
        {
            if (exception is null) return;

            try
            {
                lock (SyncRoot)
                {
                    System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                    // Se conserva una sola generación anterior para que no crezca sin límite.
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes) File.Move(path, path + ".1", overwrite: true);

                    string version = typeof(ErrorLog).Assembly.GetName().Version?.ToString(3) ?? "?";
                    File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {version}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Sin registro posible, el mensaje en pantalla sigue informando.
            }
        }
    }
}
