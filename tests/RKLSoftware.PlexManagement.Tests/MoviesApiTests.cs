using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class MoviesApiTests : IClassFixture<ConfiguredStatusFactory>
{
    private readonly ConfiguredStatusFactory _factory;

    public MoviesApiTests(ConfiguredStatusFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_libraries_and_movies_are_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var libraries = await client.GetAsync("/api/libraries");
        libraries.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        libraries.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(libraries)).Should().Be("unauthenticated");

        using var movies = await client.GetAsync("/api/movies?sectionKey=1");
        movies.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelpers.ReadErrorAsync(movies)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Libraries_returns_movie_and_show_only()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var payload = await client.GetFromJsonAsync<LibrariesResponse>("/api/libraries");
        payload.Should().NotBeNull();
        payload!.Items.Select(i => i.Type).Should().BeEquivalentTo("movie", "show");
        payload.Items.Should().NotContain(i => i.Type == "artist");
    }

    [Fact]
    public async Task Movies_page_maps_confirmation_duration_and_pagination()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var payload = await client.GetFromJsonAsync<MovieListResponse>("/api/movies?sectionKey=1&start=0&size=50");
        payload.Should().NotBeNull();
        payload!.SectionKey.Should().Be("1");
        payload.SectionTitle.Should().Be("Movies");
        payload.Total.Should().Be(2);
        payload.Items.Should().HaveCount(2);
        payload.Items[0].RatingKey.Should().Be("1416");
        payload.Items[0].ConfirmationDisplay.Should().Be("Dune (2021)");
        payload.Items[0].Duration.Should().Be("2:35:00");
        payload.Items[0].ThumbUrl.Should().Be("/api/metadata/1416/thumb");
        _factory.Plex.LastSectionItems.Should().NotBeNull();
        _factory.Plex.LastSectionItems!.Value.Type.Should().Be(PlexLibraryType.Movie);
        _factory.Plex.LastSectionItems.Value.Start.Should().Be(0);
        _factory.Plex.LastSectionItems.Value.Size.Should().Be(50);
    }

    [Fact]
    public async Task Movies_forwards_title_query_and_clamps_paging()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/movies?sectionKey=1&start=-5&size=500&q=dune");
        response.EnsureSuccessStatusCode();
        _factory.Plex.LastSectionItems.Should().NotBeNull();
        _factory.Plex.LastSectionItems!.Value.SectionKey.Should().Be("1");
        _factory.Plex.LastSectionItems.Value.Type.Should().Be(PlexLibraryType.Movie);
        _factory.Plex.LastSectionItems.Value.Start.Should().Be(0);
        _factory.Plex.LastSectionItems.Value.Size.Should().Be(100);
        _factory.Plex.LastSectionItems.Value.TitleQuery.Should().Be("dune");
    }

    [Fact]
    public async Task Movies_rejects_show_section()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/movies?sectionKey=2");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("section_not_found");
    }

    [Fact]
    public async Task Movies_requires_section_key()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/movies");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("section_key_required");
    }

    [Fact]
    public async Task Movies_maps_unreachable_to_502()
    {
        _factory.Plex.SectionsError = new PlexClientException(PlexClientErrorKind.Unreachable, "down");
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            using var response = await client.GetAsync("/api/libraries");
            response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
            (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("plex_unreachable");
        }
        finally
        {
            _factory.Plex.SectionsError = null;
        }
    }
}

public sealed class MoviesPageTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public MoviesPageTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_movies_redirects_anonymous_to_login()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Movies");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Get_movies_mounts_bundle()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/Movies");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Movies</title>");
        html.Should().Contain("react-movies");
        html.Should().Contain("dist/movies.js");
        html.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Movies_bundle_fetches_libraries_and_movies()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/dist/movies.js");
        response.EnsureSuccessStatusCode();
        var js = await response.Content.ReadAsStringAsync();
        js.Should().Contain("/api/libraries");
        js.Should().Contain("/api/movies");
        js.Should().Contain("/Media/");
        js.Should().Contain("IntersectionObserver");
        js.Should().Contain("Loading more");
        js.Should().Contain("View File Info");
        js.Should().Contain("Remove movie");
        js.Should().NotContain("Pagination");
        js.Should().NotContain("X-Plex-Token");
    }
}
