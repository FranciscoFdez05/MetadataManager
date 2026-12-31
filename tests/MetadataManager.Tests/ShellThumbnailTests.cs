using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

/// <summary>
/// Orientación de las miniaturas del shell. Las filas de un HBITMAP pueden venir en los dos
/// órdenes con la misma cabecera: ambas variantes deben verse derechas.
/// </summary>
public class ShellThumbnailTests
{
    [Theory]
    [InlineData("foto.png")]
    [InlineData("foto.jpg")]
    [InlineData("foto.bmp")]
    public void Content_thumbnails_are_not_upside_down(string name)
    {
        using var workspace = new TempWorkspace();
        string path = CreateRedOverBlue(workspace, name);

        using var thumbnail = ShellThumbnail.TryGetThumbnail(path, 96);

        Assert.NotNull(thumbnail);
        AssertRedOverBlue(thumbnail!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Both_row_orders_are_read_upright(bool topDown)
    {
        const int size = 8;
        var header = new BitmapInfoHeader
        {
            Size = Marshal.SizeOf<BitmapInfoHeader>(),
            Width = size,
            Height = topDown ? -size : size,
            Planes = 1,
            BitCount = 32
        };

        IntPtr handle = CreateDIBSection(IntPtr.Zero, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
        Assert.NotEqual(IntPtr.Zero, handle);

        try
        {
            for (int row = 0; row < size; row++)
            {
                bool upperHalf = topDown ? row < size / 2 : row >= size / 2;
                int color = (upperHalf ? Color.Red : Color.Blue).ToArgb();
                for (int column = 0; column < size; column++) Marshal.WriteInt32(bits, ((row * size) + column) * 4, color);
            }

            using var bitmap = ShellThumbnail.FromHandle(handle);
            AssertRedOverBlue(bitmap);
        }
        finally
        {
            DeleteObject(handle);
        }
    }

    /// <summary>El mismo blanco al 25 % debe leerse igual venga o no multiplicado por el alfa.</summary>
    [Theory]
    [InlineData(0x40FFFFFF)]
    [InlineData(0x40404040)]
    public void Translucent_pixels_keep_their_color(int pixel)
    {
        const int size = 8;
        var header = new BitmapInfoHeader
        {
            Size = Marshal.SizeOf<BitmapInfoHeader>(),
            Width = size,
            Height = -size,
            Planes = 1,
            BitCount = 32
        };

        IntPtr handle = CreateDIBSection(IntPtr.Zero, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
        Assert.NotEqual(IntPtr.Zero, handle);

        try
        {
            for (int index = 0; index < size * size; index++) Marshal.WriteInt32(bits, index * 4, pixel);

            using var bitmap = ShellThumbnail.FromHandle(handle);
            using var canvas = new Bitmap(size, size);
            using (var graphics = Graphics.FromImage(canvas))
            {
                graphics.Clear(Color.Black);
                graphics.DrawImage(bitmap, 0, 0, size, size);
            }

            // Sobre negro queda un gris oscuro, no un punto blanco.
            Assert.InRange((int)canvas.GetPixel(4, 4).R, 0x3C, 0x44);
        }
        finally
        {
            DeleteObject(handle);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Every_exif_orientation_is_shown_upright(int orientation)
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("foto.jpg");

        // Imagen derecha: rojo arriba a la izquierda. Se guarda deshaciendo el giro que indica el EXIF.
        using (var bitmap = new Bitmap(64, 32))
        {
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Blue);
                graphics.FillRectangle(Brushes.Red, 0, 0, 32, 16);
            }

            bitmap.RotateFlip(orientation switch
            {
                6 => RotateFlipType.Rotate270FlipNone,
                8 => RotateFlipType.Rotate90FlipNone,
                _ => MetadataCleaner.GetRotation(orientation)   // las demás son su propia inversa
            });
            bitmap.Save(path, ImageFormat.Jpeg);
        }

        byte[] data = File.ReadAllBytes(path);
        File.WriteAllBytes(path, data.Take(2)
            .Concat(LosslessImageStripper.BuildOrientationSegment(orientation))
            .Concat(data.Skip(2)).ToArray());

        using var preview = PreviewService.Create(path, 480, allowExecutable: false, CancellationToken.None);
        var image = Assert.IsType<Bitmap>(preview.Image);

        Assert.Equal(new Size(64, 32), image.Size);
        AssertRed(image.GetPixel(8, 4));
        AssertBlue(image.GetPixel(56, 4));
        AssertBlue(image.GetPixel(8, 28));
        AssertBlue(image.GetPixel(56, 28));
    }

    private static string CreateRedOverBlue(TempWorkspace workspace, string name)
    {
        string path = workspace.Combine(name);
        using var bitmap = new Bitmap(200, 200);

        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Red);
            graphics.FillRectangle(Brushes.Blue, 0, 100, 200, 100);
        }

        bitmap.Save(path, Path.GetExtension(name) switch
        {
            ".jpg" => ImageFormat.Jpeg,
            ".bmp" => ImageFormat.Bmp,
            _ => ImageFormat.Png
        });

        return path;
    }

    private static void AssertRedOverBlue(Bitmap bitmap)
    {
        AssertRed(bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 4));
        AssertBlue(bitmap.GetPixel(bitmap.Width / 2, bitmap.Height * 3 / 4));
    }

    private static void AssertRed(Color color) => Assert.True(color.R > 200 && color.B < 60, color.ToString());

    private static void AssertBlue(Color color) => Assert.True(color.B > 200 && color.R < 60, color.ToString());

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(
        IntPtr context, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ColorsUsed;
        public int ColorsImportant;
    }
}
