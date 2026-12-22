using System.Text;
using MetadataManager.Models;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class PrivacyAnalyzerTests
{
    [Fact]
    public void Location_is_the_highest_risk_and_comes_first()
    {
        var findings = PrivacyAnalyzer.Analyze(new[]
        {
            new MetadataEntry("Exif IFD0", "Model", "X100"),
            new MetadataEntry("Exif IFD0", "Artist", "Francisco"),
            new MetadataEntry("GPS", "GPS Latitude", "40° 24' 0\"")
        });

        Assert.Equal(new[] { PrivacyKind.Location, PrivacyKind.Person, PrivacyKind.Device }, findings.Select(finding => finding.Kind));
        Assert.Equal(PrivacyRisk.High, PrivacyAnalyzer.OverallRisk(findings));
    }

    [Fact]
    public void Empty_values_and_file_properties_are_ignored()
    {
        Assert.Empty(PrivacyAnalyzer.Analyze(new[]
        {
            new MetadataEntry("Exif IFD0", "Artist", " "),
            new MetadataEntry("Archivo", "Author", "no es un metadato incrustado")
        }));
    }

    [Fact]
    public void A_photo_shows_its_privacy_summary()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithExif("foto.jpg", (0x013B, "Francisco"));

        var privacy = MetadataService.Read(path).Where(entry => entry.Category == "Privacidad").ToList();

        Assert.StartsWith("Medio", privacy[0].Value);
        Assert.Contains(privacy, entry => entry.Name == "Personas y organizaciones" && entry.Value == "Francisco");
    }

    [Fact]
    public void Plain_text_files_make_no_privacy_claim()
    {
        using var workspace = new TempWorkspace();

        Assert.DoesNotContain(MetadataService.Read(workspace.CreateText("nota.txt", "hola")), entry => entry.Category == "Privacidad");
    }

    [Fact]
    public void Office_properties_are_read_without_exiftool()
    {
        using var workspace = new TempWorkspace();
        var entries = MetadataService.Read(workspace.CreateOfficeDocument("informe.docx", "Ana Autora", "ACME"));

        Assert.Contains(entries, entry => entry.Name == "Autor" && entry.Value == "Ana Autora");
        Assert.Contains(entries, entry => entry.Name == "Empresa" && entry.Value == "ACME");
        Assert.Contains(entries, entry => entry.Name == "Secreto" && entry.Value == "valor");
    }

    [Fact]
    public void Pdf_properties_are_read_without_exiftool()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("documento.pdf");

        using (var document = new PdfSharp.Pdf.PdfDocument())
        {
            document.AddPage();
            document.Info.Author = "Ana Autora";
            document.Save(path);
        }

        var entries = MetadataService.Read(path);

        Assert.Contains(entries, entry => entry.Name == "Autor" && entry.Value == "Ana Autora");
        Assert.Contains(entries, entry => entry.Name == "Páginas" && entry.Value == "1");
    }

    [Fact]
    public void A_damaged_pdf_is_reported_without_throwing()
    {
        using var workspace = new TempWorkspace();

        Assert.Contains(MetadataService.Read(workspace.CreateText("roto.pdf", "%PDF-1.7 nada")), entry => entry.Category == "Documento");
    }

    [Fact]
    public void Xmp_properties_are_listed_and_editable()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateImage("xmp.jpg", System.Drawing.Imaging.ImageFormat.Jpeg, System.Drawing.Color.Red);

        byte[] payload = Encoding.UTF8.GetBytes(
            "http://ns.adobe.com/xap/1.0/\0<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description xmlns:photoshop=\"http://ns.adobe.com/photoshop/1.0/\" photoshop:City=\"Sevilla\"/></rdf:RDF></x:xmpmeta>");
        byte[] data = File.ReadAllBytes(path);
        int length = payload.Length + 2;
        File.WriteAllBytes(path, data.Take(2)
            .Concat(new byte[] { 0xFF, 0xE1, (byte)(length >> 8), (byte)length })
            .Concat(payload).Concat(data.Skip(2)).ToArray());

        var entries = MetadataService.Read(path, allowTagEditing: true);
        var city = Assert.Single(entries, entry => entry.Name == "photoshop:City");

        Assert.Equal("Sevilla", city.Value);
        Assert.Equal("XMP-photoshop:City", city.EditTarget);
        Assert.Contains(entries, entry => entry.Category == "Privacidad" && entry.Name == "Ubicación");
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", true)]
    [InlineData("@SUM(1)", true)]
    [InlineData("-1+cmd|'/c calc'!A1", true)]
    [InlineData("-3.703790, 40.4", false)]
    [InlineData("Francisco", false)]
    public void Csv_reports_neutralise_formulas(string value, bool neutralised)
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("informe.csv");

        MetadataExporter.Export(path, "foto.jpg", new[] { new MetadataEntry("Exif IFD0", "Artist", value) }, ExportFormat.Csv);

        Assert.Equal(neutralised, File.ReadAllText(path).Contains(";\"'"));
    }

    [Fact]
    public void Ansi_text_is_previewed_with_its_accents()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("ansi.txt");
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes("año y corazón"));

        Assert.Equal("año y corazón", PreviewService.TryReadText(path));
    }
}
