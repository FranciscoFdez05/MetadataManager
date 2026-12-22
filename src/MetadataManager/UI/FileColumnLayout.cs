using System;

namespace MetadataManager.UI
{
    /// <summary>
    /// Reparto de anchos de las columnas de la lista de archivos (nombre, tipo, tamaño y riesgo).
    /// Los anchos no se ajustan a mano: mientras quepan los mínimos, la suma de las columnas
    /// es exactamente el ancho visible, de modo que no aparece barra horizontal y ninguna
    /// columna puede quedarse fuera de la vista.
    /// </summary>
    public static class FileColumnLayout
    {
        public const int MinName = 90;
        public const int MinType = 64;
        public const int MinSize = 56;
        public const int MinRisk = 68;

        /// <summary>Ancho por debajo del cual ni siquiera caben las columnas en su mínimo.</summary>
        public const int Minimum = MinName + MinType + MinSize + MinRisk;

        private const int MaxType = 160;
        private const int MaxSize = 110;
        private const int MaxRisk = 90;

        /// <summary>Anchos por defecto para un ancho visible dado, como {nombre, tipo, tamaño, riesgo}.</summary>
        public static int[] Distribute(int available)
        {
            if (available < Minimum) return new[] { MinName, MinType, MinSize, MinRisk };

            int size = Math.Clamp(available / 6, MinSize, MaxSize);
            int type = Math.Clamp(available / 5, MinType, MaxType);
            int risk = Math.Clamp(available / 6, MinRisk, MaxRisk);
            int name = available - type - size - risk;

            if (name < MinName)
            {
                // El nombre manda: las columnas auxiliares ceden lo que haga falta, hasta su mínimo.
                int excess = MinName - name;
                int fromType = Math.Min(excess, type - MinType);

                type -= fromType;
                excess -= fromType;

                int fromSize = Math.Min(excess, size - MinSize);
                size -= fromSize;
                risk -= Math.Min(excess - fromSize, risk - MinRisk);
                name = available - type - size - risk;
            }

            return new[] { name, type, size, risk };
        }
    }
}
