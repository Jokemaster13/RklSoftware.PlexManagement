using System.Net;
using FluentAssertions;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class AuthenticationTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public AuthenticationTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_login_is_anonymous()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Account/Login");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Sign in</title>");
        html.Should().Contain("Sign in");
        html.Should().Contain("name=\"Username\"");
    }

    [Fact]
    public async Task Get_api_returns_401_json_without_location()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/api/status");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Post_api_returns_401_json_without_location()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.PostAsync("/api/metadata/1416/delete", null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Wrong_password_increments_failed_attempts()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        var token = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/Account/Login");
        using var response = await client.PostAsync(
            "/Account/Login",
            AuthTestHelpers.Form(_factory.SeedUsername, "not-the-password", token));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Invalid username or password.");

        var usersPath = Path.Combine(_factory.DataRoot, "users.json");
        var json = await File.ReadAllTextAsync(usersPath);
        json.Should().Contain("\"failedAttempts\": 1");
    }

    [Fact]
    public async Task Log_off_clears_cookie()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var token = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/");
        using var logOff = await client.PostAsync(
            "/Account/LogOff",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        logOff.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(logOff).Should().Contain("/Account/Login");

        using var home = await client.GetAsync("/");
        home.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }
}

public sealed class SetupNoteTests : IClassFixture<UnseededWebApplicationFactory>
{
    private readonly UnseededWebApplicationFactory _factory;

    public SetupNoteTests(UnseededWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_shows_setup_note_when_no_users()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Account/Login");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("No operators are configured");
        html.Should().Contain("PlexManagement.Tools");
    }
}
