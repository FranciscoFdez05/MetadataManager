using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using MetadataManager.Cli;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class CommandLineTests
{
    [Fact]
    public async Task Cleaning_a_folder_leaves_the_originals_and_can_be_repeated()
    {
        using var workspace = new TempWorkspace();
        string photo = workspace.CreateJpegWithExif("foto.jpg", (0x013B, "Ana"));
        string notes = workspace.CreateText("notas.txt", "Ana");
        byte[] original = File.ReadAllBytes(photo);

        Assert.Equal(0, (await Run("limpiar", workspace.Root, "--sin-exiftool")).Code);
        Assert.Equal(0, (await Run("clean", workspace.Root, "--no-exiftool", "--mode", "overwrite", "--kinds", "location")).Code);

        Assert.Equal("Ana", MetadataService.Read(photo).Single(entry => entry.Name == "Artist").Value);
        Assert.DoesNotContain("Ana", TempWorkspace.ReadRaw(workspace.Combine("foto_limpio.jpg")));
        Assert.Equal("Ana", File.ReadAllText(notes));

        await Run("limpiar", workspace.Root, "--sin-exiftool");
        Assert.Equal(new[] { "foto.jpg", "foto_limpio (2).jpg", "foto_limpio.jpg", "notas.txt" },
            Directory.GetFiles(workspace.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.NotEmpty(original);
    }

    [Fact]
    public async Task Subfolders_are_only_included_on_request()
    {
        using var workspace = new TempWorkspace();
        Directory.CreateDirectory(workspace.Combine("sub"));
        workspace.CreateJpegWithExif(Path.Combine("sub", "a.jpg"), (0x013B, "Ana"));

        Assert.DoesNotContain("a.jpg", (await Run("analizar", workspace.Root)).Output);
        Assert.Contains("a.jpg", (await Run("analizar", workspace.Root, "-r")).Output);
    }

    [Fact]
    public async Task The_analysis_can_be_read_as_json_in_any_language()
    {
        using var workspace = new TempWorkspace();
        string photo = workspace.CreateJpegWithExif("año.jpg", (0x013B, "Ana"));
        string output;

        using (TestCulture.Use(TestCulture.English)) output = (await Run("analyze", photo, "--json")).Output;

        using var document = JsonDocument.Parse(output);
        var file = document.RootElement[0];
        Assert.Equal("medio", file.GetProperty("riesgo").GetString());
        Assert.Equal("personas", file.GetProperty("datos")[0].GetProperty("tipo").GetString());
        Assert.Contains("año.jpg", output);
    }

    [Fact]
    public async Task A_profile_removes_only_its_data()
    {
        using var workspace = new TempWorkspace();
        string photo = workspace.CreateJpegWithExif("foto.jpg", (0x013B, "Ana"), (0x0110, "Modelo"));

        var result = await Run("limpiar", photo, "--perfil", "autoría", "--modo", "bak", "--json");

        Assert.Equal(0, result.Code);
        Assert.True(File.Exists(photo + ".bak"));
        var entries = MetadataService.Read(photo);
        Assert.DoesNotContain(entries, entry => entry.Name == "Artist");
        Assert.Contains(entries, entry => entry.Name == "Model");
    }

    [Theory]
    [InlineData("borrar", "a.jpg")]
    [InlineData("limpiar")]
    [InlineData("limpiar", "a.jpg", "--modo")]
    [InlineData("limpiar", "a.jpg", "--modo", "otro")]
    [InlineData("limpiar", "a.jpg", "--perfil", "no existe")]
    [InlineData("limpiar", "a.jpg", "--tipos", "ubicacion,otro")]
    [InlineData("limpiar", "a.jpg", "--tipos", "")]
    [InlineData("limpiar", "a.jpg", "--tipos", "fechas", "--perfil", "autoría")]
    [InlineData("limpiar", "a.jpg", "--fecha", "ayer")]
    [InlineData("analizar", "a.jpg", "--modo", "bak")]
    public async Task A_wrong_command_changes_nothing_and_says_why(params string[] args)
    {
        var result = await Run(args);
        Assert.Equal(2, result.Code);
        Assert.NotEmpty(result.Errors);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task A_missing_file_does_not_stop_the_rest()
    {
        using var workspace = new TempWorkspace();
        string photo = workspace.CreateImage("a.png", ImageFormat.Png, Color.Red);

        var result = await Run("limpiar", workspace.Combine("no.jpg"), photo);

        Assert.Equal(1, result.Code);
        Assert.Contains("no.jpg", result.Errors);
        Assert.True(File.Exists(workspace.Combine("a_limpio.png")));
    }

    [Fact]
    public async Task Help_and_version_are_available()
    {
        Assert.Contains("ubicacion", (await Run()).Output);
        Assert.Equal(typeof(CommandLine).Assembly.GetName().Version!.ToString(3), (await Run("--version")).Output.Trim());
        Assert.Contains("PDFsharp", (await Run("licencias")).Output);
    }

    [Fact]
    public void Every_command_line_text_has_an_english_translation()
    {
        var manager = Cli.Resources.CliStrings.ResourceManager;
        var neutral = manager.GetResourceSet(System.Globalization.CultureInfo.InvariantCulture, true, false)!;
        var english = manager.GetResourceSet(System.Globalization.CultureInfo.GetCultureInfo("en"), true, false)!;
        Assert.All(neutral.Cast<System.Collections.DictionaryEntry>(), entry => Assert.NotNull(english.GetString((string)entry.Key)));
    }

    private static async Task<(int Code, string Output, string Errors)> Run(params string[] args)
    {
        var profiles = new[] { new CleanProfile("Autoría", new HashSet<PrivacyKind> { PrivacyKind.Person }) };
        using var output = new StringWriter();
        using var errors = new StringWriter();
        int code = await new CommandLine(output, errors, profiles).RunAsync(args);
        return (code, output.ToString(), errors.ToString());
    }
}
