using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Web.Middleware;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class HardeningTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public HardeningTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_health_is_ok_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("status").GetString().Should().Be("ok");
        payload.ToString().Should().NotContain("X-Plex-Token");
        payload.ToString().Should().NotContain("test-token");
    }

    [Fact]
    public async Task Login_and_health_send_security_headers()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var login = await client.GetAsync("/Account/Login");
        AssertSecurityHeaders(login);
        using var health = await client.GetAsync("/health");
        AssertSecurityHeaders(health);
    }

    [Fact]
    public async Task Authenticated_unknown_page_is_404_html_without_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/this-page-does-not-exist-pr11");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Not found</title>");
        html.Should().Contain("Page not found");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
    }

    [Fact]
    public async Task Authenticated_unknown_api_is_404_not_html()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/this-does-not-exist-pr11");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("<html");
        body.Should().NotContain("Page not found");
        body.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Error_page_is_generic_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Home/Error");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Error</title>");
        html.Should().Contain("Something went wrong");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
        html.Should().NotContain("Exception");
    }

    [Fact]
    public void Committed_config_keeps_token_empty_and_delete_off()
    {
        var root = _factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var appsettings = File.ReadAllText(Path.Combine(root, "appsettings.json"));
        appsettings.Should().Contain("\"EnableDelete\": false");
        var plex = JsonDocument.Parse(appsettings).RootElement.GetProperty("Plex");
        plex.GetProperty("Token").GetString().Should().Be("");
        var example = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "appsettings.example.json")));
        example.RootElement.GetProperty("Plex").GetProperty("Token").GetString().Should().Be("");
        example.RootElement.GetProperty("Features").GetProperty("EnableDelete").GetBoolean().Should().BeFalse();

        var webConfig = File.ReadAllText(Path.Combine(root, "web.config"));
        webConfig.Should().Contain("inprocess");
        webConfig.Should().Contain("AspNetCoreModuleV2");
        webConfig.Should().Contain("stdoutLogEnabled=\"true\"");
        webConfig.Should().Contain("stdoutLogFile=\".\\logs\\stdout\"");
        webConfig.Should().NotContain("Plex__Token");
        webConfig.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public void Plex_options_tostring_redacts_token()
    {
        var text = new PlexOptions { BaseUrl = "http://127.0.0.1:32400", Token = "super-secret-token" }.ToString();
        text.Should().Contain("http://127.0.0.1:32400");
        text.Should().Contain("(redacted)");
        text.Should().NotContain("super-secret-token");
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().Contain("no-referrer");
        var csp = string.Join(" ", response.Headers.GetValues("Content-Security-Policy"));
        csp.Should().Be(SecurityHeadersMiddleware.ContentSecurityPolicy);
        csp.Should().Contain("script-src 'self'");
        csp.Should().Contain("connect-src 'self'");
        csp.Should().NotContain("unsafe-eval");
    }
}

public sealed class ProductionHardeningTests : IClassFixture<ProductionWebApplicationFactory>
{
    private readonly ProductionWebApplicationFactory _factory;

    public ProductionHardeningTests(ProductionWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Csrf_smoke_is_404_in_production()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var get = await client.GetAsync("/api/csrf-smoke");
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var post = await client.PostAsync(
            "/api/csrf-smoke",
            new StringContent("{}", Encoding.UTF8, "application/json"));
        post.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var body = await post.Content.ReadAsStringAsync();
        body.Should().NotContain("<html");
    }

    [Fact]
    public async Task Health_is_anonymous_in_production()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

public sealed class ProductionWebApplicationFactory : PlexWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Root"] = DataRoot,
                ["Seed:Username"] = SeedUsername,
                ["Seed:Password"] = SeedPassword,
                ["Seed:FullName"] = SeedFullName,
                ["Seed:Email"] = "admin@test.local",
                ["Auth:CookieSecureAlways"] = "false",
                ["Plex:BaseUrl"] = "",
                ["Plex:Token"] = ""
            });
        });
    }
}
