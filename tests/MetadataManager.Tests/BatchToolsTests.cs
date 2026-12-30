using System.Drawing.Imaging;
using MetadataManager.Models;
using MetadataManager.Services;
using MetadataManager.UI;
using Microsoft.Win32;
using Xunit;

namespace MetadataManager.Tests;

public class BatchToolsTests
{
    [Fact]
    public void Keywords_are_written_one_by_one_and_empty_values_delete()
    {
        var arguments = BatchTagEditor.BuildAssignments(new[]
        {
            KeyValuePair.Create("XMP:Subject", "playa, verano ;; sol"),
            KeyValuePair.Create("XMP:Creator", "Pérez, Ana"),
            KeyValuePair.Create("XMP:Title", "")
        });

        Assert.Equal(new[] { "-XMP:Subject=playa", "-XMP:Subject=verano", "-XMP:Subject=sol", "-XMP:Creator=Pérez, Ana", "-XMP:Title=" }, arguments);
    }

    [Theory]
    [InlineData(150, "-AllDates+=0:0:0 2:30:0")]
    [InlineData(-1500, "-AllDates-=0:0:1 1:0:0")]
    public void Date_shifts_use_the_exiftool_syntax(int minutes, string expected) =>
        Assert.Equal(expected, Assert.Single(BatchTagEditor.BuildShift(TimeSpan.FromMinutes(minutes))));

    [Fact]
    public void Comparison_lists_removed_changed_and_added_values()
    {
        var before = new[] { new MetadataEntry("Exif", "Artist", "Ana"), new MetadataEntry("Exif", "Model", "X"), new MetadataEntry("Exif", "Make", "Y") };
        var after = new[] { new MetadataEntry("Exif", "Model", "Z"), new MetadataEntry("Exif", "Make", "Y"), new MetadataEntry("Exif", "Software", "S") };

        Assert.Equal(new[]
        {
            new MetadataChange("Exif - Artist", "Ana", null),
            new MetadataChange("Exif - Model", "X", "Z"),
            new MetadataChange("Exif - Software", null, "S")
        }, MetadataComparer.Compare(before, after));
    }

