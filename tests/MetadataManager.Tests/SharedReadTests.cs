using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class SharedReadTests
{
    /// <summary>El análisis en segundo plano no debe impedir que otro programa guarde el archivo.</summary>
    [Fact]
    public async Task Reading_never_blocks_other_programs()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateJpegWithMetadata("foto.jpg", "SECRETO");
        using var stop = new CancellationTokenSource();

        var readers = Enumerable.Range(0, 3).Select(_ => Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                PrivacyAnalyzer.Assess(path);
                BatchRenamer.Read(new[] { path });
            }
        })).ToArray();

        try
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) { }
                await Task.Delay(1);
            }
        }
        finally
        {
            stop.Cancel();
            await Task.WhenAll(readers);
        }
    }
}
