using System;
using System.Collections.Generic;
using System.Linq;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Limpieza selectiva guardada con un nombre para repetirla sin volver a elegir los datos.</summary>
    public sealed record CleanProfile(string Name, IReadOnlySet<PrivacyKind> Kinds)
    {
        public const int MaxNameLength = 40;

        /// <summary>Perfiles de partida, con el nombre en el idioma activo.</summary>
        public static IReadOnlyList<CleanProfile> Defaults => new[]
        {
            new CleanProfile(CoreStrings.ProfileLocation, new HashSet<PrivacyKind> { PrivacyKind.Location }),
            new CleanProfile(CoreStrings.ProfileSharing, new HashSet<PrivacyKind>
            {
                PrivacyKind.Location, PrivacyKind.Person, PrivacyKind.SerialNumber, PrivacyKind.Comment, PrivacyKind.Device
            })
        };

        /// <summary>
        /// El nombre viaja en la orden del menú del Explorador: las comillas, la barra invertida y
        /// el tanto por ciento tienen allí un significado propio.
        /// </summary>
        public static bool IsValidName(string? name) =>
            !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength && name == name.Trim() &&
            !name.StartsWith('-') && !name.Any(c => char.IsControl(c) || c is '"' or '\\' or '%');

        public static CleanProfile? Find(IEnumerable<CleanProfile> profiles, string name) =>
            profiles.FirstOrDefault(profile => string.Equals(profile.Name, name, StringComparison.CurrentCultureIgnoreCase));

        /// <summary>Formato del .ini: «Location,Person|Nombre».</summary>
        internal string Serialize() => string.Join(",", Kinds.Order()) + "|" + Name;

        internal static CleanProfile? Parse(string text)
        {
            int separator = text.IndexOf('|');
            if (separator < 0) return null;

            string name = text[(separator + 1)..].Trim();
            var kinds = new HashSet<PrivacyKind>();

            foreach (string part in text[..separator].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                // Un tipo desconocido invalida el perfil: ignorarlo dejaría datos sin borrar sin avisar.
                if (!Enum.TryParse(part, ignoreCase: true, out PrivacyKind kind) || !Enum.IsDefined(kind)) return null;
                kinds.Add(kind);
            }

            return kinds.Count > 0 && IsValidName(name) ? new CleanProfile(name, kinds) : null;
        }
    }
}
