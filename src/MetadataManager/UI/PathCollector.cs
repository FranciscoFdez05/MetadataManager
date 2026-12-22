using System.IO.Pipes;

namespace MetadataManager.UI
{
    /// <summary>
    /// El Explorador abre un proceso por cada archivo seleccionado. El primero espera un momento, reúne
    /// las rutas de los demás y se encarga de todas: así hay una sola pregunta y un solo resultado.
    /// </summary>
    internal static class PathCollector
    {
        private const int Attempts = 40;
        private const int ConnectTimeout = 250;

        /// <param name="quiet">Tiempo sin recibir rutas nuevas tras el que se dan por reunidas.</param>
        /// <returns>Todas las rutas, o null si otro proceso se ocupa de las de este.</returns>
        public static IReadOnlyList<string>? Collect(string name, IReadOnlyList<string> paths, TimeSpan quiet)
        {
            using var mutex = new Mutex(false, @"Local\" + name);

            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                if (TryAcquire(mutex))
                {
                    try
                    {
                        return Receive(name, paths, quiet);
                    }
                    finally
                    {
                        mutex.ReleaseMutex();
                    }
                }

                if (TrySend(name, paths)) return null;
            }

            // Nadie responde: es preferible preguntar dos veces que ignorar un archivo.
            return paths;
        }

        private static bool TryAcquire(Mutex mutex)
        {
            try
            {
                return mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                return true;   // el proceso anterior se cerró a la fuerza
            }
        }

        private static List<string> Receive(string name, IReadOnlyList<string> own, TimeSpan quiet)
        {
            var paths = new List<string>(own);

            while (true)
            {
                using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                using var limit = new CancellationTokenSource(quiet);

                try
                {
                    server.WaitForConnectionAsync(limit.Token).GetAwaiter().GetResult();
                    limit.CancelAfter(TimeSpan.FromSeconds(5));

                    var received = new List<string>();
                    using var reader = new StreamReader(server, leaveOpen: true);

                    while (reader.ReadLineAsync(limit.Token).AsTask().GetAwaiter().GetResult() is { Length: > 0 } line) received.Add(line);

                    // Solo se aceptan si el otro proceso llega a saberlo; si no, volverá a enviarlas.
                    server.WriteByte(1);
                    server.WaitForPipeDrain();
                    paths.AddRange(received);
                }
                catch (OperationCanceledException)
                {
                    return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                }
                catch (IOException)
                {
                    // El otro extremo se cerró a medias: reintentará.
                }
            }
        }

        private static bool TrySend(string name, IReadOnlyList<string> paths)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                client.Connect(ConnectTimeout);

                using var writer = new StreamWriter(client, leaveOpen: true) { NewLine = "\n" };
                foreach (string path in paths) writer.WriteLine(path);
                writer.WriteLine();
                writer.Flush();

                return client.ReadByte() == 1;
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
