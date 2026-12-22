using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace MetadataManager.Services
{
    /// <summary>
    /// Quita de un JPEG solo los metadatos de los tipos elegidos (ubicación, nombres...) y conserva
    /// los demás, sin recomprimir la imagen. Trata EXIF, XMP, IPTC y comentarios. Un bloque que no
    /// se puede interpretar se elimina entero: es preferible a dejar dentro lo que se quería quitar.
    /// </summary>
    internal static class SelectiveJpegCleaner
    {
        private const ushort ExifPointer = 0x8769;
        private const ushort GpsPointer = 0x8825;
        private const ushort InteroperabilityPointer = 0xA005;
        private const int IptcResource = 0x0404;
        private const int IptcDigestResource = 0x0425;
        private const int MaxSegment = 65533;

        private static readonly byte[] ExifHeader = Encoding.ASCII.GetBytes("Exif\0\0");
        private static readonly byte[] XmpHeader = Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0");
        private static readonly byte[] ExtendedXmpHeader = Encoding.ASCII.GetBytes("http://ns.adobe.com/xmp/extension/\0");
        private static readonly byte[] PhotoshopHeader = Encoding.ASCII.GetBytes("Photoshop 3.0\0");
        private static readonly byte[] MultiPictureHeader = Encoding.ASCII.GetBytes("MPF\0");

        private static readonly Dictionary<PrivacyKind, ushort[]> ExifTags = new()
        {
            [PrivacyKind.Location] = new ushort[] { GpsPointer },
            [PrivacyKind.Person] = new ushort[] { 0x013B, 0x8298, 0x9C9D, 0xA430 },
            // Las notas del fabricante guardan el número de serie en posiciones propias de cada marca.
            [PrivacyKind.SerialNumber] = new ushort[] { 0xA431, 0xA435, 0xA420, 0x927C },
            [PrivacyKind.Comment] = new ushort[] { 0x9286, 0x010E, 0x9C9B, 0x9C9C, 0x9C9E, 0x9C9F },
            [PrivacyKind.Device] = new ushort[] { 0x010F, 0x0110, 0xA433, 0xA434 },
            [PrivacyKind.Software] = new ushort[] { 0x0131, 0x000B },
            [PrivacyKind.Date] = new ushort[] { 0x0132, 0x9003, 0x9004, 0x9010, 0x9011, 0x9012, 0x9290, 0x9291, 0x9292 }
        };

        /// <summary>Campos del registro 2 de IPTC.</summary>
        private static readonly Dictionary<PrivacyKind, byte[]> IptcFields = new()
        {
            [PrivacyKind.Location] = new byte[] { 26, 27, 90, 92, 95, 100, 101 },
            [PrivacyKind.Person] = new byte[] { 80, 85, 110, 115, 116, 118, 122 },
            [PrivacyKind.Comment] = new byte[] { 5, 25, 40, 105, 120 },
            [PrivacyKind.Software] = new byte[] { 65, 70 },
            [PrivacyKind.Date] = new byte[] { 55, 60, 62, 63 }
        };

        /// <summary>Devuelve el JPEG sin esos datos, o null si el contenido no es un JPEG correcto.</summary>
        public static byte[]? Clean(byte[] data, IReadOnlySet<PrivacyKind> kinds)
        {
            if (!LosslessImageStripper.IsJpeg(data)) return null;

            using var output = new MemoryStream(data.Length);
            output.Write(data, 0, 2);
            int position = 2;

            while (position + 1 < data.Length)
            {
                if (data[position] != 0xFF) return null;

                int markerIndex = position + 1;
                while (markerIndex < data.Length && data[markerIndex] == 0xFF) markerIndex++;
                if (markerIndex >= data.Length) return null;

                byte marker = data[markerIndex];

                // Lo que sigue al final (vídeo, imágenes MPF) puede llevar su propio EXIF con ubicación.
                if (marker == 0xD9)
                {
                    output.Write(new byte[] { 0xFF, 0xD9 });
                    return output.ToArray();
                }

                if (markerIndex + 2 >= data.Length) return null;

                int length = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(markerIndex + 1));
                int end = markerIndex + 1 + length;
                if (length < 2 || end > data.Length) return null;

                byte[]? payload = CleanSegment(marker, data[(markerIndex + 3)..end], kinds);

                if (payload is not null)
                {
                    output.Write(new byte[] { 0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2) });
                    output.Write(payload);
                }

                position = end;
                if (marker != 0xDA) continue;

                int scanStart = position;
                position = LosslessImageStripper.FindScanEnd(data, position);
                output.Write(data, scanStart, position - scanStart);
                if (position >= data.Length) return output.ToArray();
            }

            return null;
        }

        /// <summary>Contenido limpio del segmento, o null para descartarlo.</summary>
        private static byte[]? CleanSegment(byte marker, byte[] payload, IReadOnlySet<PrivacyKind> kinds)
        {
            var span = payload.AsSpan();

            switch (marker)
            {
                case 0xFE:
                    return kinds.Contains(PrivacyKind.Comment) ? null : payload;

                case 0xE1 when span.StartsWith(ExifHeader):
                    return CleanExif(payload, kinds) ? payload : null;

                case 0xE1 when span.StartsWith(XmpHeader):
                    byte[]? xmp = CleanXmp(payload[XmpHeader.Length..], kinds);
                    return xmp is null || xmp.Length + XmpHeader.Length > MaxSegment ? null : XmpHeader.Concat(xmp).ToArray();

                case 0xE1 when span.StartsWith(ExtendedXmpHeader):
                    return null;   // XMP troceado: no se puede filtrar por partes

                case 0xE2 when span.StartsWith(MultiPictureHeader):
                    return null;   // índice de las imágenes que se descartan tras el final

                case 0xED when span.StartsWith(PhotoshopHeader):
                    return CleanPhotoshop(payload, kinds);

                default:
                    return payload;
            }
        }

        #region EXIF

        /// <summary>
        /// Borra las etiquetas dentro del propio bloque, sin mover el resto de los datos: así siguen
        /// valiendo todos los desplazamientos. Devuelve false si el bloque no es legible.
        /// </summary>
        internal static bool CleanExif(byte[] payload, IReadOnlySet<PrivacyKind> kinds)
        {
            var tiff = payload.AsSpan(ExifHeader.Length);
            if (tiff.Length < 8) return false;

            bool littleEndian = tiff[0] == 'I' && tiff[1] == 'I';
            if (!littleEndian && !(tiff[0] == 'M' && tiff[1] == 'M')) return false;

            var tags = kinds.Where(ExifTags.ContainsKey).SelectMany(kind => ExifTags[kind]).ToHashSet();
            var visited = new HashSet<uint>();
            uint offset = ReadUInt32(tiff, 4, littleEndian);

            while (offset != 0)
            {
                if (!visited.Add(offset) || !CleanDirectory(tiff, offset, littleEndian, tags, visited, out offset)) return false;
            }

            return true;
        }

        private static bool CleanDirectory(Span<byte> tiff, uint offset, bool littleEndian, HashSet<ushort> tags, HashSet<uint> visited, out uint next)
        {
            next = 0;
            if (offset + 2L > tiff.Length) return false;

            int start = (int)offset;
            int count = ReadUInt16(tiff, start, littleEndian);
            long end = start + 2L + (count * 12L);
            if (end > tiff.Length) return false;

            // Algunos programas omiten el puntero al directorio siguiente cuando no hay más.
            int tail = (int)Math.Min(4, tiff.Length - end);
            if (tail == 4) next = ReadUInt32(tiff, (int)end, littleEndian);

            int kept = 0;

            for (int index = 0; index < count; index++)
            {
                int entry = start + 2 + (index * 12);
                ushort tag = ReadUInt16(tiff, entry, littleEndian);
                uint value = ReadUInt32(tiff, entry + 8, littleEndian);

                if (tags.Contains(tag))
                {
                    if (tag == GpsPointer) EraseDirectory(tiff, value, littleEndian);
                    else EraseValue(tiff, entry, littleEndian);
                    continue;
                }

                if (tag is ExifPointer or InteroperabilityPointer && visited.Add(value) &&
                    !CleanDirectory(tiff, value, littleEndian, tags, visited, out _))
                {
                    return false;
                }

                // Cada entrada conservada ocupa el hueco de las eliminadas.
                if (kept != index) tiff.Slice(entry, 12).CopyTo(tiff[(start + 2 + (kept * 12))..]);
                kept++;
            }

            if (kept == count) return true;

            int newEnd = start + 2 + (kept * 12);
            tiff.Slice((int)end, tail).CopyTo(tiff[newEnd..]);
            tiff[(newEnd + tail)..((int)end + tail)].Clear();
            WriteUInt16(tiff, start, (ushort)kept, littleEndian);
            return true;
        }

        /// <summary>Pone a cero un directorio y los datos a los que apunta.</summary>
        private static void EraseDirectory(Span<byte> tiff, uint offset, bool littleEndian)
        {
            if (offset < 8 || offset + 2L > tiff.Length) return;

            int start = (int)offset;
            int count = ReadUInt16(tiff, start, littleEndian);
            int available = Math.Min(count, (tiff.Length - start - 2) / 12);

            for (int index = 0; index < available; index++) EraseValue(tiff, start + 2 + (index * 12), littleEndian);
            tiff.Slice(start, 2 + (available * 12)).Clear();
        }

        /// <summary>Un valor de más de cuatro bytes se guarda fuera de su entrada: se borra también ahí.</summary>
        private static void EraseValue(Span<byte> tiff, int entry, bool littleEndian)
        {
            int size = ReadUInt16(tiff, entry + 2, littleEndian) switch
            {
                3 or 8 => 2,
                4 or 9 or 11 => 4,
                5 or 10 or 12 => 8,
                _ => 1
            };

            long length = (long)ReadUInt32(tiff, entry + 4, littleEndian) * size;
            long offset = ReadUInt32(tiff, entry + 8, littleEndian);

            if (length > 4 && offset >= 8 && offset + length <= tiff.Length) tiff.Slice((int)offset, (int)length).Clear();
        }

        private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset, bool littleEndian) => littleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(data[offset..])
            : BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);

        private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset, bool littleEndian) => littleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(data[offset..])
            : BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);

        private static void WriteUInt16(Span<byte> data, int offset, ushort value, bool littleEndian)
        {
            if (littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(data[offset..], value);
            else BinaryPrimitives.WriteUInt16BigEndian(data[offset..], value);
        }

        #endregion

        #region XMP

        private static byte[]? CleanXmp(byte[] packet, IReadOnlySet<PrivacyKind> kinds)
        {
            try
            {
                using var stream = new MemoryStream(packet, writable: false);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);

                bool ShouldRemove(XName name) =>
                    name.LocalName == "HasExtendedXMP" ||
                    (!name.NamespaceName.EndsWith("rdf-syntax-ns#", StringComparison.Ordinal) &&
                     PrivacyAnalyzer.ClassifyTag(name.LocalName) is PrivacyKind kind && kinds.Contains(kind));

                foreach (var element in document.Descendants().ToList())
                {
                    foreach (var attribute in element.Attributes().Where(item => !item.IsNamespaceDeclaration && ShouldRemove(item.Name)).ToList())
                    {
                        attribute.Remove();
                    }

                    if (element.Parent is not null && ShouldRemove(element.Name)) element.Remove();
                }

                return Encoding.UTF8.GetBytes(document.ToString(SaveOptions.DisableFormatting));
            }
            catch (XmlException)
            {
                return null;
            }
        }

        #endregion

        #region IPTC

        private static byte[]? CleanPhotoshop(byte[] payload, IReadOnlySet<PrivacyKind> kinds)
        {
            var fields = kinds.Where(IptcFields.ContainsKey).SelectMany(kind => IptcFields[kind]).ToHashSet();
            if (fields.Count == 0) return payload;

            using var output = new MemoryStream(payload.Length);
            output.Write(PhotoshopHeader);
            int position = PhotoshopHeader.Length;

            // Cada recurso: «8BIM», identificador, nombre y datos, los dos últimos con longitud par.
            while (position + 12 <= payload.Length)
            {
                int start = position;
                if (Encoding.ASCII.GetString(payload, start, 4) != "8BIM") return null;

                int id = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(start + 4));
                int nameLength = payload[start + 6] + 1;
                int sizeIndex = start + 6 + nameLength + (nameLength % 2);
                if (sizeIndex + 4 > payload.Length) return null;

                uint size = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(sizeIndex));
                int content = sizeIndex + 4;
                if (content + (long)size > payload.Length) return null;

                position = (int)Math.Min(payload.Length, content + size + (size % 2));

                if (id == IptcDigestResource) continue;   // suma de control del IPTC original

                if (id != IptcResource)
                {
                    output.Write(payload, start, position - start);
                    continue;
                }

                byte[]? iptc = CleanIptc(payload.AsSpan(content, (int)size), fields);
                if (iptc is null || iptc.Length == 0) continue;

                byte[] length = new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(length, iptc.Length);
                output.Write(payload, start, sizeIndex - start);
                output.Write(length);
                output.Write(iptc);
                if (iptc.Length % 2 == 1) output.WriteByte(0);
            }

            return output.Length == PhotoshopHeader.Length ? null : output.ToArray();
        }

        private static byte[]? CleanIptc(ReadOnlySpan<byte> data, HashSet<byte> fields)
        {
            using var output = new MemoryStream(data.Length);
            int position = 0;

            while (position + 5 <= data.Length && data[position] == 0x1C)
            {
                int length = BinaryPrimitives.ReadUInt16BigEndian(data[(position + 3)..]);
                int total = 5 + length;

                // El bit alto indica una longitud ampliada, que en la práctica no se usa.
                if (length > 0x7FFF || position + total > data.Length) return null;

                bool remove = data[position + 1] == 2 && fields.Contains(data[position + 2]);
                if (!remove) output.Write(data.Slice(position, total));
                position += total;
            }

            return output.ToArray();
        }

        #endregion
    }
}
