using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class MediaApiTests : IClassFixture<ConfiguredStatusFactory>
{
    private readonly ConfiguredStatusFactory _factory;

    public MediaApiTests(ConfiguredStatusFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_metadata_and_thumb_are_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var metadata = await client.GetAsync("/api/metadata/1416");
        metadata.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        metadata.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(metadata)).Should().Be("unauthenticated");

        using var thumb = await client.GetAsync("/api/metadata/1416/thumb");
        thumb.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        thumb.Headers.Contains("Location").Should().BeFalse();
    }

    [Fact]
    public async Task Metadata_maps_movie_paths_codecs_and_confirmation()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var dto = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/1416");
        dto.Should().NotBeNull();
        dto!.RatingKey.Should().Be("1416");
        dto.Type.Should().Be("movie");
        dto.ConfirmationDisplay.Should().Be("Dune (2021)");
        dto.LibraryTitle.Should().Be("Movies");
        dto.Duration.Should().Be("2:35:00");
        dto.DurationLabel.Should().Be("2hr 35min");
        dto.ContentRating.Should().Be("PG-13");
        dto.Directors.Should().Equal("Denis Villeneuve");
        dto.VideoSummary.Should().Be("1080p (HEVC)");
        dto.AudioSummary.Should().Be("English");
        dto.CanDelete.Should().BeFalse();
        dto.AllowMediaDeletion.Should().BeTrue();
        dto.Versions.Should().ContainSingle();
        var version = dto.Versions[0];
        version.MediaId.Should().Be("9");
        version.VideoCodec.Should().Be("hevc");
        version.Resolution.Should().Be("1920×800 (1080)");
        version.Parts.Should().ContainSingle();
        version.Parts[0].FilePath.Should().Be(@"M:\Movies\Dune (2021)\Dune.mkv");
        version.Parts[0].SizeDisplay.Should().Be("2,147,483,648 bytes (2 GiB)");
        version.Parts[0].Streams.Should().HaveCount(3);
        version.Parts[0].Streams[0].StreamTypeName.Should().Be("Video");
        version.Parts[0].Streams[0].Codec.Should().Be("hevc");
        version.Parts[0].Streams[1].StreamTypeName.Should().Be("Audio");
        version.Parts[0].Streams[1].Codec.Should().Be("eac3");
        version.Parts[0].Streams[1].Language.Should().Be("eng");
        version.Parts[0].Streams[1].Channels.Should().Be(6);
        version.Parts[0].Streams[2].StreamTypeName.Should().Be("Subtitle");
        version.Parts[0].Streams[2].Codec.Should().Be("srt");
        version.Parts[0].Streams[2].DisplayTitle.Should().Be("English (SRT)");
        dto.SubtitleSummary.Should().Be("English (SRT)");
        _factory.Plex.LastMetadataKey.Should().Be("1416");
    }

    [Fact]
    public async Task Metadata_maps_episode_confirmation_and_show_has_no_versions()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var episode = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/101");
        episode!.ConfirmationDisplay.Should().Be("The Wire - S01E01 - The Target");
        episode.ShowTitle.Should().Be("The Wire");
        episode.SeasonTitle.Should().Be("Season 1");
        episode.Versions.Should().ContainSingle();

        var show = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/5");
        show!.Type.Should().Be("show");
        show.CanDelete.Should().BeFalse();
        show.EpisodeCount.Should().Be(60);
        show.Versions.Should().BeEmpty();
    }

    [Fact]
    public async Task Metadata_missing_item_is_404()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/metadata/999");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("not_found");
    }

    [Fact]
    public async Task Thumb_streams_jpeg_from_our_origin()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/metadata/1416/thumb");
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        response.Headers.Location.Should().BeNull();
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Should().Equal(0xFF, 0xD8, 0xFF);
        _factory.Plex.LastThumbKey.Should().Be("1416");
    }

    [Fact]
    public async Task Thumb_missing_is_404_json()
    {
        _factory.Plex.ThumbError = new PlexClientException(PlexClientErrorKind.NotFound, "no thumb");
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            using var response = await client.GetAsync("/api/metadata/12/thumb");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            response.Headers.Location.Should().BeNull();
            (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("not_found");
        }
        finally
        {
            _factory.Plex.ThumbError = null;
        }
    }
}

