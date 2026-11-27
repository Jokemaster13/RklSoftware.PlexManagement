using System.Net;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class LockoutTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public LockoutTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Fifth_failed_login_locks_the_account()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        string? token = null;
        for (var i = 0; i < 5; i++)
        {
            token = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/Account/Login");
            using var failed = await client.PostAsync(
                "/Account/Login",
                AuthTestHelpers.Form(_factory.SeedUsername, "wrong-password", token));
            failed.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var usersPath = Path.Combine(_factory.DataRoot, "users.json");
        using (var doc = JsonDocument.Parse(await File.ReadAllTextAsync(usersPath)))
        {
            var user = doc.RootElement.GetProperty("users")[0];
            user.GetProperty("failedAttempts").GetInt32().Should().Be(5);
            user.GetProperty("lockoutUntilUtc").ValueKind.Should().NotBe(JsonValueKind.Null);
        }

        token = await AuthTestHelpers.ReadAntiforgeryAsync(client, "/Account/Login");
        using var locked = await client.PostAsync(
            "/Account/Login",
            AuthTestHelpers.Form(_factory.SeedUsername, _factory.SeedPassword, token));
        locked.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await locked.Content.ReadAsStringAsync();
        html.Should().Contain("This account is locked");
    }
}
