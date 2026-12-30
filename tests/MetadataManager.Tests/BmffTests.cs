using System.Buffers.Binary;
using System.Text;
using MetadataManager.Models;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

/// <summary>MP4, MOV y HEIC mínimos fabricados aquí: cada prueba controla qué hay en cada byte.</summary>
public class BmffTests
{
    private const string Secret = "SECRETO";
    private static readonly CleanOptions Options = new() { UseExifTool = false };

    [Fact]
    public async Task A_video_loses_its_tags_and_keeps_every_frame_in_place()
    {
        using var workspace = new TempWorkspace();
        byte[] original = Movie(UserData());
        string path = Write(workspace, "a.mp4", original);

        var result = await MetadataCleaner.CleanAsync(path, Options);
        byte[] clean = File.ReadAllBytes(path);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.Equal(original.Length, clean.Length);
        Assert.DoesNotContain(Secret, Encoding.Latin1.GetString(clean));
        Assert.DoesNotContain("+40.4168", Encoding.Latin1.GetString(clean));

        int frames = IndexOf(original, "FOTOGRAMAS");
        Assert.Equal(frames, IndexOf(clean, "FOTOGRAMAS"));
        Assert.Contains(result.Changes, change => change.Before == "+40.4168-003.7038/" && change.After is null);
    }

    [Fact]
    public void Video_tags_are_read_and_raise_the_risk()
    {
        using var workspace = new TempWorkspace();
        string path = Write(workspace, "a.mov", Movie(UserData()));

        var entries = MetadataService.Read(path);

        Assert.Equal("40.4168, -3.7038", entries.Single(entry => entry.Key == MetadataKeys.Coordinates).Value);
        Assert.Contains(entries, entry => entry.Name == "Title" && entry.Value == Secret);
        Assert.Equal(PrivacyRisk.High, PrivacyAnalyzer.Assess(path));
    }

    [Fact]
    public async Task A_gps_track_is_removed_with_its_samples()
    {
        using var workspace = new TempWorkspace();
        string path = Write(workspace, "gopro.mp4", Movie(Array.Empty<byte>(), dataTrack: "meta"));
        Assert.Contains(MetadataService.Read(path), entry => entry.Name == "GPS Track");
        Assert.Contains("RECORRIDO", TempWorkspace.ReadRaw(path));

        var result = await MetadataCleaner.CleanAsync(path, Options);
        string clean = TempWorkspace.ReadRaw(path);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.DoesNotContain("RECORRIDO", clean);
        Assert.Contains("FOTOGRAMAS", clean);
        Assert.DoesNotContain(MetadataService.Read(path), entry => entry.Name == "GPS Track");
    }

    [Fact]
    public async Task A_text_track_is_kept_and_reported()
    {
        using var workspace = new TempWorkspace();
        string path = Write(workspace, "dron.mp4", Movie(Array.Empty<byte>(), dataTrack: "text"));

        var result = await MetadataCleaner.CleanAsync(path, Options);

        Assert.Equal(CleanScope.Partial, result.Scope);
        Assert.Contains("RECORRIDO", TempWorkspace.ReadRaw(path));
    }