public sealed class MediaPageTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public MediaPageTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_media_redirects_anonymous_to_login()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Media/1416");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Get_media_mounts_bundle()
    {
        var html = await GetAuthenticatedHtml("/Media/1416");
        html.Should().Contain("<title>Plex Management - Media</title>");
        html.Should().Contain("react-media-detail");
        html.Should().Contain("dist/mediaDetail.js");
        html.Should().Contain("data-rating-key=\"1416\"");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
    }

    [Fact]
    public async Task Get_media_index_is_not_a_rating_key()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/Media/Index");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Media_bundle_fetches_metadata_and_thumb()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/dist/mediaDetail.js");
        response.EnsureSuccessStatusCode();
        var js = await response.Content.ReadAsStringAsync();
        js.Should().Contain("/api/metadata/");
        js.Should().Contain("/thumb");
        js.Should().Contain("View File Info");
        js.Should().Contain("Plex server");
        js.Should().Contain("Codec");
        js.Should().Contain("Frame rate");
        js.Should().Contain("Subtitles");
        js.Should().NotContain("X-Plex-Token");
        js.Should().Contain("ConfirmDeleteModal");
    }

    private async Task<string> GetAuthenticatedHtml(string path)
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}

public sealed class MediaDetailMapperTests
{
    [Fact]
    public void Movie_can_delete_only_when_flag_on()
    {
        var movie = new PlexMetadataDetail { RatingKey = "1", Title = "Dune", Year = 2021, Type = "movie" };
        MediaDetailMapper.Map(movie, allowMediaDeletion: true, enableDelete: false).CanDelete.Should().BeFalse();
        MediaDetailMapper.Map(movie, allowMediaDeletion: true, enableDelete: true).CanDelete.Should().BeTrue();
        var show = new PlexMetadataDetail { RatingKey = "5", Title = "The Wire", Type = "show" };
        MediaDetailMapper.Map(show, allowMediaDeletion: true, enableDelete: true).CanDelete.Should().BeTrue();
        MediaDetailMapper.Map(show, allowMediaDeletion: true, enableDelete: false).CanDelete.Should().BeFalse();
        MediaDetailMapper.Map(show, allowMediaDeletion: true, enableDelete: true).Versions.Should().BeEmpty();
        var season = new PlexMetadataDetail { RatingKey = "12", Title = "Season 1", Type = "season" };
        MediaDetailMapper.Map(season, allowMediaDeletion: true, enableDelete: true).CanDelete.Should().BeTrue();
        MediaDetailMapper.Map(season, allowMediaDeletion: true, enableDelete: false).CanDelete.Should().BeFalse();
    }

    [Fact]
    public void Movie_maps_plex_detail_labels()
    {
        var movie = new PlexMetadataDetail
        {
            RatingKey = "1",
            Title = "Dune",
            Year = 2021,
            Type = "movie",
            DurationMs = 9_300_000,
            Summary = "Arrakis.",
            ContentRating = "PG-13",
            Director = [new() { Tag = "Denis Villeneuve" }],
            Genre = [new() { Tag = "Sci-Fi" }],
            Role = [new() { Tag = "Timothée Chalamet" }],
            Media =
            [
                new()
                {
                    VideoCodec = "hevc",
                    VideoResolution = "1080",
                    Part =
                    [
                        new()
                        {
                            Stream =
                            [
                                new() { StreamType = 1, Codec = "hevc", DisplayTitle = "4K HEVC", Selected = true },
                                new() { StreamType = 2, Codec = "eac3", Language = "eng", Channels = 6, DisplayTitle = "English", Selected = true },
                                new() { StreamType = 3, Codec = "srt", Language = "eng", DisplayTitle = "English (SRT)", Selected = true }
                            ]
                        }
                    ]
                }
            ]
        };

        var dto = MediaDetailMapper.Map(movie, allowMediaDeletion: true, enableDelete: true);
        dto.DurationLabel.Should().Be("2hr 35min");
        dto.Summary.Should().Be("Arrakis.");
        dto.ContentRating.Should().Be("PG-13");
        dto.Directors.Should().Equal("Denis Villeneuve");
        dto.Genres.Should().Equal("Sci-Fi");
        dto.Cast.Should().Equal("Timothée Chalamet");
        dto.VideoSummary.Should().Be("1080p (HEVC)");
        dto.AudioSummary.Should().Be("English");
        dto.SubtitleSummary.Should().Be("English (SRT)");
        dto.Versions[0].Parts[0].Streams[1].Codec.Should().Be("eac3");
        dto.Versions[0].Parts[0].Streams[1].Channels.Should().Be(6);
        dto.Versions[0].Parts[0].Streams[2].Codec.Should().Be("srt");
        dto.Versions[0].Parts[0].Streams[2].Language.Should().Be("eng");
    }
}
