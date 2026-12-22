using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;
using Encoder = System.Drawing.Imaging.Encoder;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

/// <summary>La limpieza no puede perder contenido ni dejar metadatos escondidos.</summary>
public class CleaningSafetyTests
{
    private static CleanOptions NoExifTool => new() { UseExifTool = false };

    [Fact]
    public async Task Animated_gifs_keep_every_frame_and_lose_comments()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateImage("animacion.gif", ImageFormat.Gif, Color.Green);
        byte[] gif = File.ReadAllBytes(path);

        int bodyStart = 13 + ((gif[10] & 0x80) != 0 ? 3 << ((gif[10] & 7) + 1) : 0);
        byte[] frame = gif[bodyStart..^1];
        byte[] loop = Encoding.ASCII.GetBytes("\x21\xFF\x0BNETSCAPE2.0\x03\x01\0\0\0".Replace("\xFF", "?"));
        loop[1] = 0xFF;
        byte[] comment = new byte[] { 0x21, 0xFE, 7 }.Concat(Encoding.ASCII.GetBytes("SECRETO")).Append((byte)0).ToArray();

        File.WriteAllBytes(path, gif[..bodyStart].Concat(loop).Concat(comment).Concat(frame).Concat(frame).Append((byte)0x3B).ToArray());
        Assert.Equal(2, CountFrames(path));

        var result = await MetadataCleaner.CleanAsync(path, NoExifTool);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.Equal(2, CountFrames(path));
        Assert.Contains("NETSCAPE2.0", TempWorkspace.ReadRaw(path));
        Assert.DoesNotContain("SECRETO", TempWorkspace.ReadRaw(path));
    }

    [Fact]
    public async Task Multipage_tiffs_are_not_reduced_to_their_first_page()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("escaneo.tif");
        var encoder = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Tiff.Guid);

        using (var first = new Bitmap(20, 20))
        using (var second = new Bitmap(20, 20))
        using (var parameters = new EncoderParameters(1))
        {
            parameters.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
            first.Save(path, encoder, parameters);
            parameters.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.FrameDimensionPage);
            first.SaveAdd(second, parameters);
            parameters.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.Flush);
            first.SaveAdd(parameters);
        }

        byte[] original = File.ReadAllBytes(path);
        var result = await MetadataCleaner.CleanAsync(path, NoExifTool);

        Assert.Equal(CleanScope.TimestampsOnly, result.Scope);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void Data_after_the_end_of_a_jpeg_is_dropped()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithMetadata("movimiento.jpg", "X");
        byte[] source = File.ReadAllBytes(path).Concat(Encoding.ASCII.GetBytes("ftypmp42 GPS-SECRETO")).ToArray();

        byte[] clean = LosslessImageStripper.Strip(source)!;

        Assert.DoesNotContain("GPS-SECRETO", Encoding.Latin1.GetString(clean));
        Assert.Equal(new byte[] { 0xFF, 0xD9 }, clean[^2..]);

        using var image = Image.FromStream(new MemoryStream(clean));
        Assert.Equal(40, image.Width);
    }

    [Fact]
    public void The_adobe_colour_marker_is_kept_and_replaces_jfif()
    {
        using var workspace = new TempWorkspace();
        byte[] jpeg = File.ReadAllBytes(workspace.CreateJpegWithMetadata("rgb.jpg", "SECRETO"));
        byte[] adobe = new byte[] { 0xFF, 0xEE, 0, 14 }.Concat(Encoding.ASCII.GetBytes("Adobe")).Concat(new byte[] { 0, 100, 0, 0, 0, 0, 0 }).ToArray();

        string clean = Encoding.Latin1.GetString(LosslessImageStripper.Strip(jpeg.Take(2).Concat(adobe).Concat(jpeg.Skip(2)).ToArray())!);

        Assert.Contains("Adobe", clean);
        Assert.DoesNotContain("JFIF", clean);
        Assert.DoesNotContain("SECRETO", clean);
    }

    [Fact]
    public void Png_orientation_is_written_as_a_valid_chunk()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreatePngWithText("captura.png", "SECRETO");

        byte[] clean = LosslessImageStripper.Strip(File.ReadAllBytes(path), orientation: 6)!;

        Assert.Equal(6, MetadataCleaner.ReadOrientation(new MemoryStream(clean)));
        using var image = Image.FromStream(new MemoryStream(clean));
        Assert.Equal(24, image.Width);
    }

    [Theory]
    [InlineData(1, 0x10)]
    [InlineData(6, 0x18)]
    public void Webp_loses_exif_and_xmp_but_keeps_the_image(int orientation, byte expectedFlags)
    {
        byte[] body = Encoding.ASCII.GetBytes("WEBP")
            .Concat(Chunk("VP8X", new byte[] { 0x1C, 0, 0, 0, 0, 0, 0, 0, 0, 0 }))   // alfa + EXIF + XMP
            .Concat(Chunk("VP8L", new byte[] { 0x2F, 1, 2, 3, 4 }))
            .Concat(Chunk("EXIF", Encoding.ASCII.GetBytes("SECRETO-EXIF")))
            .Concat(Chunk("XMP ", Encoding.ASCII.GetBytes("SECRETO-XMP")))
            .ToArray();
        byte[] source = Chunk("RIFF", body);

        byte[] clean = LosslessImageStripper.Strip(source, orientation)!;
        string text = Encoding.Latin1.GetString(clean);

        Assert.DoesNotContain("SECRETO", text);
        Assert.Contains("VP8L", text);
        Assert.Equal(expectedFlags, clean[20]);
        Assert.Equal(clean.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(clean.AsSpan(4)));
        Assert.Equal(orientation > 1, text.Contains("EXIF"));
    }

    [Fact]
    public async Task Office_documents_accept_dates_that_zip_cannot_store()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateOfficeDocument("informe.docx", "Autor", "Empresa");

        var result = await MetadataCleaner.CleanAsync(path,
            new CleanOptions { UseExifTool = false, StandardDate = new DateTime(1970, 1, 1) });

        Assert.Equal(CleanScope.Complete, result.Scope);
    }

    [Fact]
    public async Task Names_left_in_comments_are_reported_after_cleaning()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateOfficeDocument("revisado.docx", "Autor", "Empresa");

        using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
        using (var writer = new StreamWriter(archive.CreateEntry("word/comments.xml").Open()))
        {
            writer.Write("<w:comments xmlns:w=\"urn:w\"><w:comment w:author=\"Marta Revisora\"/></w:comments>");
        }

        Assert.Contains(MetadataService.Read(path), entry => entry.Value == "Marta Revisora");

        var result = await MetadataCleaner.CleanAsync(path, NoExifTool);

        Assert.Equal(CleanScope.Partial, result.Scope);
        Assert.Contains("personas", result.Message);
    }

    [Fact]
    public void A_failed_replacement_restores_the_original()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("original.txt", "contenido");

        Assert.ThrowsAny<IOException>(() => SafeFileWriter.SwapByRenaming(workspace.Combine("no-existe.tmp"), path));

        Assert.Equal("contenido", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(workspace.Root));
    }

    private static int CountFrames(string path)
    {
        using var image = Image.FromFile(path);
        return image.GetFrameCount(new FrameDimension(image.FrameDimensionsList[0]));
    }

    private static byte[] Chunk(string type, byte[] content)
    {
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, content.Length);
        var chunk = Encoding.ASCII.GetBytes(type).Concat(length).Concat(content);
        return (content.Length % 2 == 1 ? chunk.Append((byte)0) : chunk).ToArray();
    }
}
