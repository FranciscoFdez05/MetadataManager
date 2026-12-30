using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>
    /// Limpieza sin recomprimir de los formatos basados en ISO BMFF: MP4, MOV, M4A, 3GP, HEIC y AVIF.
    /// </summary>
    /// <remarks>
    /// Estos archivos guardan la posición absoluta de cada fotograma, así que no se quita ni se mueve nada:
    /// los bloques con metadatos se convierten en bloques «free» del mismo tamaño, rellenos de ceros.
    /// Primero se analiza el archivo entero y solo después se escribe, siempre sobre una copia temporal:
    /// si algo no se entiende, el original queda intacto.
    /// </remarks>
    internal static class BmffCleaner
    {
        private const int BlockSize = 64 * 1024;

        /// <summary>Los contenedores QuickTime cuentan los segundos desde esta fecha.</summary>
        private static readonly DateTime Epoch = new(1904, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

        private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".m4v", ".mov", ".qt", ".m4a", ".3gp", ".3g2", ".heic", ".heif", ".hif", ".avif"
        };

        /// <summary>Bloques imprescindibles del primer nivel; cualquier otro se anula.</summary>
        private static readonly HashSet<string> FileStructure = new(StringComparer.Ordinal)
        {
            "ftyp", "styp", "mdat", "imda", "moof", "mfra", "sidx", "ssix", "pdin", "wide"
        };

        private static readonly HashSet<string> MovieStructure = new(StringComparer.Ordinal)
        {
            "mvex", "iods", "pssh", "clip", "ctab"
        };

        /// <summary>Con uno de estos bloques al principio, un archivo sin «ftyp» es un MOV antiguo.</summary>
        private static readonly HashSet<string> LegacyStart = new(StringComparer.Ordinal) { "moov", "mdat", "wide", "free", "skip" };

        /// <summary>Bloques «uuid» que no son metadatos: vídeo de 360° y protección de contenido.</summary>
        private static readonly HashSet<string> StructuralUuids = new(StringComparer.Ordinal)
        {
            "FFCC8263F8554A938814587A02521FDD",
            "D08A4F1810F34A82B6C832D8ABA183D3",
            "A2394F525A9B4F14A2446C427C648DF4",
            "6D1D9B0542D544E680E2141DAFF757B2",
            "8974DBCE7BE74C5184F97148F9882554"
        };

        /// <summary>Pistas de datos: GPS y sensores de cámaras de acción, móviles y drones.</summary>
        private static readonly HashSet<string> DataHandlers = new(StringComparer.Ordinal) { "meta", "camm" };

        private static readonly HashSet<string> TextHandlers = new(StringComparer.Ordinal) { "text", "sbtl", "subt" };

        /// <summary>Propiedades de un HEIC con texto o fechas: descripción, texto alternativo, creación y cambio.</summary>
        private static readonly HashSet<string> DescriptiveProperties = new(StringComparer.Ordinal) { "udes", "altt", "crtt", "mdft" };

        /// <summary>Indica si el archivo es de esta familia, mirando su contenido además de la extensión.</summary>
        public static bool CanClean(string path)
        {
            string extension = Path.GetExtension(path);
            bool known = Extensions.Contains(extension);
            if (!known && !FileTypes.IsImage(path)) return false;

            try
            {
                using var stream = SharedFile.OpenRead(path);
                Span<byte> header = stackalloc byte[12];
                if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length) return false;

                string type = Encoding.Latin1.GetString(header[4..8]);

                // Los RAW de Canon (CR3) comparten contenedor, pero sus bloques propios son imprescindibles.
                if (type == "ftyp") return Encoding.Latin1.GetString(header[8..12]) != "crx ";
                return known && LegacyStart.Contains(type);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Limpia el archivo en su sitio.</summary>
        /// <returns>True si se ha conservado una pista de texto o de datos que podría contener información personal.</returns>
        /// <exception cref="InvalidDataException">La estructura no se entiende; el archivo no se ha tocado.</exception>
        public static bool Clean(string path, DateTime date, CancellationToken cancellationToken = default)
        {
            Plan plan;

            using (var stream = SharedFile.OpenRead(path))
            {
                plan = new Analyzer(stream, date).Run();
            }

            if (plan.Edits.Count == 0) return plan.KeptTrack;

            SafeFileWriter.ReplaceContents(path, temporary =>
            {
                File.Copy(path, temporary);
                File.SetAttributes(temporary, FileAttributes.Normal);

                using var stream = new FileStream(temporary, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                Apply(stream, plan.Edits, cancellationToken);
            });

            return plan.KeptTrack;
        }

        private static void Apply(FileStream stream, List<Edit> edits, CancellationToken cancellationToken)
        {
            byte[] zeros = new byte[BlockSize];

            foreach (var edit in edits)
            {
                stream.Position = edit.Offset;
                if (edit.Data is not null) stream.Write(edit.Data);

                for (long left = edit.Zeros; left > 0; left -= BlockSize)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    stream.Write(zeros, 0, (int)Math.Min(left, BlockSize));
                }
            }

            stream.Flush(flushToDisk: true);
        }

        /// <summary>Escribe <paramref name="Data"/> en <paramref name="Offset"/>, seguido de ese número de ceros.</summary>
        private readonly record struct Edit(long Offset, byte[]? Data, long Zeros);

        private sealed record Plan(List<Edit> Edits, bool KeptTrack);

        private readonly record struct Range(long Start, long End);

        /// <summary>Recorre el archivo y anota los cambios, sin escribir nada.</summary>
        private sealed class Analyzer : BmffReader
        {
            private readonly DateTime _date;
            private readonly List<Edit> _edits = new();
            private readonly List<Range> _media = new();
            private bool _fragmented;
            private bool _keptTrack;

            public Analyzer(Stream stream, DateTime date) : base(stream) => _date = date;

            public Plan Run()
            {
                var boxes = ReadBoxes(0, FileLength, topLevel: true);
                _media.AddRange(boxes.Where(box => box.Type is "mdat" or "imda").Select(box => new Range(box.Content, box.End)));
                _fragmented = boxes.Any(box => box.Type == "moof");

                foreach (var box in boxes)
                {
                    if (box.Type == "moov") CleanMovie(box);
                    else if (box.Type == "meta" && IsImage(box)) CleanImage(box);
                    else if (!FileStructure.Contains(box.Type)) Blank(box);
                }

                return new Plan(_edits, _keptTrack);
            }

            #region Vídeo y audio

            private void CleanMovie(BmffBox movie)
            {
                var children = ReadBoxes(movie.Content, movie.End);
                if (children.Any(box => box.Type == "cmov")) throw Malformed();   // índice comprimido
                _fragmented |= children.Any(box => box.Type == "mvex");

                var kept = new List<BmffBox>();
                var removed = new HashSet<uint>();

                foreach (var box in children)
                {
                    switch (box.Type)
                    {
                        case "mvhd":
                            ResetDates(box);
                            break;

                        case "trak":
                            if (RemoveDataTrack(box) is uint id) removed.Add(id);
                            else kept.Add(box);
                            break;

                        default:
                            if (!MovieStructure.Contains(box.Type)) Blank(box);
                            break;
                    }
                }

                foreach (var track in kept) CleanTrack(track, removed);
            }

            /// <summary>Anula una pista de datos y las muestras que ocupa. Devuelve su identificador, o null si se conserva.</summary>
            private uint? RemoveDataTrack(BmffBox track)
            {
                var media = Find(track, "mdia");
                string handler = ReadHandler(media);

                if (TextHandlers.Contains(handler)) _keptTrack = true;   // subtítulos, o la telemetría de algunos drones
                if (!DataHandlers.Contains(handler)) return null;

                if (_fragmented)
                {
                    _keptTrack = true;   // sus muestras están repartidas por los fragmentos
                    return null;
                }

                var header = Find(track, "tkhd");
                uint id = ReadUInt32(header, ReadVersion(header) == 1 ? 20 : 12);

                var information = Find(media, "minf");
                RequireOwnData(information);
                BlankSamples(Find(information, "stbl"));
                Blank(track);
                return id;
            }

            /// <summary>Si las muestras están en otro archivo, sus posiciones no se refieren a este.</summary>
            private void RequireOwnData(BmffBox information)
            {
                var references = Find(Find(information, "dinf"), "dref");

                foreach (var entry in ReadBoxes(references.Content + 8, references.End))
                {
                    if ((ReadUInt32(entry, 0) & 1) == 0) throw Malformed();
                }
            }

            private void BlankSamples(BmffBox table)
            {
                var boxes = ReadBoxes(table.Content, table.End);
                var sizes = boxes.FirstOrDefault(box => box.Type == "stsz");
                var chunks = boxes.FirstOrDefault(box => box.Type is "stco" or "co64");
                var layout = boxes.FirstOrDefault(box => box.Type == "stsc");
                if (sizes.Type is null || chunks.Type is null || layout.Type is null) throw Malformed();

                uint fixedSize = ReadUInt32(sizes, 4);
                uint sampleCount = ReadUInt32(sizes, 8);
                uint[] sampleSizes = fixedSize == 0 ? ReadTable(sizes, 12, sampleCount, 1) : Array.Empty<uint>();

                bool wide = chunks.Type == "co64";
                uint chunkCount = ReadUInt32(chunks, 4);
                uint[] offsets = ReadTable(chunks, 8, chunkCount, wide ? 2 : 1);
                uint runCount = ReadUInt32(layout, 4);
                uint[] runs = ReadTable(layout, 8, runCount, 3);

                long sample = 0;
                int run = 0;

                for (uint chunk = 0; chunk < chunkCount && sample < sampleCount; chunk++)
                {
                    while (run + 1 < runCount && runs[(run + 1) * 3] <= chunk + 1) run++;
                    if (runCount == 0) throw Malformed();

                    long samples = Math.Min(runs[run * 3 + 1], sampleCount - sample);
                    long size = 0;
                    if (fixedSize != 0) size = samples * fixedSize;
                    else for (long i = 0; i < samples; i++) size += sampleSizes[sample + i];

                    sample += samples;
                    long offset = wide ? checked((long)(((ulong)offsets[chunk * 2] << 32) | offsets[chunk * 2 + 1])) : offsets[chunk];
                    BlankMedia(offset, size);
                }
            }

            private void CleanTrack(BmffBox track, HashSet<uint> removed)
            {
                foreach (var box in ReadBoxes(track.Content, track.End))
                {
                    switch (box.Type)
                    {
                        case "tkhd":
                            ResetDates(box);
                            break;

                        case "udta" or "meta" or "uuid" or "free" or "skip":
                            Blank(box);
                            break;

                        case "tref":
                            foreach (var reference in ReadBoxes(box.Content, box.End))
                            {
                                var ids = ReadTable(reference, 0, (uint)(reference.Length / 4), 1);
                                if (ids.Any(removed.Contains)) Blank(reference);
                            }

                            break;

                        case "mdia":
                            CleanMedia(box);
                            break;
                    }
                }
            }

            private void CleanMedia(BmffBox media)
            {
                bool video = ReadHandler(media) == "vide";

                foreach (var box in ReadBoxes(media.Content, media.End))
                {
                    if (box.Type == "mdhd") ResetDates(box);
                    else if (box.Type == "hdlr") ClearHandlerName(box);
                    else if (box.Type is "udta" or "meta") Blank(box);
                    else if (box.Type == "minf")
                    {
                        foreach (var child in ReadBoxes(box.Content, box.End))
                        {
                            if (child.Type == "hdlr") ClearHandlerName(child);
                            else if (child.Type == "stbl" && video) ClearCompressorNames(Find(child, "stsd"));
                        }
                    }
                }
            }

            /// <summary>El nombre del códec de vídeo suele llevar la marca de la cámara («GoPro AVC encoder»).</summary>
            private void ClearCompressorNames(BmffBox descriptions)
            {
                const int nameOffset = 42;
                const int nameLength = 32;

                foreach (var entry in ReadBoxes(descriptions.Content + 8, descriptions.End))
                {
                    if (entry.Length >= nameOffset + nameLength) Zero(entry.Content + nameOffset, nameLength);
                }
            }

            /// <summary>El nombre es libre: algunos programas guardan ahí el del archivo de origen.</summary>
            private void ClearHandlerName(BmffBox handler)
            {
                const int nameOffset = 24;
                if (handler.Length > nameOffset) Zero(handler.Content + nameOffset, handler.Length - nameOffset);
            }

            private void ResetDates(BmffBox header)
            {
                double elapsed = Math.Floor((DateTime.SpecifyKind(_date, DateTimeKind.Unspecified) - Epoch).TotalSeconds);
                ulong seconds = elapsed < 0 ? 0 : (ulong)elapsed;
                byte[] data;

                if (ReadVersion(header) == 1)
                {
                    data = new byte[16];
                    BinaryPrimitives.WriteUInt64BigEndian(data, seconds);
                    BinaryPrimitives.WriteUInt64BigEndian(data.AsSpan(8), seconds);
                }
                else
                {
                    uint value = seconds > uint.MaxValue ? 0 : (uint)seconds;
                    data = new byte[8];
                    BinaryPrimitives.WriteUInt32BigEndian(data, value);
                    BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), value);
                }

                if (header.Length < 4 + data.Length) throw Malformed();
                _edits.Add(new Edit(header.Content + 4, data, 0));
            }

            #endregion

            #region Imágenes (HEIC y AVIF)

            private sealed record Item(uint Id, bool IsMetadata, bool IsExif, bool IsPlainText);

            private sealed record ItemLocation(uint Id, int Method, uint DataReference, List<(ulong Offset, ulong Length)> Extents);

            private bool IsImage(BmffBox meta) =>
                meta.Length > 4 && ReadBoxes(meta.Content + 4, meta.End).Any(box => box.Type == "iloc");

            private void CleanImage(BmffBox meta)
            {
                var children = ReadBoxes(meta.Content + 4, meta.End);
                var items = ReadItems(children.FirstOrDefault(box => box.Type == "iinf")).ToDictionary(item => item.Id);
                var locations = ReadLocations(children.First(box => box.Type == "iloc"));
                var data = children.FirstOrDefault(box => box.Type == "idat");

                var shared = locations
                    .Where(location => !(items.TryGetValue(location.Id, out var item) && item.IsMetadata))
                    .SelectMany(location => Resolve(location, data, required: false))
                    .ToList();

                foreach (var location in locations)
                {
                    if (!items.TryGetValue(location.Id, out var item) || !item.IsMetadata) continue;

                    var ranges = Resolve(location, data, required: true).ToList();

                    // Unos bytes que también usa la imagen no se pueden borrar.
                    if (ranges.Any(range => shared.Any(other => range.Start < other.End && other.Start < range.End))) throw Malformed();

                    Fill(ranges, CreateEmpty(item, ranges.Sum(range => range.End - range.Start)));
                }

                foreach (var box in children)
                {
                    if (box.Type is "free" or "skip" or "uuid") Blank(box);
                    else if (box.Type == "hdlr") ClearHandlerName(box);
                    else if (box.Type == "iprp") ClearProperties(Find(box, "ipco"));
                }
            }

            /// <summary>
            /// Los visores buscan el EXIF y el XMP por su índice, que no se toca: encuentran uno válido y vacío.
            /// La orientación de estas imágenes no depende del EXIF, sino de una propiedad propia que se conserva.
            /// </summary>
            private static byte[] CreateEmpty(Item item, long length)
            {
                byte[] content = Array.Empty<byte>();

                // Posición del TIFF, cabecera, índice sin entradas y sin índice siguiente.
                if (item.IsExif) content = new byte[] { 0, 0, 0, 0, 0x49, 0x49, 0x2A, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
                else if (item.IsPlainText) content = Encoding.ASCII.GetBytes("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"></x:xmpmeta>");

                byte[] result = new byte[length];
                if (item.IsPlainText) result.AsSpan().Fill((byte)' ');
                if (content.Length <= length) content.CopyTo(result, 0);
                return result;
            }

            private void Fill(List<Range> ranges, byte[] content)
            {
                int position = 0;

                foreach (var range in ranges)
                {
                    int size = (int)(range.End - range.Start);
                    _edits.Add(new Edit(range.Start, content.AsSpan(position, size).ToArray(), 0));
                    position += size;
                }
            }

            private void ClearProperties(BmffBox container)
            {
                foreach (var property in ReadBoxes(container.Content, container.End))
                {
                    if (DescriptiveProperties.Contains(property.Type) && property.Length > 4) Zero(property.Content + 4, property.Length - 4);
                }
            }

            private List<Item> ReadItems(BmffBox information)
            {
                var items = new List<Item>();
                if (information.Type is null) return items;

                int start = ReadVersion(information) == 0 ? 6 : 8;

                foreach (var entry in ReadBoxes(information.Content + start, information.End))
                {
                    var reader = new BmffFields(ReadBytes(entry, 0, entry.Length));
                    int version = reader.Byte();
                    reader.Skip(3);
                    uint id = version >= 3 ? reader.UInt32() : reader.UInt16();
                    reader.Skip(2);

                    string type = version >= 2 ? reader.Code() : "mime";
                    reader.Text();   // nombre
                    string content = type == "mime" ? reader.Text() : string.Empty;
                    bool encoded = type == "mime" && reader.Text().Length > 0;

                    items.Add(new Item(id, type is "Exif" or "mime" or "uri ", type == "Exif",
                        !encoded && content.Contains("xml", StringComparison.OrdinalIgnoreCase)));
                }

                return items;
            }

            private List<ItemLocation> ReadLocations(BmffBox box)
            {
                var reader = new BmffFields(ReadBytes(box, 0, box.Length));
                int version = reader.Byte();
                reader.Skip(3);
                int sizes = (int)reader.UInt16();
                int offsetSize = sizes >> 12;
                int lengthSize = (sizes >> 8) & 15;
                int baseSize = (sizes >> 4) & 15;
                int indexSize = version is 1 or 2 ? sizes & 15 : 0;
                if (version > 2) throw Malformed();

                uint count = version == 2 ? reader.UInt32() : reader.UInt16();
                var locations = new List<ItemLocation>();

                for (uint i = 0; i < count; i++)
                {
                    uint id = version == 2 ? reader.UInt32() : reader.UInt16();
                    int method = version >= 1 ? (int)(reader.UInt16() & 15) : 0;
                    uint reference = reader.UInt16();
                    ulong start = reader.Number(baseSize);
                    uint extentCount = reader.UInt16();
                    var extents = new List<(ulong, ulong)>();

                    for (int extent = 0; extent < extentCount; extent++)
                    {
                        reader.Number(indexSize);
                        ulong offset = reader.Number(offsetSize);
                        extents.Add((start + offset, reader.Number(lengthSize)));
                    }

                    locations.Add(new ItemLocation(id, method, reference, extents));
                }

                return locations;
            }

            /// <summary>Convierte las posiciones de un elemento en posiciones del archivo.</summary>
            /// <param name="required">Si no se pueden conocer con seguridad, lanza en lugar de omitirlas.</param>
            private IEnumerable<Range> Resolve(ItemLocation location, BmffBox data, bool required)
            {
                bool local = location.Method == 1;

                if (location.Method > 1 || location.DataReference != 0 || (local && data.Type is null))
                {
                    if (required) throw Malformed();
                    yield break;
                }

                long origin = local ? data.Content : 0;
                long limit = local ? data.End : FileLength;

                foreach (var (offset, length) in location.Extents)
                {
                    if (offset > (ulong)(limit - origin) || length > (ulong)(limit - origin) - offset) throw Malformed();

                    // Longitud 0 significa «hasta el final».
                    long start = origin + (long)offset;
                    if (length == 0 && required) throw Malformed();
                    var range = new Range(start, length == 0 ? limit : start + (long)length);

                    if (required && !local && !IsInsideMedia(range)) throw Malformed();
                    if (required && range.End - range.Start > 256 * 1024 * 1024) throw Malformed();
                    yield return range;
                }
            }

            #endregion

            #region Lectura y anotación

            private bool IsInsideMedia(Range range) => _media.Any(media => range.Start >= media.Start && range.End <= media.End);

            private void BlankMedia(long offset, long size)
            {
                if (size == 0) return;
                if (offset < 0 || size < 0 || !IsInsideMedia(new Range(offset, offset + size))) throw Malformed();
                Zero(offset, size);
            }

            private void Zero(long offset, long length) => _edits.Add(new Edit(offset, null, length));

            /// <summary>Convierte el bloque en espacio libre: conserva su tamaño y pierde su contenido.</summary>
            private void Blank(BmffBox box)
            {
                if (box.Type == "uuid" && box.Length >= 16 && StructuralUuids.Contains(Convert.ToHexString(ReadBytes(box, 0, 16)))) return;

                _edits.Add(new Edit(box.Start + 4, "free"u8.ToArray(), 0));
                if (box.Length > 0) Zero(box.Content, box.Length);
            }

            #endregion
        }
    }
}
