using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MetadataManager.Services
{
    /// <summary>
    /// Eliminación de metadatos en JPEG, PNG, GIF y WebP sin recomprimir: se copian los datos de imagen
    /// tal cual y se descartan únicamente los bloques que transportan información añadida
    /// (EXIF, XMP, IPTC, comentarios, perfiles y marcas de tiempo).
    /// </summary>
    public static class LosslessImageStripper
    {
        private const int JpegSoi = 0xD8;
        private const int JpegEoi = 0xD9;
        private const int JpegSos = 0xDA;

        // APP0 mínimo (JFIF) que se vuelve a insertar para que cualquier decodificador
        // encuentre una cabecera estándar tras eliminar los originales.
        private static readonly byte[] MinimalJfif =
        {
            0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00,
            0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00
        };

        /// <summary>Identificador del segmento APP14 que indica cómo están codificados los colores.</summary>
        private static readonly byte[] AdobeIdentifier = Encoding.ASCII.GetBytes("Adobe");

        // Bloques PNG que afectan a cómo se ve la imagen (incluida la animación) y por tanto se conservan.
        private static readonly HashSet<string> PngChunksToKeep = new(StringComparer.Ordinal)
        {
            "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "sBIT", "bKGD", "pHYs", "hIST", "sPLT",
            "cICP", "acTL", "fcTL", "fdAT"
        };

        // Bloques WebP con datos de imagen. El resto (EXIF, XMP y desconocidos) se descarta.
        private static readonly HashSet<string> WebPChunksToKeep = new(StringComparer.Ordinal)
        {
            "VP8 ", "VP8L", "VP8X", "ALPH", "ANIM", "ANMF", "ICCP"
        };

        private const byte WebPExifFlag = 0x08;
        private const byte WebPXmpFlag = 0x04;

        /// <summary>
        /// Devuelve los bytes del fichero sin metadatos, o null si el contenido no es
        /// un JPEG, PNG, GIF o WebP reconocible (el llamante debe recurrir entonces a otra estrategia).
        /// </summary>
        /// <param name="orientation">
        /// Orientación EXIF original (1-8). Si es distinta de 1 se reinserta un bloque EXIF
        /// mínimo con esa única etiqueta, para que la imagen siga viéndose derecha.
        /// </param>
        public static byte[]? Strip(byte[] source, int orientation = 1)
        {
            if (IsJpeg(source)) return StripJpeg(source, orientation);
            if (IsPng(source)) return StripPng(source, orientation);
            if (IsGif(source)) return StripGif(source);
            if (IsWebP(source)) return StripWebP(source, orientation);
            return null;
        }

        public static bool IsJpeg(byte[] data) => data.Length > 3 && data[0] == 0xFF && data[1] == JpegSoi;

        public static bool IsPng(byte[] data) =>
            data.Length > 8 && data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G';

        public static bool IsGif(byte[] data) =>
            data.Length > 13 && data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'8';

        public static bool IsWebP(byte[] data) =>
            data.Length > 20 && Encoding.ASCII.GetString(data, 0, 4) == "RIFF" && Encoding.ASCII.GetString(data, 8, 4) == "WEBP";

        /// <summary>
        /// Bloque APP1/EXIF mínimo: cabecera TIFF little-endian con un IFD0 que contiene
        /// únicamente la etiqueta 0x0112 (Orientation).
        /// </summary>
        internal static byte[] BuildOrientationSegment(int orientation)
        {
            byte value = (byte)Math.Clamp(orientation, 1, 8);

            return new byte[]
            {
                0xFF, 0xE1, 0x00, 0x22,                          // APP1, longitud 34
                (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
                (byte)'I', (byte)'I', 0x2A, 0x00,                // TIFF little-endian
                0x08, 0x00, 0x00, 0x00,                          // desplazamiento del IFD0
                0x01, 0x00,                                      // una entrada
                0x12, 0x01,                                      // etiqueta 0x0112 (Orientation)
                0x03, 0x00,                                      // tipo SHORT
                0x01, 0x00, 0x00, 0x00,                          // un valor
                value, 0x00, 0x00, 0x00,                         // valor + relleno
                0x00, 0x00, 0x00, 0x00                           // no hay IFD siguiente
            };
        }

        /// <summary>El mismo bloque sin la envoltura JPEG: es lo que esperan PNG (eXIf) y WebP (EXIF).</summary>
        private static byte[] BuildOrientationTiff(int orientation) => BuildOrientationSegment(orientation)[10..];

        private static byte[]? StripJpeg(byte[] data, int orientation)
        {
            using var body = new MemoryStream(data.Length);
            byte[]? adobe = null;
            int position = 2;

            while (position + 1 < data.Length)
            {
                // Fichero mal formado: no se toca.
                if (data[position] != 0xFF) return null;

                // Puede haber bytes de relleno 0xFF antes del identificador del marcador.
                int markerIndex = position + 1;
                while (markerIndex < data.Length && data[markerIndex] == 0xFF) markerIndex++;
                if (markerIndex >= data.Length) return null;

                byte marker = data[markerIndex];

                // Lo que haya después de EOI (vídeo de una foto en movimiento, miniaturas MPF con su
                // propio EXIF) no forma parte de la imagen y puede llevar metadatos: no se copia.
                if (marker == JpegEoi)
                {
                    body.WriteByte(0xFF);
                    body.WriteByte(JpegEoi);
                    return BuildJpeg(body, adobe, orientation);
                }

                int lengthIndex = markerIndex + 1;
                if (lengthIndex + 1 >= data.Length) return null;

                int segmentLength = (data[lengthIndex] << 8) | data[lengthIndex + 1];
                if (segmentLength < 2 || lengthIndex + segmentLength > data.Length) return null;

                position = lengthIndex + segmentLength;

                bool isApplicationSegment = marker >= 0xE0 && marker <= 0xEF;
                bool isComment = marker == 0xFE;

                if (marker == 0xEE && data.AsSpan(lengthIndex + 2, segmentLength - 2).StartsWith(AdobeIdentifier))
                {
                    adobe = data[lengthIndex..position];
                }

                if (isApplicationSegment || isComment) continue;

                body.WriteByte(0xFF);
                body.WriteByte(marker);
                body.Write(data, lengthIndex, segmentLength);

                if (marker != JpegSos) continue;

                // Los datos comprimidos se copian sin analizar hasta el siguiente marcador. Un JPEG
                // progresivo tiene varios barridos, así que después puede haber más segmentos.
                int scanStart = position;
                position = FindScanEnd(data, position);
                body.Write(data, scanStart, position - scanStart);

                // Archivo truncado, sin marca de fin: se conserva lo que haya.
                if (position >= data.Length) return BuildJpeg(body, adobe, orientation);
            }

            return null;
        }

        /// <summary>Posición del primer marcador real tras un barrido, o el final de los datos.</summary>
        internal static int FindScanEnd(byte[] data, int position)
        {
            for (; position + 1 < data.Length; position++)
            {
                if (data[position] != 0xFF) continue;

                byte next = data[position + 1];

                // 00 es un 0xFF literal, D0-D7 son marcas de reinicio y FF es relleno.
                if (next is not (0x00 or 0xFF) && next is not (>= 0xD0 and <= 0xD7)) return position;
            }

            return data.Length;
        }

        /// <summary>
        /// Monta el JPEG limpio. Si el original declaraba sus colores con el segmento de Adobe se conserva
        /// ese y se omite el JFIF, que indica YCbCr y falsearía los colores de una imagen RGB o CMYK.
        /// </summary>
        private static byte[] BuildJpeg(MemoryStream body, byte[]? adobe, int orientation)
        {
            using var output = new MemoryStream((int)body.Length + 64);
            output.WriteByte(0xFF);
            output.WriteByte(JpegSoi);

            if (adobe is null) output.Write(MinimalJfif);
            if (orientation > 1) output.Write(BuildOrientationSegment(orientation));

            if (adobe is not null)
            {
                output.WriteByte(0xFF);
                output.WriteByte(0xEE);
                output.Write(adobe);
            }

            body.WriteTo(output);
            return output.ToArray();
        }

        private static byte[]? StripPng(byte[] data, int orientation)
        {
            using var output = new MemoryStream(data.Length);
            output.Write(data, 0, 8);

            int position = 8;

            while (position + 8 <= data.Length)
            {
                int length = ReadBigEndianInt32(data, position);
                if (length < 0 || position + 12L + length > data.Length) return null;

                string type = Encoding.ASCII.GetString(data, position + 4, 4);
                int totalLength = length + 12;

                if (PngChunksToKeep.Contains(type))
                {
                    output.Write(data, position, totalLength);
                }

                position += totalLength;

                if (type == "IHDR" && orientation > 1) WritePngChunk(output, "eXIf", BuildOrientationTiff(orientation));
                if (type == "IEND") return output.ToArray();
            }

            return null;
        }

        private static void WritePngChunk(MemoryStream output, string type, byte[] content)
        {
            byte[] body = new byte[content.Length + 4];
            Encoding.ASCII.GetBytes(type, body);
            content.CopyTo(body, 4);

            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, content.Length);
            output.Write(number);
            output.Write(body);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(body));
            output.Write(number);
        }

        /// <summary>CRC-32 de los bloques PNG.</summary>
        private static uint Crc32(ReadOnlySpan<byte> data)
        {
            uint crc = 0xFFFFFFFF;

            foreach (byte value in data)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }

            return ~crc;
        }

        /// <summary>
        /// Copia un GIF descartando los comentarios y las extensiones de aplicación (XMP, perfiles),
        /// salvo las que indican las repeticiones de la animación. Los fotogramas no se tocan.
        /// </summary>
        private static byte[]? StripGif(byte[] data)
        {
            using var output = new MemoryStream(data.Length);

            int position = 13 + ColorTableLength(data[10]);
            if (position > data.Length) return null;
            output.Write(data, 0, position);

            while (position < data.Length)
            {
                int start = position;

                switch (data[position])
                {
                    case 0x3B:   // fin del archivo
                        output.WriteByte(0x3B);
                        return output.ToArray();

                    case 0x21:   // extensión
                        if (position + 2 >= data.Length) return null;

                        position = SkipGifSubBlocks(data, start + 2);
                        if (position < 0) return null;
                        if (!IsGifMetadata(data, start)) output.Write(data, start, position - start);
                        break;

                    case 0x2C:   // fotograma: descriptor, paleta local, tamaño de código LZW y datos
                        if (position + 10 >= data.Length) return null;

                        position = SkipGifSubBlocks(data, start + 11 + ColorTableLength(data[start + 9]));
                        if (position < 0) return null;
                        output.Write(data, start, position - start);
                        break;

                    default:
                        return null;
                }
            }

            return null;
        }

        private static bool IsGifMetadata(byte[] data, int start)
        {
            byte label = data[start + 1];
            if (label == 0xFE) return true;    // comentario
            if (label != 0xFF) return false;   // control gráfico o texto dibujado

            if (data[start + 2] != 11) return true;
            string application = Encoding.ASCII.GetString(data, start + 3, 11);
            return application is not ("NETSCAPE2.0" or "ANIMEXTS1.0");
        }

        private static int ColorTableLength(byte flags) => (flags & 0x80) != 0 ? 3 << ((flags & 0x07) + 1) : 0;

        /// <summary>Posición siguiente al terminador de una cadena de subbloques; -1 si está cortada.</summary>
        private static int SkipGifSubBlocks(byte[] data, int position)
        {
            while (position < data.Length)
            {
                int length = data[position++];
                if (length == 0) return position;
                position += length;
            }

            return -1;
        }

        /// <summary>Copia un WebP sin sus bloques EXIF y XMP y corrige la cabecera que los anuncia.</summary>
        private static byte[]? StripWebP(byte[] data, int orientation)
        {
            using var output = new MemoryStream(data.Length);
            output.Write(data, 0, 12);

            int position = 12;
            int flagsPosition = -1;
            bool hasImage = false;
            long end = Math.Min(data.Length, BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4)) + 8L);

            while (position + 8 <= end)
            {
                uint length = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position + 4));
                long next = position + 8L + length;
                if (next > end) return null;

                string type = Encoding.ASCII.GetString(data, position, 4);

                if (WebPChunksToKeep.Contains(type))
                {
                    hasImage |= type is "VP8 " or "VP8L" or "ANMF";

                    if (type == "VP8X")
                    {
                        if (length < 10) return null;
                        flagsPosition = (int)output.Position + 8;
                    }

                    output.Write(data, position, (int)(next - position));
                    if (length % 2 == 1) output.WriteByte(0);
                }

                // Los bloques ocupan siempre un número par de bytes.
                position = (int)Math.Min(next + (length % 2), end);
            }

            if (!hasImage) return null;

            // Solo el formato extendido (VP8X) admite EXIF.
            bool writeOrientation = orientation > 1 && flagsPosition >= 0;

            if (writeOrientation)
            {
                byte[] exif = BuildOrientationTiff(orientation);
                byte[] length = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(length, exif.Length);
                output.Write(Encoding.ASCII.GetBytes("EXIF"));
                output.Write(length);
                output.Write(exif);
            }

            byte[] result = output.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(result.Length - 8));

            if (flagsPosition >= 0)
            {
                result[flagsPosition] &= unchecked((byte)~(WebPExifFlag | WebPXmpFlag));
                if (writeOrientation) result[flagsPosition] |= WebPExifFlag;
            }

            return result;
        }

        private static int ReadBigEndianInt32(byte[] data, int offset) =>
            (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
    }
}
