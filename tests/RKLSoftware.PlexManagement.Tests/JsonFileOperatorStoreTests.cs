using FluentAssertions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Services.Operators;
using RKLSoftware.PlexManagement.Services.Security;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class JsonFileOperatorStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "plexmgmt-store-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task CreateUser_stores_a_hash_not_plaintext()
    {
        var store = CreateStore(new SeedOptions());
        var user = store.CreateUser("alice", "Password1", "Alice Example", "alice@local");
        user.PasswordHash.Should().NotBe("Password1");
        user.PasswordHash.Should().StartWith($"{Pbkdf2PasswordHasher.Iterations}.");
        await store.AddAsync(user);
        var loaded = await store.FindByUsernameAsync("ALICE");
        loaded.Should().NotBeNull();
        loaded!.FullName.Should().Be("Alice Example");
        File.ReadAllText(Path.Combine(_root, "users.json")).Should().NotContain("Password1");
    }

    [Fact]
    public async Task EnsureSeeded_writes_one_user_when_password_is_set()
    {
        var store = CreateStore(new SeedOptions
        {
            Username = "admin",
            Password = "SeedPass1",
            FullName = "Administrator",
            Email = "admin@localhost"
        });
        await store.EnsureSeededAsync();
        await store.EnsureSeededAsync();
        (await store.HasAnyUsersAsync()).Should().BeTrue();
        var users = await File.ReadAllTextAsync(Path.Combine(_root, "users.json"));
        users.Should().Contain("\"username\": \"admin\"");
        users.Split("\"username\"", StringSplitOptions.None).Length.Should().Be(2);
    }

    [Fact]
    public async Task EnsureSeeded_skips_when_password_is_empty()
    {
        var store = CreateStore(new SeedOptions { Password = "" });
        await store.EnsureSeededAsync();
        (await store.HasAnyUsersAsync()).Should().BeFalse();
        File.Exists(Path.Combine(_root, "users.json")).Should().BeFalse();
    }

    [Fact]
    public async Task Add_rejects_duplicate_username()
    {
        var store = CreateStore(new SeedOptions());
        await store.AddAsync(store.CreateUser("alice", "Password1", "Alice", "a@local"));
        var act = async () => await store.AddAsync(store.CreateUser("Alice", "Password1", "Alice 2", "b@local"));
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private JsonFileOperatorStore CreateStore(SeedOptions seed)
        => new(
            Options.Create(new DataOptions { Root = _root }),
            Options.Create(seed),
            new Pbkdf2PasswordHasher(),
            new StubHostEnvironment());

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
