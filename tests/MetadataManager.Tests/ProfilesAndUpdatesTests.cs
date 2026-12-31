using System.Net;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

public class ProfilesAndUpdatesTests
{
    [Fact]
    public void Profiles_survive_the_settings_file()
    {
        var settings = new AppSettings
        {
            Theme = AppTheme.Dark,
            CheckUpdates = true,
            LastUpdateCheck = "2026-12-30",
            Profiles = new[] { new CleanProfile("Fotos = web | 1", new HashSet<PrivacyKind> { PrivacyKind.Date, PrivacyKind.Location }) }
        };

        var read = SettingsIni.Read(SettingsIni.Write(settings));

        var profile = Assert.Single(read.Profiles);
        Assert.Equal("Fotos = web | 1", profile.Name);
        Assert.Equal(new[] { PrivacyKind.Location, PrivacyKind.Date }, profile.Kinds.Order());
        Assert.Equal((AppTheme.Dark, true, "2026-12-30"), (read.Theme, read.CheckUpdates, read.LastUpdateCheck));
    }

    [Fact]
    public void Default_profiles_follow_the_language_until_they_are_changed()
    {
        var settings = SettingsIni.Read(SettingsIni.Write(new AppSettings()));
        Assert.Equal("Solo ubicación", settings.Profiles[0].Name);
        using (TestCulture.Use(TestCulture.English)) Assert.Equal("Location only", settings.Profiles[0].Name);

        // Eliminarlos todos no hace que vuelvan los de partida.
        settings.Profiles = Array.Empty<CleanProfile>();
        Assert.Empty(SettingsIni.Read(SettingsIni.Write(settings)).Profiles);
    }

    [Fact]
    public void A_profile_with_an_unknown_kind_is_discarded()
    {
        var settings = SettingsIni.Read("ProfileCount=3\nProfile1=Location,Inventado|a\nProfile2=99|b\nProfile3=Person|c");
        Assert.Equal("c", Assert.Single(settings.Profiles).Name);
    }

    [Theory]
    [InlineData("Para redes & más", true)]
    [InlineData("", false)]
    [InlineData(" a", false)]
    [InlineData("a\"b", false)]
    [InlineData("a\\", false)]
    [InlineData("%1", false)]
    [InlineData("--limpiar", false)]
    public void Profile_names_are_safe_in_a_command_line(string name, bool valid) => Assert.Equal(valid, CleanProfile.IsValidName(name));

    [Theory]
    [InlineData("v2.3.0", "2.2.0", true)]
    [InlineData("2.2.0", "2.2.0.0", false)]
    [InlineData("v2.10", "2.9.5", true)]
    [InlineData("v2.1.9", "2.2.0", false)]
    public void Versions_are_compared_by_number(string tag, string current, bool newer) =>
        Assert.Equal(newer, UpdateChecker.IsNewer(UpdateChecker.ParseTag(tag)!, Version.Parse(current)));

    [Theory]
    [InlineData("{\"tag_name\":\"v3.1.0\",\"html_url\":\"https://example.com\"}", "3.1.0")]
    [InlineData("{\"tag_name\":\"v3.1.0-beta\"}", null)]
    [InlineData("{\"tag_name\":5}", null)]
    [InlineData("[]", null)]
    [InlineData("<html>", null)]
    public async Task The_latest_version_is_read_from_github(string body, string? expected)
    {
        var handler = new FakeHandler(HttpStatusCode.OK, body);

        Assert.Equal(expected, (await UpdateChecker.GetLatestAsync(handler))?.ToString());
        Assert.Equal("https://api.github.com/repos/FranciscoFdez05/MetadataManager/releases/latest", handler.Request!.RequestUri!.ToString());
        Assert.Equal("MetadataManager", handler.Request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task A_server_error_is_reported() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => UpdateChecker.GetLatestAsync(new FakeHandler(HttpStatusCode.Forbidden, "{}")));

    [Theory]
    [InlineData(UpdateKind.Portable, "portable")]
    [InlineData(UpdateKind.Installer, "setup")]
    public async Task The_update_is_downloaded_and_checked(UpdateKind kind, string suffix)
    {
        string name = $"MetadataManager-3.1.0-win-{Architecture}-{suffix}.exe";
        var handler = new ReleaseHandler("contenido", sums: $"{new string('0', 64)}  otro.exe\n{Hash("contenido")}  {name}\n");

        var update = await UpdateInstaller.DownloadAsync(new Version(3, 1, 0), kind, @"C:\app\MetadataManager.exe", handler: handler);
        try
        {
            Assert.Equal("contenido", File.ReadAllText(update.File));
            Assert.Equal(name, Path.GetFileName(update.File));
            Assert.All(handler.Requests, address => Assert.StartsWith("https://github.com/FranciscoFdez05/MetadataManager/releases/download/v3.1.0/", address));
            Assert.Equal(kind == UpdateKind.Portable
                ? new[] { "--actualizar", @"C:\app\MetadataManager.exe" }
                : new[] { "/SILENT", "/NORESTART", "/REABRIR=1" }, update.Arguments);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(update.File)!, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_update_that_cannot_be_verified_is_rejected(bool listed)
    {
        string name = listed ? $"MetadataManager-3.1.0-win-{Architecture}-portable.exe" : "otro.exe";
        var handler = new ReleaseHandler("manipulado", sums: $"{Hash("contenido")}  {name}\n");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            UpdateInstaller.DownloadAsync(new Version(3, 1, 0), UpdateKind.Portable, "a.exe", handler: handler));
        Assert.Equal(listed ? 2 : 1, handler.Requests.Count);
    }

    [Fact]
    public void The_way_to_update_depends_on_how_the_program_was_installed()
    {
        using var workspace = new TempWorkspace();
        string executable = workspace.CreateText("MetadataManager.exe", "a");
        string folder = Path.GetDirectoryName(executable)!;

        Assert.Equal(UpdateKind.Portable, UpdateInstaller.Detect(executable, null));
        Assert.Equal(UpdateKind.Portable, UpdateInstaller.Detect(executable, @"C:\otra\"));
        Assert.Equal(UpdateKind.Installer, UpdateInstaller.Detect(executable, folder.ToUpperInvariant() + @"\"));
        Assert.Single(Directory.GetFiles(folder));

        workspace.CreateText("MetadataManager.Core.dll", "a");
        Assert.Equal(UpdateKind.Manual, UpdateInstaller.Detect(executable, folder));
    }

    [Fact]
    public async Task The_portable_is_replaced_once_the_old_one_is_closed()
    {
        using var workspace = new TempWorkspace();
        string target = workspace.CreateText("viejo.exe", "viejo");
        string source = workspace.CreateText("nuevo.exe", "nuevo");

        using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => UpdateInstaller.Replace(source, target, TimeSpan.Zero));
            Assert.Equal("viejo", File.ReadAllText(target));
            Assert.False(File.Exists(target + ".nuevo"));
        }

        Task replace;
        using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            replace = Task.Run(() => UpdateInstaller.Replace(source, target, TimeSpan.FromSeconds(20)));
            await Task.Delay(400);
            Assert.False(replace.IsCompleted);
        }

        await replace;
        Assert.Equal("nuevo", File.ReadAllText(target));
        Assert.False(File.Exists(target + ".nuevo"));
    }

    private static string Architecture =>
        System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    private static string Hash(string text) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private sealed class ReleaseHandler(string content, string sums) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string address = request.RequestUri!.ToString();
            Requests.Add(address);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(address.EndsWith("/SHA256SUMS", StringComparison.Ordinal) ? sums : content)
            });
        }
    }

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
