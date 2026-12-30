using System.Text;
using MetadataManager.Services;

namespace MetadataManager.Cli
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            using var cancellation = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                // Se para tras el archivo en curso: así no queda ninguno a medias.
                e.Cancel = true;
                cancellation.Cancel();
            };

            var settings = SettingsService.Load();
            Localization.Apply(settings.Language);
            ExifTool.Configure(settings.ExifToolPath);

            try
            {
                return await new CommandLine(Console.Out, Console.Error, settings.Profiles).RunAsync(args, cancellation.Token).ConfigureAwait(false);
            }
            finally
            {
                ExifTool.Shutdown();
            }
        }
    }
}
