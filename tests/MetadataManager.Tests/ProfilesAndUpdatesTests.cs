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
