using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class ShowsApiTests : IClassFixture<ConfiguredStatusFactory>
{
    private readonly ConfiguredStatusFactory _factory;

    public ShowsApiTests(ConfiguredStatusFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_shows_and_children_are_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var shows = await client.GetAsync("/api/shows?sectionKey=2");
        shows.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        shows.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(shows)).Should().Be("unauthenticated");

        using var children = await client.GetAsync("/api/metadata/5/children");
        children.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelpers.ReadErrorAsync(children)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Shows_page_maps_confirmation_leaf_count_and_type()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var payload = await client.GetFromJsonAsync<MovieListResponse>("/api/shows?sectionKey=2&start=0&size=50");
        payload.Should().NotBeNull();
        payload!.SectionKey.Should().Be("2");
        payload.SectionTitle.Should().Be("TV");
        payload.Total.Should().Be(1);
        payload.Items.Should().ContainSingle();
        payload.Items[0].RatingKey.Should().Be("5");
        payload.Items[0].ConfirmationDisplay.Should().Be("The Wire (2002)");
        payload.Items[0].LeafCount.Should().Be(60);
        payload.Items[0].Type.Should().Be("show");
        _factory.Plex.LastSectionItems.Should().NotBeNull();
        _factory.Plex.LastSectionItems!.Value.Type.Should().Be(PlexLibraryType.Show);
        _factory.Plex.LastSectionItems.Value.Start.Should().Be(0);
        _factory.Plex.LastSectionItems.Value.Size.Should().Be(50);
    }

    [Fact]
    public async Task Shows_forwards_title_query_and_clamps_paging()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/shows?sectionKey=2&start=-3&size=500&q=wire");
        response.EnsureSuccessStatusCode();
        _factory.Plex.LastSectionItems.Should().NotBeNull();
        _factory.Plex.LastSectionItems!.Value.SectionKey.Should().Be("2");
        _factory.Plex.LastSectionItems.Value.Type.Should().Be(PlexLibraryType.Show);
        _factory.Plex.LastSectionItems.Value.Start.Should().Be(0);
        _factory.Plex.LastSectionItems.Value.Size.Should().Be(100);
        _factory.Plex.LastSectionItems.Value.TitleQuery.Should().Be("wire");
    }

    [Fact]
    public async Task Shows_rejects_movie_section()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/shows?sectionKey=1");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("section_not_found");
    }

    [Fact]
    public async Task Shows_requires_section_key()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/shows");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("section_key_required");
    }

    [Fact]
    public async Task Children_maps_seasons()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var payload = await client.GetFromJsonAsync<ChildrenResponse>("/api/metadata/5/children?start=0&size=50");
        payload.Should().NotBeNull();
        payload!.Total.Should().Be(2);
        payload.Items.Should().HaveCount(2);
        payload.Items[0].RatingKey.Should().Be("12");
        payload.Items[0].Title.Should().Be("Season 1");
        payload.Items[0].Index.Should().Be(1);
        payload.Items[0].LeafCount.Should().Be(13);
        payload.Items[0].ParentTitle.Should().Be("The Wire");
        _factory.Plex.LastChildren.Should().NotBeNull();
        _factory.Plex.LastChildren!.Value.RatingKey.Should().Be("5");
        _factory.Plex.LastChildren.Value.Start.Should().Be(0);
        _factory.Plex.LastChildren.Value.Size.Should().Be(50);
    }

    [Fact]
    public async Task Children_maps_episodes_of_a_season()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var payload = await client.GetFromJsonAsync<ChildrenResponse>("/api/metadata/12/children");
        payload.Should().NotBeNull();
        payload!.Items.Should().HaveCount(2);
        payload.Items[0].RatingKey.Should().Be("101");
        payload.Items[0].Title.Should().Be("The Target");
        payload.Items[0].Duration.Should().Be("1:00:00");
        payload.Items[0].GrandparentTitle.Should().Be("The Wire");
        payload.Items[0].ThumbUrl.Should().Be("/api/metadata/101/thumb");
    }

    [Fact]
    public async Task Children_clamps_paging()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/api/metadata/5/children?start=-1&size=999");
        response.EnsureSuccessStatusCode();
        _factory.Plex.LastChildren.Should().NotBeNull();
        _factory.Plex.LastChildren!.Value.Start.Should().Be(0);
        _factory.Plex.LastChildren.Value.Size.Should().Be(100);
    }

    [Fact]
    public async Task Children_maps_not_found()
    {
        _factory.Plex.ChildrenError = new PlexClientException(PlexClientErrorKind.NotFound, "missing");
        try
        {
            var client = AuthTestHelpers.CreateClient(_factory);
            await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
            using var response = await client.GetAsync("/api/metadata/999/children");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("not_found");
        }
        finally
        {
            _factory.Plex.ChildrenError = null;
        }
    }
}

