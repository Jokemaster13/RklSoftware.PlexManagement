using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class DeleteApiAuthTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public DeleteApiAuthTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_delete_is_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.PostAsync(
            "/api/metadata/1416/delete",
            new StringContent("""{"mode":"MediaAndMetadata"}""", Encoding.UTF8, "application/json"));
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
            "/api/metadata/1416/delete",
            new StringContent(
                """{"mode":"MediaAndMetadata","confirmationTitle":"Dune (2021)"}""",
                Encoding.UTF8,
                "application/json"));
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
        using var response = await PostDeleteAsync(client, "1416", new
        {
            mode = "MediaAndMetadata",
            confirmationTitle = "Dune (2021)"
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("delete_disabled");
        var jsonl = await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"));
        jsonl.Should().Contain("delete_disabled");
        jsonl.Should().Contain("\"success\":false");
    }

    internal static async Task<HttpResponseMessage> PostDeleteAsync(
        HttpClient client, string ratingKey, object body, string csrf)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/metadata/{ratingKey}/delete")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", csrf);
        return await client.SendAsync(request);
    }
}

public sealed class DeleteApiTests : IClassFixture<DeleteEnabledFactory>
{
    private readonly DeleteEnabledFactory _factory;

    public DeleteApiTests(DeleteEnabledFactory factory)
    {
        _factory = factory;
        _factory.Plex.ResetMutations();
    }

    [Fact]
    public async Task Omitted_mode_deletes_media_and_metadata()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(
            client, "1416", new { reason = (string?)null }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Plex.LastDeleteMetadataKey.Should().Be("1416");
        _factory.Plex.DeleteMediaCount.Should().Be(0);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("mode").GetString().Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Null_body_is_400_invalid_body()
    {
        var (client, csrf) = await LoginAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/metadata/1416/delete")
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", csrf);
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("invalid_body");
    }

    [Fact]
    public async Task Title_is_not_required_to_delete()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(
            client, "1416", new { mode = "MediaAndMetadata", confirmationTitle = "Wrong Title" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Plex.LastDeleteMetadataKey.Should().Be("1416");
    }

    [Fact]
    public async Task Season_delete_removes_media_and_metadata()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(
            client, "12", new { reason = (string?)null }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Plex.LastDeleteMetadataKey.Should().Be("12");
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("mode").GetString().Should().Be("MediaAndMetadata");
        payload.GetProperty("ratingKey").GetString().Should().Be("12");
    }

    [Fact]
    public async Task Show_delete_removes_media_and_metadata()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(
            client, "5", new { reason = (string?)null }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Plex.LastDeleteMetadataKey.Should().Be("5");
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("mode").GetString().Should().Be("MediaAndMetadata");
        payload.GetProperty("ratingKey").GetString().Should().Be("5");
    }

    [Fact]
    public async Task FromBody_populates_request_and_deletes_item()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(client, "1416", new
        {
            mode = "MediaAndMetadata",
            confirmationTitle = "Dune (2021)",
            reason = "Duplicate lower-quality rip"
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("ok").GetBoolean().Should().BeTrue();
        payload.GetProperty("mode").GetString().Should().Be("MediaAndMetadata");
        payload.GetProperty("ratingKey").GetString().Should().Be("1416");
        _factory.Plex.LastDeleteMetadataKey.Should().Be("1416");
        var jsonl = await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"));
        jsonl.Should().Contain("\"success\":true");
        jsonl.Should().Contain("Duplicate lower-quality rip");
        jsonl.Should().NotContain("test-token");
        jsonl.Should().NotContain("X-Plex-Token");
    }

    [Fact]
    public async Task Numeric_version_mode_still_deletes_media_and_metadata()
    {
        var (client, csrf) = await LoginAsync();
        using var response = await DeleteApiAuthTests.PostDeleteAsync(client, "1416", new
        {
            mode = 2,
            mediaId = "9"
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Plex.LastDeleteMetadataKey.Should().Be("1416");
        _factory.Plex.DeleteMediaCount.Should().Be(0);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("mode").GetString().Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Plex_delete_failure_returns_502_and_audits()
    {
        _factory.Plex.DeleteError = new PlexClientException(PlexClientErrorKind.DeleteFailed, "nope", 403);
        try
        {
            var (client, csrf) = await LoginAsync();
            using var response = await DeleteApiAuthTests.PostDeleteAsync(
                client, "1416", new { mode = "MediaAndMetadata", confirmationTitle = "Dune (2021)" }, csrf);
            response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("error").GetString().Should().Be("plex_delete_failed");
            body.GetProperty("plexStatusCode").GetInt32().Should().Be(403);
            (await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl")))
                .Should().Contain("plex_delete_failed");
        }
        finally
        {
            _factory.Plex.DeleteError = null;
        }
    }

    [Fact]
    public async Task CanDelete_is_true_when_flag_on()
    {
        var (client, _) = await LoginAsync();
        var dto = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/1416");
        dto!.CanDelete.Should().BeTrue();
        dto.AllowMediaDeletion.Should().BeTrue();
        var season = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/12");
        season!.Type.Should().Be("season");
        season.CanDelete.Should().BeTrue();
        var show = await client.GetFromJsonAsync<MediaDetailDto>("/api/metadata/5");
        show!.Type.Should().Be("show");
        show.CanDelete.Should().BeTrue();
    }

    private async Task<(HttpClient Client, string Csrf)> LoginAsync()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var csrf = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/");
        return (client, csrf);
    }
}

public sealed class DeleteEnabledFactory : ConfiguredStatusFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Features:EnableDelete"] = "true"
            });
        });
    }
}
