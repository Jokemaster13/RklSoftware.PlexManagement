using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class CsrfSmokeTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public CsrfSmokeTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Post_csrf_smoke_without_token_returns_400_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.PostAsync("/api/csrf-smoke", new StringContent("{}", Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("csrf");
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("<html");
    }

    [Fact]
    public async Task Post_csrf_smoke_with_token_returns_ok()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var token = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/csrf-smoke")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", token);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("ok").GetBoolean().Should().BeTrue();
    }
}
