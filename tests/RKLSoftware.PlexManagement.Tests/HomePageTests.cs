using System.Net;
using FluentAssertions;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class HomePageTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public HomePageTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_home_redirects_anonymous_to_login()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Get_home_returns_layout_when_authenticated()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Dashboard</title>");
        html.Should().Contain("Plex Management");
        html.Should().Contain("favicon-32x32.png");
        html.Should().Contain("img/plex-icon.png");
        html.Should().Contain("react-dashboard");
        html.Should().Contain("dist/dashboard.js");
        html.Should().Contain("dist/site.css");
        html.Should().Contain("dist/site.js");
        html.Should().Contain("dist/runtime.js");
        html.Should().Contain("navbar");
        html.Should().Contain(_factory.SeedFullName);
        html.Should().Contain("Log off");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
    }

    [Fact]
    public async Task Favicon_png_is_served()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/favicon-32x32.png");
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await response.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(100);
    }

    [Fact]
    public async Task Dashboard_bundle_fetches_status_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/dist/dashboard.js");
        response.EnsureSuccessStatusCode();
        var js = await response.Content.ReadAsStringAsync();
        js.Should().Contain("/api/status");
        js.Should().Contain("Allow media deletion");
        js.Should().Contain("Reachable");
        js.Should().Contain("/api/libraries/");
        js.Should().Contain("empty-trash");
        js.Should().Contain("Empty trash");
        js.Should().NotContain("X-Plex-Token");
        js.Should().NotContain("eval(");
    }
}
