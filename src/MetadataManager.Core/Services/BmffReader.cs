using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <param name="Content">Primer byte después de la cabecera.</param>
    internal readonly record struct BmffBox(string Type, long Start, long Content, long End)
    {
        public long Length => End - Content;
    }

    /// <summary>
    /// Lectura de la estructura de bloques de MP4, MOV, HEIC y formatos afines. Todo se comprueba contra
    /// los límites de cada bloque: un archivo dañado lanza <see cref="InvalidDataException"/>.
    /// </summary>
    internal abstract class BmffReader
    {
        private const int BlockSize = 64 * 1024;

        private readonly Stream _stream;

        protected BmffReader(Stream stream)
        {
            _stream = stream;
            FileLength = stream.Length;
        }

        protected long FileLength { get; }

        internal static InvalidDataException Malformed() => new(CoreStrings.CleanContainerInvalid);

        protected List<BmffBox> ReadBoxes(long start, long end, bool topLevel = false)
        {
            var boxes = new List<BmffBox>();
            byte[] header = new byte[16];

            for (long position = start; position < end;)
            {
                // QuickTime cierra algunos contenedores con cuatro ceros.
                if (end - position < 8)
                {
                    if (!IsZero(position, end)) throw Malformed();
                    break;
                }

                Read(position, header.AsSpan(0, 8));
                long size = BinaryPrimitives.ReadUInt32BigEndian(header);
                string type = Encoding.Latin1.GetString(header, 4, 4);
                int headerSize = 8;

                if (size == 0 && type == "\0\0\0\0")
                {
                    if (!IsZero(position, end)) throw Malformed();
                    break;
                }

                if (size == 1)
                {
                    if (end - position < 16) throw Malformed();
                    Read(position + 8, header.AsSpan(8, 8));
                    size = (long)Math.Min(BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8)), long.MaxValue);
                    headerSize = 16;
                }
                else if (size == 0 && topLevel)
                {
                    size = end - position;
                }

                // Una grabación cortada deja el bloque de datos más corto de lo que dice.
                if (size > end - position && topLevel && type == "mdat") size = end - position;
                if (size < headerSize || size > end - position) throw Malformed();

                boxes.Add(new BmffBox(type, position, position + headerSize, position + size));
                position += size;
            }

            return boxes;
        }

        protected BmffBox Find(BmffBox parent, string type)
        {
            foreach (var box in ReadBoxes(parent.Content, parent.End))
            {
                if (box.Type == type) return box;
            }

            throw Malformed();
        }

        protected int ReadVersion(BmffBox box) => ReadBytes(box, 0, 1)[0];

        protected uint ReadUInt32(BmffBox box, long offset) => BinaryPrimitives.ReadUInt32BigEndian(ReadBytes(box, offset, 4));

        /// <summary>Lee <paramref name="count"/> filas de <paramref name="columns"/> números de 32 bits.</summary>
        protected uint[] ReadTable(BmffBox box, long offset, uint count, int columns)
        {
            byte[] bytes = ReadBytes(box, offset, (long)count * columns * 4);
            uint[] values = new uint[bytes.Length / 4];
            for (int i = 0; i < values.Length; i++) values[i] = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i * 4));
            return values;
        }

        protected byte[] ReadBytes(BmffBox box, long offset, long count)
        {
            if (offset < 0 || count < 0 || offset + count > box.Length || count > Array.MaxLength) throw Malformed();
            byte[] bytes = new byte[count];
            Read(box.Content + offset, bytes);
            return bytes;
        }

        private void Read(long position, Span<byte> buffer)
        {
            _stream.Position = position;
            _stream.ReadExactly(buffer);
        }

        private bool IsZero(long start, long end)
        {
            byte[] buffer = new byte[BlockSize];

            for (long position = start; position < end; position += BlockSize)
            {
                var block = buffer.AsSpan(0, (int)Math.Min(BlockSize, end - position));
                Read(position, block);
                if (block.ContainsAnyExcept((byte)0)) return false;
            }

            return true;
        }

        /// <summary>Tipo de una pista: «vide», «soun», «meta»...</summary>
        protected string ReadHandler(BmffBox media) => Encoding.Latin1.GetString(ReadBytes(Find(media, "hdlr"), 8, 4));
    }

    /// <summary>Lector secuencial de campos big-endian que no se sale de su bloque.</summary>
    internal sealed class BmffFields
    {
        private readonly byte[] _data;
        private int _position;

        public BmffFields(byte[] data) => _data = data;

        public int Byte() => (int)Number(1);

        public uint UInt16() => (uint)Number(2);

        public uint UInt32() => (uint)Number(4);

        public void Skip(int count) => Take(count);

        public string Code() => Encoding.Latin1.GetString(Take(4));

        /// <summary>Texto terminado en cero; vacío si ya no queda nada.</summary>
        public string Text()
        {
            int end = Array.IndexOf(_data, (byte)0, _position);
            if (end < 0) end = _data.Length;
            string text = Encoding.UTF8.GetString(_data, _position, end - _position);
            _position = Math.Min(end + 1, _data.Length);
            return text;
        }

        public ulong Number(int size)
        {
            ulong value = 0;
            foreach (byte part in Take(size)) value = (value << 8) | part;
            return value;
        }

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > _data.Length - _position) throw BmffReader.Malformed();
            var part = _data.AsSpan(_position, count);
            _position += count;
            return part;
        }
    }
}
