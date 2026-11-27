using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class EmptyTrashApiAuthTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public EmptyTrashApiAuthTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_empty_trash_is_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.PostAsync(
            "/api/libraries/1/empty-trash",
            new StringContent("""{"confirmationTitle":"Movies"}""", Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Csrf_missing_is_400_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.PostAsync(
            "/api/libraries/1/empty-trash",
            new StringContent("""{"confirmationTitle":"Movies"}""", Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("csrf");
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("<html");
    }

    [Fact]
    public async Task Delete_disabled_is_403_and_writes_audit()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var csrf = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/");
        using var response = await PostEmptyTrashAsync(client, "1", new { confirmationTitle = "Movies" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("delete_disabled");
        var jsonl = await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"));
        jsonl.Should().Contain("delete_disabled");
        jsonl.Should().Contain("\"action\":\"EmptyTrash\"");
        jsonl.Should().Contain("\"success\":false");
    }

    internal static async Task<HttpResponseMessage> PostEmptyTrashAsync(
        HttpClient client, string sectionKey, object body, string csrf)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/libraries/{sectionKey}/empty-trash")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", csrf);
        return await client.SendAsync(request);
    }
}

public sealed class EmptyTrashApiTests : IClassFixture<DeleteEnabledFactory>
{
    private readonly DeleteEnabledFactory _factory;

    public EmptyTrashApiTests(DeleteEnabledFactory factory)
    {
        _factory = factory;
        _factory.Plex.ResetMutations();
    }

    [Fact]
    public async Task Title_mismatch_is_400_and_skips_empty_trash()
    {
        var before = _factory.Plex.EmptyTrashCount;
        var (client, csrf) = await LoginAsync();
        using var response = await EmptyTrashApiAuthTests.PostEmptyTrashAsync(
            client, "1", new { confirmationTitle = "Wrong Library" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("confirmation_mismatch");
        _factory.Plex.EmptyTrashCount.Should().Be(before);
        (await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl")))
            .Should().Contain("confirmation_mismatch");
    }

    [Fact]
    public async Task Unknown_section_is_404()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await EmptyTrashApiAuthTests.PostEmptyTrashAsync(
            client, "99", new { confirmationTitle = "Movies" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("section_not_found");
        _factory.Plex.EmptyTrashCount.Should().Be(0);
    }

    [Fact]
    public async Task FromBody_empties_trash_and_audits()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await EmptyTrashApiAuthTests.PostEmptyTrashAsync(client, "1", new
        {
            confirmationTitle = "Movies",
            refreshFirst = false,
            reason = "Files already gone"
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("ok").GetBoolean().Should().BeTrue();
        payload.GetProperty("sectionKey").GetString().Should().Be("1");
        payload.GetProperty("refreshed").GetBoolean().Should().BeFalse();
        _factory.Plex.LastEmptyTrashKey.Should().Be("1");
        _factory.Plex.RefreshSectionCount.Should().Be(0);
        var jsonl = await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"));
        jsonl.Should().Contain("\"success\":true");
        jsonl.Should().Contain("\"action\":\"EmptyTrash\"");
        jsonl.Should().Contain("Files already gone");
        jsonl.Should().NotContain("test-token");
        jsonl.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Refresh_first_sets_refreshed_true()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await EmptyTrashApiAuthTests.PostEmptyTrashAsync(client, "1", new
        {
            confirmationTitle = "Movies",
            refreshFirst = true
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("refreshed").GetBoolean().Should().BeTrue();
        _factory.Plex.LastRefreshKey.Should().Be("1");
        _factory.Plex.LastEmptyTrashKey.Should().Be("1");
    }

    [Fact]
    public async Task Plex_empty_trash_failure_returns_502_and_audits()
    {
        _factory.Plex.EmptyTrashError = new PlexClientException(PlexClientErrorKind.DeleteFailed, "nope", 500);
        try
        {
            var (client, csrf) = await LoginAsync();
            using var response = await EmptyTrashApiAuthTests.PostEmptyTrashAsync(
                client, "1", new { confirmationTitle = "Movies" }, csrf);
            response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("error").GetString().Should().Be("plex_delete_failed");
            body.GetProperty("plexStatusCode").GetInt32().Should().Be(500);
            (await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl")))
                .Should().Contain("plex_delete_failed");
        }
        finally
        {
            _factory.Plex.EmptyTrashError = null;
        }
    }

    private async Task<(HttpClient Client, string Csrf)> LoginAsync()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var csrf = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/");
        return (client, csrf);
    }
}
