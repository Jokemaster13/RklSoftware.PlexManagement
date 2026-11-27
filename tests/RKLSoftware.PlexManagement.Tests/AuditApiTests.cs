using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Dto;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class AuditApiTests : IClassFixture<PlexWebApplicationFactory>
{
    private readonly PlexWebApplicationFactory _factory;

    public AuditApiTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_audit_is_401_json()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/api/audit");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Location").Should().BeFalse();
        (await AuthTestHelpers.ReadErrorAsync(response)).Should().Be("unauthenticated");
    }

    [Fact]
    public async Task Anonymous_audit_page_redirects_to_login()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/Audit");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        AuthTestHelpers.LocationPath(response).Should().StartWith("/Account/Login");
    }

    [Fact]
    public async Task Empty_audit_file_returns_total_zero()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var dto = await client.GetFromJsonAsync<AuditListResponse>("/api/audit");
        dto.Should().NotBeNull();
        dto!.Total.Should().Be(0);
        dto.Start.Should().Be(0);
        dto.Size.Should().Be(0);
        dto.Items.Should().BeEmpty();

        var path = Path.Combine(_factory.DataRoot, "audit.jsonl");
        File.Exists(path).Should().BeTrue();
        (await File.ReadAllTextAsync(path)).Should().BeEmpty();
    }

    [Fact]
    public async Task Get_audit_does_not_append_rows()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var first = await client.GetAsync("/api/audit");
        first.EnsureSuccessStatusCode();
        using var second = await client.GetAsync("/api/audit");
        second.EnsureSuccessStatusCode();
        (await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"))).Should().BeEmpty();
    }

    [Fact]
    public async Task Audit_page_mounts_bundle_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        using var response = await client.GetAsync("/Audit");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Plex Management - Audit</title>");
        html.Should().Contain("react-audit");
        html.Should().Contain("dist/audit.js");
        html.Should().NotContain("X-Plex-Token");
        html.Should().NotContain("test-token");
    }

    [Fact]
    public async Task Audit_bundle_fetches_api_and_omits_token()
    {
        var client = AuthTestHelpers.CreateClient(_factory);
        using var response = await client.GetAsync("/dist/audit.js");
        response.EnsureSuccessStatusCode();
        var js = await response.Content.ReadAsStringAsync();
        js.Should().Contain("/api/audit");
        js.Should().NotContain("X-Plex-Token");
    }
}

public sealed class AuditPagingApiTests : IClassFixture<PlexWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonlOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly PlexWebApplicationFactory _factory;

    public AuditPagingApiTests(PlexWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Seeded_entries_page_newest_first()
    {
        await SeedAsync(
            Entry("old", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "Old"),
            Entry("mid", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), "Mid"),
            Entry("new", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), "New"));

        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var page = await client.GetFromJsonAsync<AuditListResponse>("/api/audit?start=0&size=2");
        page.Should().NotBeNull();
        page!.Total.Should().Be(3);
        page.Start.Should().Be(0);
        page.Size.Should().Be(2);
        page.Items.Select(i => i.Id).Should().Equal("new", "mid");
        page.Items[0].UserName.Should().Be("admin");
        page.Items[0].Title.Should().Be("New");

        var next = await client.GetFromJsonAsync<AuditListResponse>("/api/audit?start=2&size=2");
        next!.Items.Should().ContainSingle();
        next.Items[0].Id.Should().Be("old");
        next.Total.Should().Be(3);
    }

    [Fact]
    public async Task Invalid_lines_are_skipped()
    {
        Directory.CreateDirectory(_factory.DataRoot);
        var path = Path.Combine(_factory.DataRoot, "audit.jsonl");
        var good = JsonSerializer.Serialize(
            Entry("keep", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc), "Keep"),
            JsonlOptions);
        await File.WriteAllTextAsync(path, good + "\n\nnot-json\n{\"title\":\"no-id\"}\n");

        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var page = await client.GetFromJsonAsync<AuditListResponse>("/api/audit");
        page!.Total.Should().Be(1);
        page.Items.Should().ContainSingle(i => i.Id == "keep");
    }

    [Fact]
    public async Task Size_clamps_to_100_and_start_floors_at_zero()
    {
        var startAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var rows = Enumerable.Range(0, 120)
            .Select(i => Entry($"e{i:D3}", startAt.AddMinutes(i), $"Title {i}"))
            .ToArray();
        await SeedAsync(rows);

        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var page = await client.GetFromJsonAsync<AuditListResponse>("/api/audit?start=-5&size=500");
        page.Should().NotBeNull();
        page!.Total.Should().Be(120);
        page.Start.Should().Be(0);
        page.Size.Should().Be(100);
        page.Items.Should().HaveCount(100);
        page.Items[0].Id.Should().Be("e119");
        page.Items[99].Id.Should().Be("e020");
    }

    [Fact]
    public async Task Audit_jsonl_never_contains_a_token()
    {
        await SeedAsync(new DeleteAuditEntry
        {
            Id = "row",
            UtcTimestamp = new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc),
            Username = "admin",
            Action = "MediaAndMetadata",
            Title = "Dune (2021)",
            ErrorMessage = "failed without a token"
        });

        var client = AuthTestHelpers.CreateClient(_factory);
        await AuthTestHelpers.LoginAsync(client, _factory.SeedUsername, _factory.SeedPassword);
        var page = await client.GetFromJsonAsync<AuditListResponse>("/api/audit");
        page!.Items.Should().ContainSingle();
        page.Items[0].ErrorMessage.Should().Be("failed without a token");

        var jsonl = await File.ReadAllTextAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"));
        jsonl.Should().NotContain("X-Plex-Token");
        jsonl.Should().NotContain("test-token");
        jsonl.Should().NotContain("xr3W2tzWeNM_rTv1Hqvz");
    }

    private async Task SeedAsync(params DeleteAuditEntry[] entries)
    {
        Directory.CreateDirectory(_factory.DataRoot);
        var lines = entries.Select(e => JsonSerializer.Serialize(e, JsonlOptions));
        await File.WriteAllLinesAsync(Path.Combine(_factory.DataRoot, "audit.jsonl"), lines);
    }

    private static DeleteAuditEntry Entry(string id, DateTime utc, string title)
        => new()
        {
            Id = id,
            UtcTimestamp = utc,
            Username = "admin",
            FullName = "Administrator",
            Action = "MediaAndMetadata",
            RatingKey = "1416",
            Title = title,
            MediaType = "movie",
            Success = true
        };
}
