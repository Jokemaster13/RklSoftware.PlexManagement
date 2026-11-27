using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class StatusApiTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public StatusApiTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_status_is_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/api/status");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Empty_token_is_not_configured()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
        dto.Should().NotBeNull();
        dto!.Configured.Should().BeFalse();
        dto.Error.Should().Be("not_configured");
        dto.Reachable.Should().BeFalse();
        dto.TokenValid.Should().BeFalse();
        dto.EnableDelete.Should().BeFalse();
    }
}

public sealed class ConfiguredStatusApiTests : IClassFixture<ConfiguredStatusFactory>
{
    private readonly ConfiguredStatusFactory _factory;

    public ConfiguredStatusApiTests(ConfiguredStatusFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Healthy_status_filters_movie_and_show_libraries()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
        dto.Should().NotBeNull();
        dto!.Configured.Should().BeTrue();
        dto.Reachable.Should().BeTrue();
        dto.TokenValid.Should().BeTrue();
        dto.AllowMediaDeletion.Should().BeTrue();
        dto.EnableDelete.Should().BeFalse();
        dto.MachineIdentifier.Should().Be("m1");
        dto.Version.Should().Be("1.40.0");
        dto.BaseUrlHost.Should().Be("127.0.0.1:32400");
        dto.Error.Should().BeNull();
        dto.Libraries.Select(l => l.Type).Should().BeEquivalentTo("movie", "show");
        dto.Libraries.Should().NotContain(l => l.Type == "artist");
    }

    [Fact]
    public async Task Identity_failure_is_unreachable()
    {
        _factory.Plex.IdentityError = new PlexClientException(PlexClientErrorKind.Unreachable, "down");
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
            dto.Should().NotBeNull();
            dto!.Reachable.Should().BeFalse();
            dto.Error.Should().Be("unreachable");
            dto.TokenValid.Should().BeFalse();
        }
        finally
        {
            _factory.Plex.IdentityError = null;
        }
    }

    [Fact]
    public async Task Server_info_401_is_token_rejected()
    {
        _factory.Plex.ServerInfoError = new PlexClientException(PlexClientErrorKind.Unauthorized, "nope", 401);
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
            dto.Should().NotBeNull();
            dto!.Reachable.Should().BeTrue();
            dto.TokenValid.Should().BeFalse();
            dto.Error.Should().Be("token_rejected");
            dto.AllowMediaDeletion.Should().BeFalse();
        }
        finally
        {
            _factory.Plex.ServerInfoError = null;
        }
    }
}

public class ConfiguredStatusFactory : PlexWebApplicationFactory
{
    public FakePlexClient Plex { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Plex:BaseUrl"] = "http://127.0.0.1:32400",
                ["Plex:Token"] = "test-token"
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPlexClient>(Plex);
        });
    }
}
