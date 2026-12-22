using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using MetadataManager.Models;
using MetadataManager.Resources;
using PdfSharp.Pdf.IO;

namespace MetadataManager.Services
{
    /// <summary>
    /// Lectura de las propiedades de documentos PDF y OOXML (.docx, .xlsx, .pptx), que
    /// MetadataExtractor no cubre. Es la contrapartida de <see cref="PdfCleaner"/> y
    /// <see cref="OpenXmlCleaner"/>: lo que se puede borrar también se puede ver antes.
    /// </summary>
    internal static class DocumentMetadataReader
    {
        /// <summary>PDFsharp carga el documento entero en memoria: los muy grandes no se abren solo para leer sus propiedades.</summary>
        private const long MaxPdfBytes = 100L * 1024 * 1024;

        /// <summary>Límite por parte XML, para que un ZIP malicioso no agote la memoria.</summary>
        private const long MaxXmlCharacters = 64L * 1024 * 1024;

        private const int MaxNames = 20;

        private static readonly XmlReaderSettings XmlSettings = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxXmlCharacters
        };

        /// <summary>Propiedades del documento, o null si el archivo no es un PDF ni un documento OOXML.</summary>
        public static IReadOnlyList<MetadataEntry>? Read(string path)
        {
            bool isPdf = Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
            if (!isPdf && !FileTypes.IsOpenXml(path)) return null;

            var entries = new List<MetadataEntry>();

            try
            {
                if (isPdf) ReadPdf(path, entries);
                else ReadOpenXml(path, entries);
            }
            catch (Exception ex)
            {
                // Protegido con contraseña, dañado...: el resto de la lectura sigue siendo útil.
                entries.Add(new MetadataEntry(CoreStrings.CategoryDocument, CoreStrings.PropertyReadError, ex.Message));
            }

            return entries;
        }

        private static void ReadPdf(string path, List<MetadataEntry> entries)
        {
            var file = new FileInfo(path);

            if (file.Length > MaxPdfBytes)
            {
                Add(entries, CoreStrings.PropertyWarning, CoreStrings.ValuePdfTooLarge);
                return;
            }

            using var stream = SharedFile.OpenRead(path);
            using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            var info = document.Info;

            Add(entries, CoreStrings.DocTitle, info.Title);
            Add(entries, CoreStrings.DocAuthor, info.Author, MetadataKeys.Person);
            Add(entries, CoreStrings.DocSubject, info.Subject);
            Add(entries, CoreStrings.DocKeywords, info.Keywords, MetadataKeys.Comment);
            Add(entries, CoreStrings.DocApplication, info.Creator, MetadataKeys.Software);
            Add(entries, CoreStrings.DocProducer, info.Producer, MetadataKeys.Software);

            if (info.Elements.ContainsKey("/CreationDate")) AddDate(entries, CoreStrings.DocCreated, info.CreationDate);
            if (info.Elements.ContainsKey("/ModDate")) AddDate(entries, CoreStrings.DocModified, info.ModificationDate);

            Add(entries, CoreStrings.DocPages, document.PageCount.ToString(CultureInfo.CurrentCulture));

            if (document.Internals.Catalog.Elements.ContainsKey("/Metadata"))
            {
                Add(entries, "XMP", CoreStrings.ValueYes);
            }
        }

