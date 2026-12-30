using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MetadataManager.Models;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>
    /// Etiquetas de los vídeos y audios MP4, MOV y M4A que MetadataExtractor no lee: título, autor,
    /// ubicación, dispositivo y pistas con el recorrido GPS. Sin ellas, un vídeo con coordenadas
    /// parecería no revelar nada.
    /// </summary>
    internal static class MediaMetadataReader
    {
        private const int MaxValueLength = 1000;

        /// <summary>Nombres en inglés, como los del resto de etiquetas: <see cref="PrivacyAnalyzer"/> los clasifica por ellos.</summary>
        private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
        {
            ["©nam"] = "Title", ["titl"] = "Title", ["title"] = "Title", ["displayname"] = "Title",
            ["©ART"] = "Artist", ["perf"] = "Artist", ["artist"] = "Artist",
            ["aART"] = "Album Artist", ["©wrt"] = "Composer",
            ["©aut"] = "Author", ["auth"] = "Author", ["author"] = "Author",
            ["©alb"] = "Album", ["albm"] = "Album", ["album"] = "Album", ["©gen"] = "Genre", ["genre"] = "Genre",
            ["©cmt"] = "Comment", ["comment"] = "Comment",
            ["©des"] = "Description", ["desc"] = "Description", ["ldes"] = "Description", ["dscp"] = "Description",
            ["©inf"] = "Description", ["information"] = "Description", ["description"] = "Description",
            ["©key"] = "Keywords", ["keywords"] = "Keywords", ["kywd"] = "Keywords",
            ["©cpy"] = "Copyright", ["cprt"] = "Copyright", ["copyright"] = "Copyright",
            ["©too"] = "Software", ["©swr"] = "Software", ["©enc"] = "Software", ["software"] = "Software", ["encoder"] = "Software",
            ["com.android.version"] = "Android Version",
            ["©mak"] = "Make", ["make"] = "Make", ["com.android.manufacturer"] = "Make",
            ["©mod"] = "Model", ["model"] = "Model", ["com.android.model"] = "Model",
            ["©day"] = "Date Created", ["creationdate"] = "Date Created", ["date"] = "Date Created",
            ["©xyz"] = "Location", ["location.ISO6709"] = "Location", ["location"] = "Location",
            ["location.name"] = "LocationShown"
        };

        /// <summary>Bloques de 3GP: una cabecera de versión e idioma y luego el texto.</summary>
        private static readonly HashSet<string> MobileTypes = new(StringComparer.Ordinal) { "titl", "auth", "perf", "dscp", "cprt", "albm" };

        private static readonly Regex Iso6709 = new(@"^([+-]\d{1,2}(?:\.\d+)?)([+-]\d{1,3}(?:\.\d+)?)", RegexOptions.CultureInvariant);

        /// <summary>Etiquetas encontradas; vacío si el archivo no es de esta familia o está dañado.</summary>
        public static IReadOnlyList<MetadataEntry> Read(string path)
        {
            if (!BmffCleaner.CanClean(path)) return Array.Empty<MetadataEntry>();

            var tags = new List<(string Name, string Value)>();

            try
            {
                using var stream = SharedFile.OpenRead(path);
                new TagReader(stream, tags).Run();
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Lo leído hasta el error sigue siendo útil.
            }

            var entries = new List<MetadataEntry>();

            foreach (var (name, value) in tags)
            {
                if (name != "Location" || ParseCoordinates(value) is not string coordinates) continue;
                entries.Add(new MetadataEntry(CoreStrings.CategorySummary, CoreStrings.PropertyCoordinates, coordinates, key: MetadataKeys.Coordinates));
                break;
            }

            entries.AddRange(tags.Select(tag => new MetadataEntry(CoreStrings.CategoryMedia, tag.Name,
                tag.Value.Length <= MaxValueLength ? tag.Value : tag.Value[..MaxValueLength] + "…")));

            return entries;
        }

        /// <summary>«+40.4168-003.7038+650/» pasa a «40.4168, -3.7038». Null si está en grados y minutos o no es una posición.</summary>
        internal static string? ParseCoordinates(string text)
        {
            var match = Iso6709.Match(text);
            if (!match.Success) return null;

            double latitude = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            double longitude = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            if (Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180 || (latitude == 0 && longitude == 0)) return null;

            return string.Format(CultureInfo.InvariantCulture, "{0:0.######}, {1:0.######}", latitude, longitude);
        }

        private sealed class TagReader : BmffReader
        {
            private readonly List<(string Name, string Value)> _tags;

            public TagReader(Stream stream, List<(string Name, string Value)> tags) : base(stream) => _tags = tags;

            public void Run()
            {
                foreach (var movie in ReadBoxes(0, FileLength, topLevel: true).Where(box => box.Type == "moov"))
                {
                    foreach (var box in ReadBoxes(movie.Content, movie.End))
                    {
                        if (box.Type == "udta") ReadUserData(box);
                        else if (box.Type == "meta") ReadMeta(box);
                        else if (box.Type == "trak") ReadTrack(box);
                    }
                }
            }

            private void ReadTrack(BmffBox track)
            {
                var children = ReadBoxes(track.Content, track.End);

                foreach (var box in children)
                {
                    if (box.Type == "udta") ReadUserData(box);
                    else if (box.Type == "meta") ReadMeta(box);
                    else if (box.Type == "mdia" && ReadHandler(box) is "meta" or "camm")
                    {
                        var table = Find(Find(box, "minf"), "stbl");
                        string format = Encoding.Latin1.GetString(ReadBytes(Find(table, "stsd"), 12, 4));

                        // GoPro y Android guardan en estas pistas la posición de cada instante.
                        if (format is "gpmd" or "camm") Add("GPS Track", format);
                        else Add("Data Track", format);
                    }
                }
            }

            private void ReadUserData(BmffBox data)
            {
                foreach (var box in ReadBoxes(data.Content, data.End))
                {
                    if (box.Type == "meta") ReadMeta(box);
                    else if (box.Type == "loci") ReadMobileLocation(box);
                    else if (MobileTypes.Contains(box.Type)) AddKnown(box.Type, ReadMobileText(box));
                    else if (box.Type[0] == '©' && box.Length > 4)
                    {
                        // Longitud, idioma y texto; puede haber más idiomas detrás.
                        int length = BinaryPrimitives.ReadUInt16BigEndian(ReadBytes(box, 0, 2));
                        AddKnown(box.Type, Encoding.UTF8.GetString(ReadBytes(box, 4, Math.Min(length, box.Length - 4))));
                    }
                }
            }

            /// <summary>Etiquetas de iTunes y de Apple: una lista de valores y, en las de Apple, otra con sus nombres.</summary>
            private void ReadMeta(BmffBox meta)
            {
                // En MP4 lleva delante cuatro bytes de versión que en QuickTime no existen.
                bool plain = meta.Length >= 8 && Encoding.Latin1.GetString(ReadBytes(meta, 4, 4)) == "hdlr";
                var children = ReadBoxes(meta.Content + (plain ? 0 : 4), meta.End);
                var keys = new List<string>();

                foreach (var box in children.Where(box => box.Type == "keys"))
                {
                    foreach (var key in ReadBoxes(box.Content + 8, box.End)) keys.Add(Encoding.UTF8.GetString(ReadBytes(key, 0, key.Length)));
                }

                foreach (var item in children.Where(box => box.Type == "ilst").SelectMany(list => ReadBoxes(list.Content, list.End)))
                {
                    string name = item.Type;

                    if (keys.Count > 0)
                    {
                        uint index = BinaryPrimitives.ReadUInt32BigEndian(Encoding.Latin1.GetBytes(item.Type));
                        if (index == 0 || index > keys.Count) continue;
                        name = keys[(int)index - 1];
                    }
                    else if (item.Type == "----")
                    {
                        name = ReadCustomName(item);
                    }

                    foreach (var data in ReadBoxes(item.Content, item.End).Where(box => box.Type == "data" && box.Length >= 8))
                    {
                        AddKnown(name, ReadValue(data));
                    }
                }
            }

            private string ReadCustomName(BmffBox item)
            {
                var name = ReadBoxes(item.Content, item.End).FirstOrDefault(box => box.Type == "name" && box.Length > 4);
                return name.Type is null ? "----" : Encoding.UTF8.GetString(ReadBytes(name, 4, name.Length - 4));
            }

            /// <summary>Solo textos y números: las carátulas y otros binarios se omiten.</summary>
            private string? ReadValue(BmffBox data)
            {
                uint type = ReadUInt32(data, 0) & 0xFFFFFF;
                if (type is not (1 or 2 or 21 or 23) || data.Length > 1024 * 1024) return null;
                byte[] value = ReadBytes(data, 8, data.Length - 8);

                return (type, value.Length) switch
                {
                    (1, _) => Encoding.UTF8.GetString(value),
                    (2, _) => Encoding.BigEndianUnicode.GetString(value),
                    (21, 1) => ((sbyte)value[0]).ToString(CultureInfo.InvariantCulture),
                    (21, 2) => BinaryPrimitives.ReadInt16BigEndian(value).ToString(CultureInfo.InvariantCulture),
                    (21, 4) => BinaryPrimitives.ReadInt32BigEndian(value).ToString(CultureInfo.InvariantCulture),
                    (23, 4) => BinaryPrimitives.ReadSingleBigEndian(value).ToString(CultureInfo.InvariantCulture),
                    _ => null
                };
            }

            private string ReadMobileText(BmffBox box)
            {
                if (box.Length <= 6) return string.Empty;
                byte[] value = ReadBytes(box, 6, box.Length - 6);
                return value is [0xFE, 0xFF, ..] ? Encoding.BigEndianUnicode.GetString(value, 2, value.Length - 2) : Encoding.UTF8.GetString(value);
            }

            private void ReadMobileLocation(BmffBox box)
            {
                var fields = new BmffFields(ReadBytes(box, 0, box.Length));
                fields.Skip(6);
                string place = fields.Text();
                fields.Skip(1);
                double longitude = unchecked((int)fields.UInt32()) / 65536.0;
                double latitude = unchecked((int)fields.UInt32()) / 65536.0;

                Add("Location", string.Format(CultureInfo.InvariantCulture, "{0:+00.0000;-00.0000}{1:+000.0000;-000.0000}/", latitude, longitude));
                Add("LocationShown", place);
            }

            private void AddKnown(string key, string? value)
            {
                const string applePrefix = "com.apple.quicktime.";
                if (key.StartsWith(applePrefix, StringComparison.OrdinalIgnoreCase)) key = key[applePrefix.Length..];
                Add(Names.TryGetValue(key, out string? name) ? name : key, value);
            }

            private void Add(string name, string? value)
            {
                value = value?.Trim('\0', ' ', '\r', '\n');
                if (string.IsNullOrEmpty(value)) return;

                // Dos valores distintos de la misma etiqueta (por ejemplo, de dos pistas) se muestran los dos.
                var same = _tags.Where(tag => tag.Name == name || tag.Name.StartsWith(name + " [", StringComparison.Ordinal)).ToList();
                if (same.Any(tag => tag.Value == value)) return;
                _tags.Add((same.Count == 0 ? name : $"{name} [{same.Count + 1}]", value));
            }
        }
    }
}