public sealed class ShowsPageTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public ShowsPageTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/Shows")]
    [InlineData("/Shows/Index")]
    [InlineData("/Shows/123")]
    [InlineData("/Shows/5/Season/12")]
    public async Task Show_pages_redirect_anonymous_to_login(string path)
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Get_shows_index_mounts_list_bundle()
    {
        var html = await GetAuthenticatedHtml("/Shows");
        html.Should().Contain("<title>Plex Management - Shows</title>");
        html.Should().Contain("react-shows");
        html.Should().Contain("dist/shows.js");
        html.Should().NotContain("react-show-detail");
        html.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Get_shows_index_action_is_not_a_rating_key()
    {
        var html = await GetAuthenticatedHtml("/Shows/Index");
        html.Should().Contain("react-shows");
        html.Should().Contain("dist/shows.js");
        html.Should().NotContain("react-show-detail");
        html.Should().NotContain("data-rating-key=\"Index\"");
    }

    [Fact]
    public async Task Get_shows_numeric_id_mounts_detail_bundle()
    {
        var html = await GetAuthenticatedHtml("/Shows/123");
        html.Should().Contain("<title>Plex Management - Show</title>");
        html.Should().Contain("react-show-detail");
        html.Should().Contain("dist/showDetail.js");
        html.Should().Contain("data-rating-key=\"123\"");
        html.Should().NotContain("react-shows\"");
        html.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Get_shows_slug_id_mounts_detail_bundle()
    {
        var html = await GetAuthenticatedHtml("/Shows/abc-xyz");
        html.Should().Contain("react-show-detail");
        html.Should().Contain("data-rating-key=\"abc-xyz\"");
    }

    [Fact]
    public async Task Get_show_season_mounts_season_bundle()
    {
        var html = await GetAuthenticatedHtml("/Shows/5/Season/12");
        html.Should().Contain("<title>Plex Management - Season</title>");
        html.Should().Contain("react-season-detail");
        html.Should().Contain("dist/seasonDetail.js");
        html.Should().Contain("data-show-key=\"5\"");
        html.Should().Contain("data-season-key=\"12\"");
        html.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Shows_bundle_fetches_libraries_and_shows()
    {
        var js = await GetScript("/dist/shows.js");
        js.Should().Contain("/api/libraries");
        js.Should().Contain("/api/shows");
        js.Should().Contain("/Shows/");
        js.Should().Contain("IntersectionObserver");
        js.Should().Contain("Loading more");
        js.Should().Contain("View File Info");
        js.Should().Contain("Remove show");
        js.Should().NotContain("Pagination");
        js.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Show_detail_bundle_fetches_children_and_season_links()
    {
        var js = await GetScript("/dist/showDetail.js");
        js.Should().Contain("/api/metadata/");
        js.Should().Contain("/children");
        js.Should().Contain("/Season/");
        js.Should().Contain("View File Info");
        js.Should().Contain("Remove season");
        js.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Season_detail_bundle_fetches_children_and_media_links()
    {
        var js = await GetScript("/dist/seasonDetail.js");
        js.Should().Contain("/api/metadata/");
        js.Should().Contain("/children");
        js.Should().Contain("/Media/");
        js.Should().Contain("ConfirmDeleteModal");
        js.Should().Contain("View File Info");
        js.Should().Contain("Remove episode");
        js.Should().Contain("Delete");
        js.Should().NotContain("X-Plex-Token");
    }

    private async Task<string> GetAuthenticatedHtml(string path)
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private async Task<string> GetScript(string path)
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
