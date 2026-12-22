using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace MetadataManager.Tests;

internal static class TestSetup
{
    /// <summary>
    /// System.Drawing carga su lista de códecs sin protegerla: si varios hilos guardan su primera
    /// imagen a la vez, alguno falla con «encoder null». Se carga antes de lanzar las pruebas.
    /// </summary>
    [ModuleInitializer]
    internal static void LoadImageCodecs()
    {
        using var bitmap = new Bitmap(1, 1);
        bitmap.Save(new MemoryStream(), ImageFormat.Png);
    }
}
