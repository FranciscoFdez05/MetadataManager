using System;
using System.Diagnostics;
using System.Windows.Forms;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    internal static class Program
    {
        /// <summary>Punto de entrada de la aplicación.</summary>
        [STAThread]
        private static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => ReportFatalError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportFatalError(e.ExceptionObject as Exception);

            var settings = SettingsService.Load();

            // El idioma debe fijarse antes de crear cualquier ventana.
            Localization.Apply(settings.Language);
            ExifTool.Configure(settings.ExifToolPath);

            ApplicationConfiguration.Initialize();

            try
            {
                if (args.Length > 1 && args[0] == ExplorerMenu.CleanArgument)
                {
                    CleanFromExplorer(settings, args[1..]);
                    return;
                }

                RepairExplorerMenu();
                Application.Run(new MainForm(settings, args));
            }
            finally
            {
                // ExifTool queda abierto entre órdenes para no pagar su arranque cada vez.
                ExifTool.Shutdown();
            }
        }

        /// <summary>Limpia sin abrir la ventana principal los archivos elegidos en el Explorador.</summary>
        private static void CleanFromExplorer(AppSettings settings, string[] paths)
        {
            var all = PathCollector.Collect("MetadataManager.Limpiar", paths, TimeSpan.FromMilliseconds(900));
            var files = all?.Where(File.Exists).ToList();

            if (files is { Count: > 0 }) Application.Run(new QuickCleanForm(files, settings.ToCleanOptions()));
        }

        private static void RepairExplorerMenu()
        {
            try
            {
                new ExplorerMenu().RepairIfMoved(Application.ExecutablePath);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Debug.WriteLine("Menú del Explorador: " + ex.Message);
            }
        }

        /// <summary>
        /// Muestra los errores no controlados en lugar de cerrar la aplicación sin explicación.
        /// </summary>
        private static void ReportFatalError(Exception? exception)
        {
            Debug.WriteLine(exception);
            ErrorLog.Write(exception);

            MessageBox.Show(
                $"{Strings.ErrorUnexpected}:\n\n{exception?.Message ?? Strings.ErrorUnknown}\n\n{ErrorLog.FilePath}",
                "MetadataManager",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
