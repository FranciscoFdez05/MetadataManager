using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace MetadataManager.Services
{
    /// <summary>
    /// Limpieza de las propiedades de un documento PDF: el diccionario /Info
    /// (autor, título, aplicación de origen, fechas) y el bloque XMP del catálogo.
    /// </summary>
    public static class PdfCleaner
    {
        private static readonly string[] InfoKeys =
        {
            "/Author", "/Title", "/Subject", "/Keywords", "/Creator", "/Producer"
        };

        /// <param name="kinds">
        /// Tipos de datos que se quitan; null los quita todos. El bloque XMP, que los repite, se quita siempre.
        /// </param>
        public static void Clean(string path, DateTime standardDate, IReadOnlySet<PrivacyKind>? kinds = null)
        {
            // Se trabaja en memoria para no mantener el archivo abierto mientras se reemplaza.
            byte[] output;

            using (var source = new MemoryStream(File.ReadAllBytes(path)))
            using (var document = PdfReader.Open(source, PdfDocumentOpenMode.Modify))
            {
                // Se eliminan también las claves privadas que algunas aplicaciones añaden a /Info.
                foreach (string key in document.Info.Elements.Keys.ToList())
                {
                    if (kinds?.Contains(KindOf(key)) == false) continue;
                    document.Info.Elements.Remove(key);
                }

                foreach (string key in InfoKeys)
                {
                    if (kinds?.Contains(KindOf(key)) == false) continue;
                    document.Info.Elements.SetString(key, string.Empty);
                }

                if (kinds is null || kinds.Contains(PrivacyKind.Date))
                {
                    document.Info.CreationDate = standardDate;
                    document.Info.ModificationDate = standardDate;
                }

                // El XMP duplica los metadatos en XML y sobrevive a la limpieza de /Info.
                document.Internals.Catalog.Elements.Remove("/Metadata");

                using var buffer = new MemoryStream();
                document.Save(buffer, closeStream: false);
                output = buffer.ToArray();
            }

            SafeFileWriter.ReplaceContents(path, output);
        }

        private static PrivacyKind KindOf(string key) => key switch
        {
            "/Author" => PrivacyKind.Person,
            "/Creator" or "/Producer" => PrivacyKind.Software,
            "/CreationDate" or "/ModDate" => PrivacyKind.Date,
            _ => PrivacyKind.Comment
        };

    }
}
