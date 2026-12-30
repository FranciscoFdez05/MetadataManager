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
            Palette.Apply(settings.Theme);

            try
            {
                if (args.Length > 1 && args[0] == ExplorerMenu.CleanArgument)
                {
                    CleanFromExplorer(settings, args[1..]);
                    return;
                }

                if (args.Length > 2 && args[0] == ExplorerMenu.ProfileArgument)
                {
                    CleanWithProfile(settings, args[1], args[2..]);
                    return;
                }

                RepairExplorerMenu(settings);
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
            CleanCollected("MetadataManager.Limpiar", paths, settings.ToCleanOptions());
        }

        private static void CleanWithProfile(AppSettings settings, string name, string[] paths)
        {
            var profile = CleanProfile.Find(settings.Profiles, name);
            var options = settings.ToCleanOptions();
            options.Kinds = profile?.Kinds;

            // Cada perfil reúne sus archivos por separado: dos limpiezas distintas no se deben mezclar.
            string channel = "MetadataManager.Perfil." + Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)), 0, 8);

            if (profile is not null)
            {
                CleanCollected(channel, paths, options);
                return;
            }

            // Sin el perfil no se sabe qué quitar: limpiarlo todo sería borrar de más.
            if (PathCollector.Collect(channel, paths, TimeSpan.FromMilliseconds(900)) is null) return;
            MessageBox.Show(string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.MsgProfileMissing, name),
                "MetadataManager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void CleanCollected(string channel, string[] paths, CleanOptions options)
        {
            var files = PathCollector.Collect(channel, paths, TimeSpan.FromMilliseconds(900))?.Where(File.Exists).ToList();
            if (files is { Count: > 0 }) Application.Run(new QuickCleanForm(files, options));
        }

        private static void RepairExplorerMenu(AppSettings settings)
        {
            try
            {
                new ExplorerMenu().Repair(Application.ExecutablePath, settings.Profiles);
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
