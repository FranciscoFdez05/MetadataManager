using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class UndoTests
{
    [Fact]
    public async Task A_clean_with_backup_is_restored_byte_for_byte()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithMetadata("foto.jpg", "SECRETO");
        byte[] original = File.ReadAllBytes(path);
        var created = new DateTime(2020, 1, 2, 3, 4, 5);
        var written = new DateTime(2021, 1, 2, 3, 4, 5);
        File.SetCreationTime(path, created);
        File.SetLastWriteTime(path, written);

        var history = await CleanAsync(path, CleanOutputMode.Backup);
        Assert.NotEqual(original, File.ReadAllBytes(path));

        Assert.All(history.UndoLast(), result => Assert.Null(result.Error));

        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(created, File.GetCreationTime(path));
        Assert.Equal(written, File.GetLastWriteTime(path));
        Assert.Single(Directory.GetFiles(workspace.Root));
        Assert.Null(history.Last);
    }

    [Fact]
    public async Task Undoing_a_clean_copy_removes_only_the_copy()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithMetadata("foto.jpg", "SECRETO");

        var history = await CleanAsync(path, CleanOutputMode.Copy);
        Assert.Equal(2, Directory.GetFiles(workspace.Root).Length);
        history.UndoLast();

        Assert.Equal(path, Assert.Single(Directory.GetFiles(workspace.Root)));
    }

    [Fact]
    public async Task Files_changed_afterwards_are_not_overwritten()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithMetadata("foto.jpg", "SECRETO");
        var history = await CleanAsync(path, CleanOutputMode.Backup);
        File.WriteAllText(path, "trabajo nuevo");

        Assert.NotNull(Assert.Single(history.UndoLast()).Error);
        Assert.Equal("trabajo nuevo", File.ReadAllText(path));

        // Queda pendiente hasta que se descarta.
        Assert.NotNull(history.Last);
        history.DiscardLast();
        Assert.Null(history.Last);
    }

    [Fact]
    public async Task Overwriting_without_a_copy_cannot_be_undone()
    {
        using var workspace = new TempWorkspace();
        var history = await CleanAsync(workspace.CreateJpegWithMetadata("foto.jpg", "X"), CleanOutputMode.Overwrite);

        Assert.Null(history.Last);
    }

    [Fact]
    public void Renames_are_undone_in_reverse_order()
    {
        using var workspace = new TempWorkspace();
        string first = workspace.CreateText("a.txt", "a");
        string second = workspace.CreateText("b.txt", "b");

        var history = new UndoHistory();
        foreach (string pattern in new[] { "x_{n}", "y_{n}" })
        {
            var sources = BatchRenamer.Read(Directory.GetFiles(workspace.Root).Order().ToArray());
            var results = BatchRenamer.Apply(BatchRenamer.Plan(sources, pattern));
            history.Push(pattern, results.Select(result => new UndoRename(result.Step.Destination, result.Step.Source)));
        }

        history.UndoLast();
        history.UndoLast();

        Assert.Equal("a", File.ReadAllText(first));
        Assert.Equal("b", File.ReadAllText(second));
    }

    [Fact]
    public void Temporary_copies_disappear_with_the_session()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("a.txt", "a");
        string root = workspace.Combine("deshacer");
        string abandoned = Path.Combine(root, int.MaxValue.ToString());
        Directory.CreateDirectory(abandoned);

        using (var store = new UndoStore(root))
        {
            File.SetAttributes(path, FileAttributes.ReadOnly);
            string copy = store.Save(path);
            File.SetAttributes(path, FileAttributes.Normal);
            store.PurgeAbandoned();

            Assert.True(File.Exists(copy));
            Assert.False(Directory.Exists(abandoned));
        }

        Assert.Empty(Directory.GetDirectories(root));
    }

    private static async Task<UndoHistory> CleanAsync(string path, CleanOutputMode mode)
    {
        var results = await CleanBatch.RunAsync(new[] { path }, new CleanOptions { UseExifTool = false, OutputMode = mode });
        var history = new UndoHistory();
        history.Push("Limpiar", CleanBatch.BuildUndo(results));
        return history;
    }
}
