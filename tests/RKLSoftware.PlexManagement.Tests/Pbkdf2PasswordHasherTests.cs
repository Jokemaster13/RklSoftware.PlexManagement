using FluentAssertions;
using RKLSoftware.PlexManagement.Services.Security;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_never_equals_plaintext()
    {
        const string password = "TestPass1!";
        var hash = _hasher.Hash(password);
        hash.Should().NotBe(password);
        hash.Should().StartWith($"{Pbkdf2PasswordHasher.Iterations}.");
        hash.Split('.').Should().HaveCount(3);
    }

    [Fact]
    public void Verify_accepts_matching_password()
    {
        const string password = "TestPass1!";
        var hash = _hasher.Hash(password);
        _hasher.Verify(password, hash).Should().BeTrue();
    }

    [Fact]
    public void Verify_rejects_wrong_password_and_malformed_hash()
    {
        var hash = _hasher.Hash("TestPass1!");
        _hasher.Verify("other-password", hash).Should().BeFalse();
        _hasher.Verify("TestPass1!", "not-a-hash").Should().BeFalse();
        _hasher.Verify("TestPass1!", "100000.%%%").Should().BeFalse();
        _hasher.Verify("", hash).Should().BeFalse();
        _hasher.Verify("TestPass1!", "").Should().BeFalse();
    }

    [Fact]
    public void Hash_uses_a_unique_salt()
    {
        const string password = "TestPass1!";
        _hasher.Hash(password).Should().NotBe(_hasher.Hash(password));
    }
}
