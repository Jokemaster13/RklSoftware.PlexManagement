using System.Text.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Services.Security;
using RKLSoftware.PlexManagement.Tools;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class OperatorToolTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "plexmgmt-tool-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Add_user_writes_hashed_password()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var code = await OperatorTool.RunAsync(
            ["add-user", "--user", "alice", "--password", "Password1", "--full-name", "Alice Example", "--email", "alice@local", "--data-root", _root],
            stdout,
            stderr);
        code.Should().Be(0);
        stdout.ToString().Should().Contain("Added user 'alice'");
        var json = await File.ReadAllTextAsync(Path.Combine(_root, "users.json"));
        json.Should().NotContain("Password1");
        json.Should().Contain("alice@local");
        json.Should().Contain($"{Pbkdf2PasswordHasher.Iterations}.");
    }

    [Fact]
    public async Task Reset_password_replaces_hash()
    {
        await OperatorTool.RunAsync(
            ["add-user", "--user", "alice", "--password", "Password1", "--full-name", "Alice", "--email", "a@local", "--data-root", _root],
            new StringWriter(),
            new StringWriter());
        var before = await File.ReadAllTextAsync(Path.Combine(_root, "users.json"));
        var stdout = new StringWriter();
        var code = await OperatorTool.RunAsync(
            ["reset-password", "--user", "alice", "--password", "Password2", "--data-root", _root],
            stdout,
            new StringWriter());
        code.Should().Be(0);
        stdout.ToString().Should().Contain("Reset password for 'alice'");
        var after = await File.ReadAllTextAsync(Path.Combine(_root, "users.json"));
        after.Should().NotBe(before);
        after.Should().NotContain("Password2");
        new Pbkdf2PasswordHasher().Verify("Password2", ExtractHash(after)).Should().BeTrue();
    }

    [Fact]
    public async Task Add_user_rejects_short_password()
    {
        var stderr = new StringWriter();
        var code = await OperatorTool.RunAsync(
            ["add-user", "--user", "alice", "--password", "short", "--full-name", "Alice", "--email", "a@local", "--data-root", _root],
            new StringWriter(),
            stderr);
        code.Should().Be(1);
        stderr.ToString().Should().Contain("at least 8 characters");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static string ExtractHash(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("users")[0].GetProperty("passwordHash").GetString()
            ?? throw new InvalidOperationException("users.json was missing passwordHash.");
    }
}
