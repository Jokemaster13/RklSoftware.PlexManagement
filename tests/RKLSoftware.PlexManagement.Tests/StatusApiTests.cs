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
        dto.ServerName.Should().Be("Living Room");
        dto.Error.Should().BeNull();
        dto.Libraries.Select(l => l.Type).Should().BeEquivalentTo("movie", "show");
        dto.Libraries.Should().NotContain(l => l.Type == "artist");
        dto.RecentlyAddedMovies.Select(i => i.Title).Should().Equal("Dune", "Heat");
        dto.RecentlyAddedMovies[0].ThumbUrl.Should().Be("/api/metadata/1416/thumb");
        dto.RecentlyAddedShows.Should().ContainSingle();
        dto.RecentlyAddedShows[0].Title.Should().Be("The Wire");
        dto.RecentlyAddedShows[0].RatingKey.Should().Be("5");
    }

    [Fact]
    public async Task Recently_added_movies_exclude_seasons()
    {
        var original = _factory.Plex.RecentlyAddedMovies;
        _factory.Plex.RecentlyAddedMovies = new()
        {
            Total = 3,
            Start = 0,
            Size = 3,
            Items =
            [
                new() { RatingKey = "1416", Title = "Dune", Year = 2021, Type = "movie" },
                new()
                {
                    RatingKey = "12", Title = "Season 1", Type = "season",
                    ParentRatingKey = "5", ParentTitle = "The Wire"
                },
                new() { RatingKey = "7", Title = "Heat", Year = 1995, Type = "movie" }
            ]
        };
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
            dto!.RecentlyAddedMovies.Select(i => i.Title).Should().Equal("Dune", "Heat");
            dto.RecentlyAddedMovies.Should().OnlyContain(i => i.Type == "movie");
        }
        finally
        {
            _factory.Plex.RecentlyAddedMovies = original;
        }
    }

    [Fact]
    public async Task Recently_added_episodes_collapse_to_shows()
    {
        _factory.Plex.RecentlyAddedShows = new()
        {
            Total = 2,
            Start = 0,
            Size = 2,
            Items =
            [
                new()
                {
                    RatingKey = "101", Title = "The Target", Type = "episode",
                    GrandparentRatingKey = "5", GrandparentTitle = "The Wire"
                },
                new()
                {
                    RatingKey = "102", Title = "The Detail", Type = "episode",
                    GrandparentRatingKey = "5", GrandparentTitle = "The Wire"
                }
            ]
        };
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            var dto = await client.GetFromJsonAsync<PlexStatusDto>("/api/status");
            dto!.RecentlyAddedShows.Should().ContainSingle();
            dto.RecentlyAddedShows[0].RatingKey.Should().Be("5");
            dto.RecentlyAddedShows[0].Title.Should().Be("The Wire");
            dto.RecentlyAddedShows[0].Type.Should().Be("show");
        }
        finally
        {
            _factory.Plex.RecentlyAddedShows = new()
            {
                Total = 1,
                Start = 0,
                Size = 1,
                Items =
                [
                    new() { RatingKey = "5", Title = "The Wire", Year = 2002, LeafCount = 60, Type = "show" }
                ]
            };
        }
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
