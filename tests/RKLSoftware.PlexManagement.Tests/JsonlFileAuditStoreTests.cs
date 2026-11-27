using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Services.Audit;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class JsonlFileAuditStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "plexmgmt-audit-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task EnsureFile_creates_empty_audit_jsonl()
    {
        var store = CreateStore();
        var path = Path.Combine(_root, "audit.jsonl");
        File.Exists(path).Should().BeFalse();
        await store.EnsureFileAsync();
        File.Exists(path).Should().BeTrue();
        (await File.ReadAllTextAsync(path)).Should().BeEmpty();
        await store.EnsureFileAsync();
        (await File.ReadAllTextAsync(path)).Should().BeEmpty();
    }

    [Fact]
    public async Task List_on_missing_file_creates_empty_and_returns_none()
    {
        var store = CreateStore();
        var (total, items) = await store.ListAsync(0, 50);
        total.Should().Be(0);
        items.Should().BeEmpty();
        File.Exists(Path.Combine(_root, "audit.jsonl")).Should().BeTrue();
    }

    [Fact]
    public async Task List_returns_newest_first_and_pages()
    {
        var store = CreateStore();
        await store.AppendAsync(Entry("old", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "Old Title"));
        await store.AppendAsync(Entry("mid", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), "Mid Title"));
        await store.AppendAsync(Entry("new", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), "New Title"));

        var (total, first) = await store.ListAsync(0, 2);
        total.Should().Be(3);
        first.Select(e => e.Id).Should().Equal("new", "mid");
        first[0].Title.Should().Be("New Title");

        var (_, second) = await store.ListAsync(2, 2);
        second.Should().ContainSingle();
        second[0].Id.Should().Be("old");
    }

    [Fact]
    public async Task List_skips_invalid_and_blank_lines()
    {
        var store = CreateStore();
        await store.EnsureFileAsync();
        var path = Path.Combine(_root, "audit.jsonl");
        var good = JsonSerializer.Serialize(Entry("keep", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc), "Keep"));
        await File.WriteAllTextAsync(path, good + "\n\nnot-json\n{\"title\":\"no-id\"}\n");

        var (total, items) = await store.ListAsync(0, 50);
        total.Should().Be(1);
        items.Should().ContainSingle(e => e.Id == "keep");
    }

    [Fact]
    public async Task List_clamps_size_to_100()
    {
        var store = CreateStore();
        var startAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 120; i++)
        {
            await store.AppendAsync(Entry($"e{i:D3}", startAt.AddMinutes(i), $"Title {i}"));
        }

        var (total, items) = await store.ListAsync(-10, 500);
        total.Should().Be(120);
        items.Should().HaveCount(100);
        items[0].Id.Should().Be("e119");
        items[99].Id.Should().Be("e020");
    }

    [Fact]
    public async Task Append_sanitizes_token_values_and_never_writes_them()
    {
        var store = CreateStore();
        await store.AppendAsync(new DeleteAuditEntry
        {
            Id = "secret-row",
            UtcTimestamp = new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc),
            Username = "admin",
            Action = "MediaAndMetadata",
            Title = "Dune (2021)",
            ErrorMessage = "Plex failed X-Plex-Token: super-secret extra",
            Reason = "https://host/a?Token=super-secret&foo=1",
            FilePaths = ["X-Plex-Token=super-secret"]
        });

        var jsonl = await File.ReadAllTextAsync(Path.Combine(_root, "audit.jsonl"));
        jsonl.Should().NotContain("super-secret");
        jsonl.Should().Contain("X-Plex-Token: ***");
        jsonl.Should().Contain("Token=***");

        var (_, items) = await store.ListAsync(0, 10);
        items.Should().ContainSingle();
        items[0].ErrorMessage.Should().Be("Plex failed X-Plex-Token: *** extra");
        items[0].Reason.Should().Be("https://host/a?Token=***&foo=1");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private JsonlFileAuditStore CreateStore()
        => new(Options.Create(new DataOptions { Root = _root }), new StubHostEnvironment());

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

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
