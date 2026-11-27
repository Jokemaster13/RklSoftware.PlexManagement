using FluentAssertions;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexUrlTests
{
    [Fact]
    public void Trailing_slash_plus_identity_keeps_host_and_port()
    {
        var baseAddress = PlexUrl.EnsureTrailingSlash(new Uri("http://127.0.0.1:32400"));
        baseAddress.ToString().Should().Be("http://127.0.0.1:32400/");
        new Uri(baseAddress, "/identity").Should().Be(new Uri("http://127.0.0.1:32400/identity"));
        new Uri(baseAddress, "/").Should().Be(new Uri("http://127.0.0.1:32400/"));
    }
}
