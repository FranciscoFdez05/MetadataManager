using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MetadataManager.Services
{
    /// <summary>
    /// Consulta en GitHub cuál es la última versión publicada. No descarga nada (de eso se encarga
    /// <see cref="UpdateInstaller"/>), y la petición no lleva ningún dato del usuario ni de sus archivos.
    /// </summary>
    public static class UpdateChecker
    {
        /// <summary>Página que se abre para descargar. Es fija: no se usa ninguna dirección recibida.</summary>
        public const string DownloadPage = "https://github.com/FranciscoFdez05/MetadataManager/releases/latest";

        private const string LatestRelease = "https://api.github.com/repos/FranciscoFdez05/MetadataManager/releases/latest";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

        /// <summary>Última versión publicada, o null si la respuesta no se entiende.</summary>
        /// <exception cref="HttpRequestException">No hay conexión o GitHub no responde.</exception>
        public static async Task<Version?> GetLatestAsync(HttpMessageHandler? handler = null, CancellationToken cancellationToken = default)
        {
            using var client = CreateClient(handler);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            try
            {
                string json = await client.GetStringAsync(LatestRelease, cancellationToken).ConfigureAwait(false);
                using var document = JsonDocument.Parse(json);

                return document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("tag_name", out var tag)
                    && tag.ValueKind == JsonValueKind.String
                        ? ParseTag(tag.GetString())
                        : null;
            }
            catch (JsonException)
            {
                return null;
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new HttpRequestException(ex.Message, new TimeoutException(ex.Message, ex));
            }
        }

        internal static HttpClient CreateClient(HttpMessageHandler? handler)
        {
            var client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            client.Timeout = Timeout;
            client.MaxResponseContentBufferSize = 1024 * 1024;

            // GitHub rechaza las peticiones que no se identifican.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MetadataManager");
            return client;
        }

        /// <summary>«v2.2.0» y «2.2.0» son la misma versión; las etiquetas con sufijo no se tienen en cuenta.</summary>
        internal static Version? ParseTag(string? tag) =>
            Version.TryParse(tag?.Trim().TrimStart('v', 'V'), out var version) ? Normalize(version) : null;

        public static bool IsNewer(Version latest, Version current) => Normalize(latest) > Normalize(current);

        private static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
    }
}