        private static void ReadOpenXml(string path, List<MetadataEntry> entries)
        {
            using var stream = SharedFile.OpenRead(path);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

            var core = Load(archive, "docProps/core.xml");
            Add(entries, CoreStrings.DocTitle, Value(core, "title"));
            Add(entries, CoreStrings.DocAuthor, Value(core, "creator"), MetadataKeys.Person);
            Add(entries, CoreStrings.DocLastModifiedBy, Value(core, "lastModifiedBy"), MetadataKeys.Person);
            Add(entries, CoreStrings.DocSubject, Value(core, "subject"));
            Add(entries, CoreStrings.DocDescription, Value(core, "description"), MetadataKeys.Comment);
            Add(entries, CoreStrings.DocKeywords, Value(core, "keywords"), MetadataKeys.Comment);
            Add(entries, CoreStrings.DocCategory, Value(core, "category"));
            Add(entries, CoreStrings.DocRevision, Value(core, "revision"));
            Add(entries, CoreStrings.DocCreated, FormatDate(Value(core, "created")), MetadataKeys.Date);
            Add(entries, CoreStrings.DocModified, FormatDate(Value(core, "modified")), MetadataKeys.Date);
            Add(entries, CoreStrings.DocPrinted, FormatDate(Value(core, "lastPrinted")), MetadataKeys.Date);

            var app = Load(archive, "docProps/app.xml");
            Add(entries, CoreStrings.DocCompany, Value(app, "Company"), MetadataKeys.Person);
            Add(entries, CoreStrings.DocManager, Value(app, "Manager"), MetadataKeys.Person);
            Add(entries, CoreStrings.DocApplication, Value(app, "Application"), MetadataKeys.Software);
            Add(entries, CoreStrings.DocTemplate, Value(app, "Template"));
            Add(entries, CoreStrings.DocEditingMinutes, Value(app, "TotalTime"));

            foreach (var property in Load(archive, "docProps/custom.xml")?.Root?.Elements() ?? Enumerable.Empty<XElement>())
            {
                Add(entries, (string?)property.Attribute("name") ?? property.Name.LocalName, property.Value, MetadataKeys.Comment);
            }

            // Los autores de comentarios y cambios forman parte del contenido: la limpieza no los toca,
            // así que conviene que se vean.
            var reviewers = ReadReviewers(archive);
            if (reviewers.Count > 0) Add(entries, CoreStrings.DocReviewers, string.Join(", ", reviewers), MetadataKeys.Person);
        }

        /// <summary>Nombres que aparecen en comentarios y control de cambios.</summary>
        private static SortedSet<string> ReadReviewers(ZipArchive archive)
        {
            var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);

            foreach (var entry in archive.Entries)
            {
                string part = entry.FullName;
                if (!part.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) continue;

                string? attribute =
                    part is "word/document.xml" or "word/comments.xml" or "word/people.xml" ? "author"
                    : part is "ppt/commentAuthors.xml" or "ppt/authors.xml" ? "name"
                    : part.StartsWith("xl/persons/", StringComparison.Ordinal) ? "displayName"
                    : part.StartsWith("xl/comments", StringComparison.Ordinal) ? string.Empty   // usa elementos <author>
                    : null;

                if (attribute is null) continue;

                try
                {
                    using var stream = entry.Open();
                    using var reader = XmlReader.Create(stream, XmlSettings);
                    CollectNames(reader, attribute, names);
                }
                catch (XmlException)
                {
                    // Una parte dañada no impide leer las demás.
                }

                if (names.Count >= MaxNames) break;
            }

            return names;
        }

        private static void CollectNames(XmlReader reader, string attribute, SortedSet<string> names)
        {
            bool insideAuthor = false;

            while (reader.Read() && names.Count < MaxNames)
            {
                if (reader.NodeType == XmlNodeType.Text && insideAuthor)
                {
                    if (!string.IsNullOrWhiteSpace(reader.Value)) names.Add(reader.Value.Trim());
                    continue;
                }

                if (reader.NodeType is not (XmlNodeType.Element or XmlNodeType.EndElement)) continue;

                insideAuthor = attribute.Length == 0 && reader.NodeType == XmlNodeType.Element &&
                    !reader.IsEmptyElement && reader.LocalName == "author";

                if (attribute.Length == 0 || reader.NodeType != XmlNodeType.Element) continue;

                while (reader.MoveToNextAttribute())
                {
                    if (reader.LocalName == attribute && !string.IsNullOrWhiteSpace(reader.Value)) names.Add(reader.Value.Trim());
                }

                reader.MoveToElement();
            }
        }

        private static XDocument? Load(ZipArchive archive, string name)
        {
            var entry = archive.GetEntry(name);
            if (entry is null) return null;

            try
            {
                using var stream = entry.Open();
                using var reader = XmlReader.Create(stream, XmlSettings);
                return XDocument.Load(reader);
            }
            catch (XmlException)
            {
                return null;
            }
        }

        private static string? Value(XDocument? document, string localName) =>
            document?.Root?.Elements().FirstOrDefault(element => element.Name.LocalName == localName)?.Value;

        private static string? FormatDate(string? value) =>
            DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
                ? MetadataService.FormatDate(date.LocalDateTime)
                : value;

        private static void AddDate(List<MetadataEntry> entries, string name, DateTime date) =>
            Add(entries, name, date == DateTime.MinValue ? null : MetadataService.FormatDate(date), MetadataKeys.Date);

        private static void Add(List<MetadataEntry> entries, string name, string? value, string? key = null)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            entries.Add(new MetadataEntry(CoreStrings.CategoryDocument, name, value.Trim(), key: key));
        }
    }
}
