using MetadataExtractor;
using MetadataExtractor.Formats.FileSystem;

namespace MetadataManager.Services
{
    /// <summary>
    /// Lectura sin bloqueos: mientras se consulta un archivo, otros programas pueden guardarlo,
    /// moverlo o borrarlo. Importa sobre todo en los análisis en segundo plano.
    /// </summary>
    internal static class SharedFile
    {
        internal static FileStream OpenRead(string path, int bufferSize = 4096, FileOptions options = FileOptions.None) =>
            new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize, options);

        /// <summary>Equivale a <c>ImageMetadataReader.ReadMetadata(path)</c>, que sí bloquea la escritura.</summary>
        internal static IReadOnlyList<MetadataExtractor.Directory> ReadMetadata(string path)
        {
            using var stream = OpenRead(path);
            var directories = new List<MetadataExtractor.Directory>(ImageMetadataReader.ReadMetadata(stream));
            directories.Add(new FileMetadataReader().Read(path));
            return directories;
        }
    }
}
