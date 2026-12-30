using System;
using System.Collections.Generic;
using System.Linq;
using MetadataManager.Models;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Qué revela un metadato sobre quien creó el archivo, de más a menos delicado.</summary>
    public enum PrivacyKind
    {
        /// <summary>Lugar: coordenadas GPS, ciudad, país.</summary>
        Location,

        /// <summary>Nombres de personas u organizaciones.</summary>
        Person,

        /// <summary>Números de serie: relacionan entre sí todas las fotos de una misma cámara.</summary>
        SerialNumber,

        /// <summary>Texto libre: comentarios, descripciones, palabras clave.</summary>
        Comment,

        /// <summary>Marca y modelo del dispositivo.</summary>
        Device,

        /// <summary>Programa utilizado.</summary>
        Software,

        /// <summary>Fechas de captura o edición.</summary>
        Date
    }

    public enum PrivacyRisk
    {
        None,
        Low,
        Medium,
        High
    }

    /// <summary>Datos de un mismo tipo encontrados en un archivo.</summary>
    public sealed record PrivacyFinding(PrivacyKind Kind, IReadOnlyList<MetadataEntry> Entries)
    {
        public PrivacyRisk Risk => PrivacyAnalyzer.RiskOf(Kind);
    }

    /// <summary>
    /// Señala qué metadatos de un archivo comprometen la privacidad. Sirve para avisar antes de
    /// compartirlo y para comprobar, después de limpiarlo, que no queda nada delicado.
    /// </summary>
    public static class PrivacyAnalyzer
    {
        private const int MaxValueLength = 60;
        private const int MaxValues = 4;

        /// <summary>
        /// Nombres de etiqueta de MetadataExtractor (siempre en inglés) y de propiedades XMP sin prefijo.
        /// </summary>
        private static readonly Dictionary<string, PrivacyKind> KnownTags = BuildKnownTags();

        public static PrivacyRisk RiskOf(PrivacyKind kind) => kind switch
        {
            PrivacyKind.Location => PrivacyRisk.High,
            PrivacyKind.Person or PrivacyKind.SerialNumber or PrivacyKind.Comment => PrivacyRisk.Medium,
            _ => PrivacyRisk.Low
        };

        /// <summary>Agrupa por tipo los metadatos delicados, empezando por los de mayor riesgo.</summary>
        public static IReadOnlyList<PrivacyFinding> Analyze(IEnumerable<MetadataEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            return entries
                .Select(entry => (Entry: entry, Kind: Classify(entry)))
                .Where(item => item.Kind is not null)
                .GroupBy(item => item.Kind!.Value, item => item.Entry)
                .OrderBy(group => group.Key)
                .Select(group => new PrivacyFinding(group.Key, group.ToList()))
                .ToList();
        }

        public static PrivacyRisk OverallRisk(IReadOnlyList<PrivacyFinding> findings) =>
            findings.Count == 0 ? PrivacyRisk.None : findings.Max(finding => finding.Risk);

        /// <summary>Nombre de cada tipo de dato en el idioma activo.</summary>
        public static string Describe(PrivacyKind kind) => kind switch
        {
            PrivacyKind.Location => CoreStrings.PrivacyLocation,
            PrivacyKind.Person => CoreStrings.PrivacyPerson,
            PrivacyKind.SerialNumber => CoreStrings.PrivacySerialNumber,
            PrivacyKind.Comment => CoreStrings.PrivacyComment,
            PrivacyKind.Device => CoreStrings.PrivacyDevice,
            PrivacyKind.Software => CoreStrings.PrivacySoftware,
            _ => CoreStrings.PrivacyDate
        };

        /// <summary>Filas de la categoría «Privacidad» de la tabla de propiedades.</summary>
        internal static IEnumerable<MetadataEntry> BuildEntries(IReadOnlyList<PrivacyFinding> findings)
        {
            string level = OverallRisk(findings) switch
            {
                PrivacyRisk.High => CoreStrings.PrivacyRiskHigh,
                PrivacyRisk.Medium => CoreStrings.PrivacyRiskMedium,
                PrivacyRisk.Low => CoreStrings.PrivacyRiskLow,
                _ => CoreStrings.PrivacyRiskNone
            };

            yield return new MetadataEntry(CoreStrings.CategoryPrivacy, CoreStrings.PrivacyRisk, level);

            foreach (var finding in findings)
            {
                var values = finding.Entries.Select(entry => Shorten(entry.Value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                string text = string.Join("; ", values.Take(MaxValues));
                if (values.Count > MaxValues) text += "; …";

                yield return new MetadataEntry(CoreStrings.CategoryPrivacy, Describe(finding.Kind), text);
            }
        }

        private static PrivacyKind? Classify(MetadataEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.Value) || entry.Category == CoreStrings.CategoryPrivacy) return null;

            switch (entry.Key)
            {
                case MetadataKeys.Person: return PrivacyKind.Person;
                case MetadataKeys.Comment: return PrivacyKind.Comment;
                case MetadataKeys.Software: return PrivacyKind.Software;
                case MetadataKeys.Date: return PrivacyKind.Date;
            }

            // El resumen y la edición rápida repiten valores de otras categorías.
            if (entry.Category == CoreStrings.CategoryFile || entry.Category == CoreStrings.CategorySummary ||
                entry.Category == CoreStrings.CategoryQuickEdit || entry.Category == CoreStrings.CategoryDocument)
            {
                return null;
            }

            string name = entry.Name;

            // «Location [2]»: la misma etiqueta repetida en otra pista del vídeo.
            if (entry.Category == CoreStrings.CategoryMedia && name.IndexOf(" [", StringComparison.Ordinal) is > 0 and int repeated) name = name[..repeated];
            return ClassifyTag(Normalize(name));
        }

        /// <summary>Tipo de dato de una etiqueta por su nombre sin prefijo, o null si no es delicada.</summary>
        internal static PrivacyKind? ClassifyTag(string name)
        {
            if (KnownTags.TryGetValue(name, out var kind)) return kind;

            // Propiedades XMP «exif:GPS…»: altitud, hora, rumbo...
            return name.StartsWith("GPS", StringComparison.Ordinal) && name.Length > 3 && char.IsLetter(name[3]) ? PrivacyKind.Location : null;
        }

        /// <summary>
        /// Riesgo global de un archivo, o null si su formato no permite saberlo. Consulta el disco.
        /// </summary>
        public static PrivacyRisk? Assess(string path, System.Threading.CancellationToken cancellationToken = default)
        {
            var entries = MetadataService.Read(path, cancellationToken);
            return IsAssessed(entries) ? OverallRisk(Analyze(entries)) : null;
        }

        /// <summary>False si el formato no permite leer metadatos: no hallar nada no significa que esté limpio.</summary>
        public static bool IsAssessed(IEnumerable<MetadataEntry> entries) =>
            entries.Any(entry => entry.Category == CoreStrings.CategoryPrivacy);

        /// <summary>«dc:creator[1]» pasa a «creator»; los calificadores como el idioma se descartan.</summary>
        private static string Normalize(string name)
        {
            int colon = name.IndexOf(':');
            if (colon < 0) return name;
            if (name.Contains("/xml:lang", StringComparison.Ordinal)) return string.Empty;

            string property = name[(name.LastIndexOf(':') + 1)..];
            int index = property.IndexOf('[');
            return index < 0 ? property : property[..index];
        }

        private static string Shorten(string value) =>
            value.Length <= MaxValueLength ? value : value[..MaxValueLength] + "…";

        private static Dictionary<string, PrivacyKind> BuildKnownTags()
        {
            var tags = new Dictionary<string, PrivacyKind>(StringComparer.OrdinalIgnoreCase);

            void Add(PrivacyKind kind, params string[] names)
            {
                foreach (string name in names) tags[name] = kind;
            }

            Add(PrivacyKind.Location,
                "GPS Latitude", "GPS Longitude", "GPS Location", "GPS Track", "Latitude", "Longitude",
                "GPSLatitude", "GPSLongitude", "City", "Sub-location", "Province/State",
                "Country/Primary Location Name", "Location", "State", "Country",
                "CountryCode", "LocationCreated", "LocationShown");

            Add(PrivacyKind.Person,
                "Artist", "Album Artist", "Composer", "Windows XP Author", "Camera Owner Name", "Copyright", "Author",
                "By-line", "Contact", "Credit", "Copyright Notice", "Caption Writer/Editor",
                "creator", "rights", "OwnerName", "CaptionWriter",
                "CreatorContactInfo", "AuthorsPosition", "Source", "Headline Writer");

            Add(PrivacyKind.SerialNumber,
                "Body Serial Number", "Lens Serial Number", "Serial Number", "Camera Serial Number",
                "Internal Serial Number", "SerialNumber", "LensSerialNumber", "BodySerialNumber");

            Add(PrivacyKind.Comment,
                "User Comment", "Image Description", "Windows XP Comment", "Windows XP Title", "Windows XP Subject",
                "Windows XP Keywords", "JPEG Comment", "Comment", "Textual Data", "Caption/Abstract", "Keywords",
                "description", "subject", "UserComment", "title", "Headline", "Special Instructions", "Object Name");

            Add(PrivacyKind.Device, "Make", "Model", "Lens Model", "Lens Make");
            Add(PrivacyKind.Software, "Software", "Android Version", "CreatorTool", "softwareAgent");
            Add(PrivacyKind.Date, "Date/Time", "Date/Time Original", "Date/Time Digitized", "CreateDate", "ModifyDate", "DateCreated",
                "MetadataDate", "DateTimeOriginal", "DateTimeDigitized", "Date Created", "Time Created", "when");

            return tags;
        }
    }
}
