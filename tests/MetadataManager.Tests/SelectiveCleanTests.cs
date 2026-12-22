using System.Buffers.Binary;
using System.Text;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

/// <summary>La limpieza selectiva quita lo pedido, incluidos sus bytes, y conserva lo demás.</summary>
public class SelectiveCleanTests
{
    private static CleanOptions Only(params PrivacyKind[] kinds) => new() { UseExifTool = false, Kinds = kinds.ToHashSet() };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Location_is_removed_and_everything_else_survives(bool littleEndian)
    {
        using var workspace = new TempWorkspace();
        string path = CreateJpeg(workspace, littleEndian);
        var written = File.GetLastWriteTimeUtc(path);
        Assert.Equal(PrivacyRisk.High, PrivacyAnalyzer.Assess(path));
        Assert.Contains(MetadataService.Read(path), entry => entry.Name == "dc:creator[1]" && entry.Value == "Ana XMP");

        var result = await MetadataCleaner.CleanAsync(path, Only(PrivacyKind.Location));

        Assert.Equal(CleanScope.Complete, result.Scope);
        var entries = MetadataService.Read(path);
        Assert.DoesNotContain(PrivacyAnalyzer.Analyze(entries), finding => finding.Kind == PrivacyKind.Location);
        Assert.Contains(entries, entry => entry.Name == "Artist" && entry.Value == "Ana Autora");
        Assert.Contains(entries, entry => entry.Name == "Model" && entry.Value == "Camara-X100");
        Assert.Contains(entries, entry => entry.Name == "Date/Time Original" && entry.Value == "2024:05:06 07:08:09");
        Assert.Contains(entries, entry => entry.Name == "dc:creator[1]" && entry.Value == "Ana XMP");
        Assert.Contains(entries, entry => entry.Name == "By-line" && entry.Value == "Ana IPTC");

        string raw = TempWorkspace.ReadRaw(path);
        Assert.DoesNotContain("Sevilla", raw);
        Assert.DoesNotContain("GPS-MARCA", raw);

        // Las fechas del archivo solo cambian si se pidió quitar las fechas.
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
        using var image = System.Drawing.Image.FromFile(path);
        Assert.Equal(60, image.Width);
    }

    [Fact]
    public async Task People_are_removed_from_exif_xmp_and_iptc_but_location_stays()
    {
        using var workspace = new TempWorkspace();
        string path = CreateJpeg(workspace, littleEndian: true);

        var result = await MetadataCleaner.CleanAsync(path, Only(PrivacyKind.Person));

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.DoesNotContain("Ana", TempWorkspace.ReadRaw(path));
        Assert.Contains("Sevilla", TempWorkspace.ReadRaw(path));
        Assert.Equal(PrivacyRisk.High, PrivacyAnalyzer.Assess(path));
        Assert.Contains(result.Changes, change => change.Name.EndsWith("Artist") && change.Before == "Ana Autora" && change.After is null);
        Assert.DoesNotContain(result.Changes, change => change.Name.EndsWith("Model"));
    }

    [Fact]
    public async Task Every_kind_at_once_leaves_no_sensitive_data()
    {
        using var workspace = new TempWorkspace();
        string path = CreateJpeg(workspace, littleEndian: true);

        var result = await MetadataCleaner.CleanAsync(path, Only(Enum.GetValues<PrivacyKind>()));

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.Equal(PrivacyRisk.None, PrivacyAnalyzer.Assess(path));
    }

    [Fact]
    public void Damaged_exif_is_dropped_instead_of_trusted()
    {
        foreach (int cut in new[] { 7, 12, 20, 40, 90 })
        {
            byte[] exif = BuildExif(littleEndian: true)[..(6 + cut)];
            var random = new Random(cut);

            for (int attempt = 0; attempt < 500; attempt++)
            {
                byte[] damaged = (byte[])exif.Clone();
                for (int i = 0; i < 4; i++) damaged[random.Next(6, damaged.Length)] = (byte)random.Next(256);
                SelectiveJpegCleaner.CleanExif(damaged, new HashSet<PrivacyKind> { PrivacyKind.Location, PrivacyKind.Person });
            }
        }
    }

    [Fact]
    public async Task Office_author_can_go_while_the_title_and_dates_stay()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateOfficeDocument("informe.docx", "Ana Autora", "ACME");