    [Fact]
    public void The_explorer_entry_is_added_repaired_and_removed()
    {
        // Clave propia de la prueba: no toca el menú real del Explorador.
        string parent = @"Software\MetadataManager.Tests-" + Guid.NewGuid().ToString("N");
        var menu = new ExplorerMenu(parent + @"\entrada");

        try
        {
            menu.Repair(@"C:\nuevo\app.exe", CleanProfile.Defaults);
            Assert.False(menu.IsRegistered);

            menu.Register(@"C:\no-existe\app.exe", Array.Empty<CleanProfile>());
            Assert.True(menu.IsRegistered);

            menu.Repair(@"C:\nuevo\app.exe", CleanProfile.Defaults);
            using (var command = Registry.CurrentUser.OpenSubKey(parent + @"\entrada\command"))
            {
                Assert.Equal("\"C:\\nuevo\\app.exe\" --limpiar \"%1\"", command!.GetValue(null));
            }

            // El submenú lleva un elemento por perfil, y se rehace cuando cambian.
            using (var command = Registry.CurrentUser.OpenSubKey(parent + @"\entrada.Perfiles\shell\001\command"))
            {
                Assert.Equal("\"C:\\nuevo\\app.exe\" --limpiar-perfil \"Para redes sociales\" \"%1\"", command!.GetValue(null));
            }

            menu.UpdateProfiles(CleanProfile.Defaults.Take(1).ToList());
            using (var items = Registry.CurrentUser.OpenSubKey(parent + @"\entrada.Perfiles\shell")) Assert.Equal(new[] { "000" }, items!.GetSubKeyNames());

            menu.Unregister();
            Assert.False(menu.IsRegistered);
            Assert.Null(Registry.CurrentUser.OpenSubKey(parent + @"\entrada.Perfiles"));

            // Con el menú desactivado, cambiar los perfiles no lo activa.
            menu.UpdateProfiles(CleanProfile.Defaults);
            Assert.Null(Registry.CurrentUser.OpenSubKey(parent + @"\entrada.Perfiles"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(parent, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public async Task Paths_from_many_processes_end_in_a_single_one()
    {
        string name = "mdm-tests-" + Guid.NewGuid().ToString("N");
        string[] expected = Enumerable.Range(0, 20).Select(index => $@"C:\año\{index:00}.jpg").ToArray();

        // Hilos propios: cada uno hace de proceso y el mutex pertenece al hilo que lo toma.
        var results = await Task.WhenAll(expected.Select(path => Task.Factory.StartNew(
            () => PathCollector.Collect(name, new[] { path }, TimeSpan.FromSeconds(1.5)), TaskCreationOptions.LongRunning)));

        var owner = Assert.Single(results, result => result is not null);
        Assert.Equal(expected, owner!.Order());
    }

    [Fact]
    public async Task Cancelled_batches_return_what_was_finished()
    {
        using var workspace = new TempWorkspace();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Empty(await CleanBatch.RunAsync(
            new[] { workspace.CreateText("a.txt", "a") }, new CleanOptions { UseExifTool = false }, null, cancellation.Token));
    }
}

[Collection(ExifToolCollection.Name)]
public class BatchTagEditorExifToolTests : IDisposable
{
    public void Dispose()
    {
        ExifTool.Configure(null);
        ExifTool.Shutdown();
    }

    [ExifToolFact]
    public async Task Tags_and_dates_are_written_and_undone()
    {
        ExifTool.Configure(ExifToolFactAttribute.Executable);
        using var workspace = new TempWorkspace();
        using var store = new UndoStore(workspace.Combine("deshacer"));
        string path = workspace.CreateJpegWithExif("foto.jpg", (0x0132, "2024:01:01 10:00:00"));
        byte[] original = File.ReadAllBytes(path);

        var edit = Assert.Single(await BatchTagEditor.ApplyAsync(new[] { path }, BatchTagEditor.BuildAssignments(new[]
        {
            KeyValuePair.Create("XMP:Creator", "Ana"),
            KeyValuePair.Create("XMP:Subject", "playa, sol")
        }), store));
        Assert.Null(edit.Error);

        var quick = MetadataService.Read(path, allowTagEditing: true).Where(entry => entry.EditTarget == "XMP:Subject");
        Assert.Contains(quick, entry => entry.Value == "playa, sol");

        var shift = Assert.Single(await BatchTagEditor.ApplyAsync(new[] { path }, BatchTagEditor.BuildShift(TimeSpan.FromHours(-26)), store));
        Assert.Null(shift.Error);
        Assert.Contains(MetadataService.Read(path), entry => entry.Name == "Date/Time" && entry.Value == "2023:12:31 08:00:00");

        var history = new UndoHistory();
        history.Push("etiquetas", new[] { edit.Undo! });
        history.Push("fechas", new[] { shift.Undo! });
        Assert.All(history.UndoLast().Concat(history.UndoLast()), result => Assert.Null(result.Error));
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [ExifToolFact]
    public async Task Shifting_a_file_without_dates_reports_no_changes()
    {
        ExifTool.Configure(ExifToolFactAttribute.Executable);
        using var workspace = new TempWorkspace();
        using var store = new UndoStore(workspace.Combine("deshacer"));
        string path = workspace.CreateImage("sin-fecha.jpg", ImageFormat.Jpeg, System.Drawing.Color.Red);

        var result = Assert.Single(await BatchTagEditor.ApplyAsync(new[] { path }, BatchTagEditor.BuildShift(TimeSpan.FromHours(1)), store));

        Assert.NotNull(result.Error);
        Assert.Null(result.Undo);
    }

    [ExifToolFact]
    public async Task Selective_clean_of_other_formats_uses_exiftool()
    {
        ExifTool.Configure(ExifToolFactAttribute.Executable);
        using var workspace = new TempWorkspace();
        string path = workspace.CreateImage("foto.png", ImageFormat.Png, System.Drawing.Color.Red);
        await MetadataEditor.ApplyTagAsync(path, "XMP:Creator", "Ana");
        await MetadataEditor.ApplyTagAsync(path, "XMP:Title", "Playa");

        var result = await MetadataCleaner.CleanAsync(path, new CleanOptions { Kinds = new HashSet<PrivacyKind> { PrivacyKind.Person } });

        Assert.Equal(CleanScope.Complete, result.Scope);
        Assert.DoesNotContain("Ana", TempWorkspace.ReadRaw(path));
        Assert.Contains("Playa", TempWorkspace.ReadRaw(path));
    }
}
