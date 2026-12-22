using System;
using System.Collections.Generic;
using System.Linq;
using MetadataManager.Models;
using MetadataManager.Resources;

namespace MetadataManager.Services
{
    /// <summary>Diferencia en una propiedad. <paramref name="Before"/> o <paramref name="After"/> es null si no existía.</summary>
    public sealed record MetadataChange(string Name, string? Before, string? After);

    /// <summary>Compara los metadatos de un archivo antes y después de modificarlo.</summary>
    public static class MetadataComparer
    {
        public static IReadOnlyList<MetadataChange> Compare(IEnumerable<MetadataEntry> before, IEnumerable<MetadataEntry> after)
        {
            var old = ToDictionary(before);
            var current = ToDictionary(after);

            return old
                .Where(item => !current.TryGetValue(item.Key, out string? value) || value != item.Value)
                .Select(item => new MetadataChange(item.Key, item.Value, current.GetValueOrDefault(item.Key)))
                .Concat(current.Where(item => !old.ContainsKey(item.Key)).Select(item => new MetadataChange(item.Key, null, item.Value)))
                .ToList();
        }

        /// <summary>Se omiten los datos del sistema de archivos y las categorías que solo resumen a otras.</summary>
        private static Dictionary<string, string> ToDictionary(IEnumerable<MetadataEntry> entries)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var entry in entries)
            {
                if (entry.Category == CoreStrings.CategoryFile || entry.Category == CoreStrings.CategoryPrivacy ||
                    entry.Category == CoreStrings.CategorySummary || entry.Category == CoreStrings.CategoryQuickEdit)
                {
                    continue;
                }

                result.TryAdd(entry.DisplayName, entry.Value);
            }

            return result;
        }
    }
}