        var result = await MetadataCleaner.CleanAsync(path, Only(PrivacyKind.Person));
        var entries = MetadataService.Read(path);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.DoesNotContain(entries, entry => entry.Value is "Ana Autora" or "ACME" or "Otro Usuario");
        Assert.Contains(entries, entry => entry.Name == "Secreto" && entry.Value == "valor");
        Assert.Contains(entries, entry => entry.Name == "Creado" && entry.Value.StartsWith("2024-05-05"));
    }

    [Fact]
    public async Task Pdf_author_can_go_while_the_title_stays()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("documento.pdf");

        using (var document = new PdfSharp.Pdf.PdfDocument())
        {
            document.AddPage();
            document.Info.Author = "Ana Autora";
            document.Info.Title = "Informe";
            document.Save(path);
        }

        var result = await MetadataCleaner.CleanAsync(path, Only(PrivacyKind.Person));
        var entries = MetadataService.Read(path);

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.DoesNotContain(entries, entry => entry.Value == "Ana Autora");
        Assert.Contains(entries, entry => entry.Name == "Título" && entry.Value == "Informe");
    }

    [Fact]
    public async Task An_unsupported_format_is_left_alone_without_a_stray_backup()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreatePngWithText("captura.png", "SECRETO");
        byte[] original = File.ReadAllBytes(path);
        var written = File.GetLastWriteTimeUtc(path);

        var options = Only(PrivacyKind.Location, PrivacyKind.Date);
        options.OutputMode = CleanOutputMode.Backup;
        var result = await MetadataCleaner.CleanAsync(path, options);

        Assert.Equal(CleanScope.Failed, result.Scope);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
        Assert.Single(Directory.GetFiles(workspace.Root));
    }

    private static string CreateJpeg(TempWorkspace workspace, bool littleEndian)
    {
        string path = workspace.CreateJpegWithExif("foto.jpg");
        byte[] data = File.ReadAllBytes(path);
        int oldExif = 2 + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));

        byte[] xmp = Encoding.UTF8.GetBytes(
            "http://ns.adobe.com/xap/1.0/\0<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
            "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" " +
            "xmlns:photoshop=\"http://ns.adobe.com/photoshop/1.0/\" xmlns:exif=\"http://ns.adobe.com/exif/1.0/\" photoshop:City=\"Sevilla\" exif:GPSLatitude=\"37,23N\">" +
            "<dc:creator>Ana XMP</dc:creator></rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>");

        byte[] iptc = Dataset(80, "Ana IPTC").Concat(Dataset(90, "Sevilla")).ToArray();
        byte[] size = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, iptc.Length);
        byte[] photoshop = Encoding.ASCII.GetBytes("Photoshop 3.0\08BIM").Concat(new byte[] { 4, 4, 0, 0 }).Concat(size)
            .Concat(iptc).Concat(new byte[iptc.Length % 2]).ToArray();

        File.WriteAllBytes(path, data[..2]
            .Concat(Segment(0xE1, BuildExif(littleEndian)))
            .Concat(Segment(0xE1, xmp))
            .Concat(Segment(0xED, photoshop))
            .Concat(data[(2 + oldExif)..]).ToArray());
        return path;
    }

    private static byte[] Dataset(byte field, string value) =>
        new byte[] { 0x1C, 2, field, 0, (byte)value.Length }.Concat(Encoding.ASCII.GetBytes(value)).ToArray();

    private static byte[] Segment(byte marker, byte[] payload) =>
        new byte[] { 0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2) }.Concat(payload).ToArray();

    /// <summary>EXIF con IFD0 (modelo, autor), sub-IFD (fecha) y GPS, en los dos órdenes de bytes.</summary>
    private static byte[] BuildExif(bool littleEndian)
    {
        byte[] tiff = new byte[400];

        void U16(int at, int value)
        {
            if (littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(at), (ushort)value);
            else BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(at), (ushort)value);
        }

        void U32(int at, int value)
        {
            if (littleEndian) BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(at), value);
            else BinaryPrimitives.WriteInt32BigEndian(tiff.AsSpan(at), value);
        }

        void Entry(int at, int tag, int type, int count, int value)
        {
            U16(at, tag);
            U16(at + 2, type);
            U32(at + 4, count);
            U32(at + 8, value);
        }

        void Text(int at, string value) => Encoding.ASCII.GetBytes(value).CopyTo(tiff, at);

        Text(0, littleEndian ? "II" : "MM");
        U16(2, 42);
        U32(4, 8);

        U16(8, 4);
        Entry(10, 0x0110, 2, 12, 200);   // Model
        Entry(22, 0x013B, 2, 11, 220);   // Artist
        Entry(34, 0x8769, 4, 1, 80);
        Entry(46, 0x8825, 4, 1, 110);

        U16(80, 1);
        Entry(82, 0x9003, 2, 20, 240);

        U16(110, 5);
        U16(112, 1); U16(114, 2); U32(116, 2); Text(120, "N");
        Entry(124, 2, 5, 3, 270);
        U16(136, 3); U16(138, 2); U32(140, 2); Text(144, "W");
        Entry(148, 4, 5, 3, 300);
        Entry(160, 0x1D, 2, 10, 330);    // GPS Date Stamp

        Text(200, "Camara-X100");
        Text(220, "Ana Autora");
        Text(240, "2024:05:06 07:08:09");
        foreach (int start in new[] { 270, 300 })
        {
            for (int part = 0; part < 3; part++)
            {
                U32(start + (part * 8), 37 + part);
                U32(start + (part * 8) + 4, 1);
            }
        }

        Text(330, "GPS-MARCA");
        return Encoding.ASCII.GetBytes("Exif\0\0").Concat(tiff).ToArray();
    }
}
