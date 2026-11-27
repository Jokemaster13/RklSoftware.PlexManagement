using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class ActivityPageTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public ActivityPageTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_activity_is_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/api/activity");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Anonymous_activity_page_redirects_to_login()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Activity");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Activity_page_mounts_bundle_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/Activity");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Activity</title>");
        html.Should().Contain("react-activity-page");
        html.Should().Contain("dist/activityPage.js");
        html.Should().Contain("react-activity");
        html.Should().Contain("dist/activity.js");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
    }

    [Fact]
    public async Task Activity_page_bundle_fetches_api_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/dist/activityPage.js");
        response.EnsureSuccessStatusCode();
        var js = await response.Content.ReadAsStringAsync();
        js.Should().Contain("/api/activity");
        js.Should().Contain("Now playing");
        js.Should().Contain("Live activity");
        js.Should().NotContain("X-Plex-Token");
        js.Should().NotContain("eval(");
    }
}

public sealed class ActivityApiTests : IClassFixture<ConfiguredStatusFactory>
{
    private readonly ConfiguredStatusFactory _factory;

    public ActivityApiTests(ConfiguredStatusFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Empty_sessions_returns_empty_lists()
    {
        _factory.Plex.Sessions = [];
        _factory.Plex.Activities = [];
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var dto = await client.GetFromJsonAsync<ActivityResponse>("/api/activity");
        dto.Should().NotBeNull();
        dto!.Sessions.Should().BeEmpty();
        dto.Activities.Should().BeEmpty();
    }

    [Fact]
    public async Task Maps_now_playing_and_omits_player_address()
    {
        _factory.Plex.Sessions =
        [
            new PlexSessionItem
            {
                SessionKey = "8",
                RatingKey = "1416",
                Title = "Dune",
                Year = 2021,
                Type = "movie",
                DurationMs = 9_300_000,
                ViewOffsetMs = 930_000,
                User = new() { Title = "ruud" },
                Player = new()
                {
                    Title = "Living Room TV",
                    Product = "Plex for LG",
                    State = "playing",
                    Address = "192.168.1.50"
                },
                Session = new() { Location = "lan" },
                TranscodeSession = new() { VideoDecision = "transcode" }
            }
        ];
        _factory.Plex.Activities =
        [
            new PlexActivityItem
            {
                Uuid = "scan-1",
                Title = "Scanning Movies",
                Subtitle = "Dune",
                Progress = 40,
                Type = "library.update.section"
            }
        ];
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            using var response = await client.GetAsync("/api/activity");
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            json.Should().NotContain("192.168.1.50");
            json.Should().NotContain("X-Plex-Token");

            var dto = JsonSerializer.Deserialize<ActivityResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            dto.Should().NotBeNull();
            dto!.Sessions.Should().ContainSingle();
            var session = dto.Sessions[0];
            session.Title.Should().Be("Dune (2021)");
            session.UserTitle.Should().Be("ruud");
            session.PlayerTitle.Should().Be("Living Room TV");
            session.PlayerProduct.Should().Be("Plex for LG");
            session.State.Should().Be("Playing");
            session.Location.Should().Be("LAN");
            session.Stream.Should().Be("Transcode");
            session.ProgressPercent.Should().Be(10);
            session.ThumbUrl.Should().Be("/api/metadata/1416/thumb");
            dto.Activities.Should().ContainSingle();
            dto.Activities[0].Title.Should().Be("Scanning Movies");
            dto.Activities[0].Progress.Should().Be(40);
        }
        finally
        {
            _factory.Plex.Sessions = [];
            _factory.Plex.Activities = [];
        }
    }
}