    [Fact]
    public async Task Samples_outside_the_media_block_leave_the_file_untouched()
    {
        using var workspace = new TempWorkspace();
        byte[] original = Movie(UserData(), dataTrack: "meta", sampleOffset: 4);
        string path = Write(workspace, "raro.mp4", original);

        var result = await MetadataCleaner.CleanAsync(path, Options);

        Assert.Equal(CleanScope.TimestampsOnly, result.Scope);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void No_truncated_or_corrupt_file_escapes_as_an_unexpected_error()
    {
        using var workspace = new TempWorkspace();
        var random = new Random(7);

        foreach (byte[] original in new[] { Movie(UserData(), dataTrack: "meta"), Heic() })
        {
            for (int i = 0; i < 300; i++)
            {
                byte[] damaged = i % 2 == 0 ? original[..random.Next(12, original.Length)] : (byte[])original.Clone();
                for (int change = 0; change < i % 5; change++) damaged[random.Next(12, damaged.Length)] = (byte)random.Next(256);
                string path = Write(workspace, "roto.mp4", damaged);

                MediaMetadataReader.Read(path);
                var error = Record.Exception(() => BmffCleaner.Clean(path, Options.StandardDate));

                if (error is null)
                {
                    Assert.Equal(damaged.Length, new FileInfo(path).Length);
                    continue;
                }

                Assert.True(error is InvalidDataException or EndOfStreamException or OverflowException or ArgumentException, error.ToString());
                Assert.Equal(damaged, File.ReadAllBytes(path));
            }
        }
    }

    [Fact]
    public async Task A_heic_keeps_its_image_and_gets_an_empty_exif()
    {
        using var workspace = new TempWorkspace();
        byte[] original = Heic();
        string path = Write(workspace, "a.heic", original);

        var result = await MetadataCleaner.CleanAsync(path, Options);
        byte[] clean = File.ReadAllBytes(path);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.Equal(original.Length, clean.Length);
        Assert.DoesNotContain(Secret, Encoding.Latin1.GetString(clean));
        Assert.Equal(IndexOf(original, "PIXELES"), IndexOf(clean, "PIXELES"));
        Assert.Contains("<x:xmpmeta", Encoding.Latin1.GetString(clean));
    }

    [Fact]
    public async Task A_heic_whose_exif_overlaps_the_image_is_not_touched()
    {
        using var workspace = new TempWorkspace();
        byte[] original = Heic(overlap: true);
        string path = Write(workspace, "a.heic", original);

        Assert.Equal(CleanScope.TimestampsOnly, (await MetadataCleaner.CleanAsync(path, Options)).Scope);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task A_canon_raw_is_never_treated_as_a_video()
    {
        using var workspace = new TempWorkspace();
        byte[] original = Concat(Box("ftyp", Ascii("crx "), UInt32(0)), Box("moov", Box("uuid", new byte[16], Ascii(Secret))));
        string path = Write(workspace, "a.cr3", original);

        await MetadataCleaner.CleanAsync(path, Options);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.False(BmffCleaner.CanClean(Write(workspace, "a.heic", original)));
    }

    [Theory]
    [InlineData("+40.4168-003.7038/", "40.4168, -3.7038")]
    [InlineData("-33.86+151.21+010/", "-33.86, 151.21")]
    [InlineData("+00.0000+000.0000/", null)]
    [InlineData("+4025.01-00342.2/", null)]
    [InlineData("Madrid", null)]
    public void Iso_locations_are_shown_as_coordinates(string text, string? expected) =>
        Assert.Equal(expected, MediaMetadataReader.ParseCoordinates(text));

    #region Fabricación de archivos

    private static byte[] UserData() => Box("udta",
        QuickTimeText("©nam", Secret), QuickTimeText("©xyz", "+40.4168-003.7038/"));

    private static byte[] QuickTimeText(string type, string text) =>
        Box(type, UInt16(text.Length), UInt16(0), Encoding.UTF8.GetBytes(text));

    private static byte[] Movie(byte[] userData, string? dataTrack = null, int? sampleOffset = null)
    {
        byte[] start = Box("ftyp", Ascii("isom"), UInt32(0));
        byte[] video = Ascii("FOTOGRAMAS");
        byte[] telemetry = Ascii("RECORRIDO1RECORRIDO2RECORRIDO3");
        int media = start.Length + 8;
        byte[] data = Box("mdat", video, telemetry, video);

        var parts = new List<byte[]> { Box("mvhd", UInt32(0), UInt32(1), UInt32(2), new byte[88]), Track(1, "vide", "avc1", media, 1, new[] { 10 }) };
        if (dataTrack is not null) parts.Add(Track(2, dataTrack, dataTrack == "meta" ? "gpmd" : "tx3g", sampleOffset ?? media + 10, 1, new[] { 10, 10, 10 }));
        parts.Add(userData);
        return Concat(start, data, Box("moov", parts.ToArray()));
    }

    private static byte[] Track(int id, string handler, string format, int offset, int runs, int[] sizes) => Box("trak",
        Box("tkhd", UInt32(0), UInt32(1), UInt32(2), UInt32(id), new byte[68]),
        Box("mdia",
            Box("mdhd", UInt32(0), UInt32(1), UInt32(2), new byte[12]),
            Box("hdlr", new byte[8], Ascii(handler), new byte[12], Ascii(Secret), new byte[1]),
            Box("minf",
                Box("dinf", Box("dref", UInt32(0), UInt32(1), Box("url ", UInt32(1)))),
                Box("stbl",
                    Box("stsd", UInt32(0), UInt32(1), Box(format, new byte[8])),
                    // Las dos primeras muestras en un bloque y la tercera en otro.
                    sizes.Length == 1
                        ? Box("stsc", UInt32(0), UInt32(runs), UInt32(1), UInt32(1), UInt32(1))
                        : Box("stsc", UInt32(0), UInt32(2), UInt32(1), UInt32(2), UInt32(1), UInt32(2), UInt32(1), UInt32(1)),
                    Box("stsz", UInt32(0), UInt32(0), UInt32(sizes.Length), Concat(sizes.Select(UInt32).ToArray())),
                    sizes.Length == 1
                        ? Box("stco", UInt32(0), UInt32(1), UInt32(offset))
                        : Box("stco", UInt32(0), UInt32(2), UInt32(offset), UInt32(offset + sizes[0] + sizes[1]))))));

    private static byte[] Heic(bool overlap = false)
    {
        byte[] start = Box("ftyp", Ascii("heic"), UInt32(0));
        byte[] exif = Ascii("\0\0\0\0" + Secret + new string('x', 30));
        byte[] xmp = Ascii("<x:xmpmeta>" + Secret + new string(' ', 60) + "</x:xmpmeta>");
        byte[] pixels = Ascii("PIXELES");
        int media = start.Length + 8;

        byte[] Entry(int id, string type, byte[] extra) => Box("infe", UInt32(0x02000000), UInt16(id), UInt16(0), Ascii(type), new byte[1], extra);
        byte[] Location(int id, int offset, int length) => Concat(UInt16(id), UInt16(0), UInt16(1), UInt32(offset), UInt32(length));

        return Concat(start, Box("mdat", pixels, exif, xmp), Box("meta", UInt32(0),
            Box("hdlr", new byte[8], Ascii("pict"), new byte[13]),
            Box("iinf", UInt32(0), UInt16(3),
                Entry(1, "hvc1", Array.Empty<byte>()),
                Entry(2, "Exif", Array.Empty<byte>()),
                Entry(3, "mime", Ascii("application/rdf+xml\0"))),
            Box("iloc", UInt32(0), UInt16(0x4400), UInt16(3),
                Location(1, media, pixels.Length + (overlap ? 5 : 0)),
                Location(2, media + pixels.Length, exif.Length),
                Location(3, media + pixels.Length + exif.Length, xmp.Length)),
            Box("iprp", Box("ipco", Box("udes", UInt32(0), Ascii(Secret + "\0"))))));
    }

    private static byte[] Box(string type, params byte[][] content)
    {
        byte[] body = Concat(content);
        return Concat(UInt32(body.Length + 8), Encoding.Latin1.GetBytes(type), body);
    }

    private static byte[] Concat(params byte[][] parts) => parts.SelectMany(part => part).ToArray();

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    private static byte[] UInt32(int value)
    {
        byte[] bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    private static byte[] UInt16(int value) => UInt32(value)[2..];

    private static int IndexOf(byte[] data, string text) => Encoding.Latin1.GetString(data).IndexOf(text, StringComparison.Ordinal);

    private static string Write(TempWorkspace workspace, string name, byte[] content)
    {
        string path = workspace.Combine(name);
        if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
        File.WriteAllBytes(path, content);
        return path;
    }

    #endregion
}
