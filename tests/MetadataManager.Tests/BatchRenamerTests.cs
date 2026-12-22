using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class BatchRenamerTests
{
    private static readonly DateTime Date = new(2024, 5, 6, 7, 8, 9);

    [Fact]
    public void The_pattern_combines_date_camera_name_and_counter()
    {
        var plan = BatchRenamer.Plan(new[] { new RenameSource(@"C:\no-existe\img.JPG", Date, "X/100") }, "{fecha}_{hora}_{camara}_{nombre}_{n}");

        Assert.Equal(@"C:\no-existe\2024-05-06_07-08-09_X-100_img_001.JPG", plan[0].Destination);
    }

    [Theory]
    [InlineData("{date}", "2024-05-06")]
    [InlineData("{camera}_{name}", "img")]
    [InlineData("..", "img")]
    [InlineData("", "img")]
    [InlineData("{otro}", "{otro}")]
    public void Unusual_patterns_still_give_a_valid_name(string pattern, string expected)
    {
        var plan = BatchRenamer.Plan(new[] { new RenameSource(@"C:\no-existe\img.jpg", Date, "") }, pattern);

        Assert.Equal(expected + ".jpg", Path.GetFileName(plan[0].Destination));
    }

    [Fact]
    public void Repeated_and_existing_names_are_numbered()
    {
        using var workspace = new TempWorkspace();
        string first = workspace.CreateText("a.txt", "a");
        string second = workspace.CreateText("b.txt", "b");
        string existing = workspace.CreateText("nuevo.txt", "intacto");

        var plan = BatchRenamer.Plan(new[] { new RenameSource(first, Date, ""), new RenameSource(second, Date, "") }, "nuevo");
        var results = BatchRenamer.Apply(plan);

        Assert.All(results, result => Assert.Null(result.Error));
        Assert.Equal("intacto", File.ReadAllText(existing));
        Assert.Equal("a", File.ReadAllText(workspace.Combine("nuevo (2).txt")));
        Assert.Equal("b", File.ReadAllText(workspace.Combine("nuevo (3).txt")));
    }

    [Fact]
    public void A_name_taken_after_planning_is_never_overwritten()
    {
        using var workspace = new TempWorkspace();
        string source = workspace.CreateText("a.txt", "a");
        var plan = BatchRenamer.Plan(new[] { new RenameSource(source, Date, "") }, "nuevo");
        string taken = workspace.CreateText("nuevo.txt", "intacto");

        Assert.NotNull(Assert.Single(BatchRenamer.Apply(plan)).Error);
        Assert.Equal("intacto", File.ReadAllText(taken));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void Files_without_capture_date_use_their_modification_date()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");
        File.SetLastWriteTime(path, Date);

        Assert.Equal(Date, BatchRenamer.Read(new[] { path })[0].Date);
    }

    [Fact]
    public void Unexpected_errors_are_logged_with_their_detail()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.Combine("errores.log");

        ErrorLog.Write(path, new InvalidOperationException("primero"));
        ErrorLog.Write(path, new InvalidOperationException("segundo"));

        string content = File.ReadAllText(path);
        Assert.Contains("InvalidOperationException: primero", content);
        Assert.Contains("segundo", content);
    }
}
