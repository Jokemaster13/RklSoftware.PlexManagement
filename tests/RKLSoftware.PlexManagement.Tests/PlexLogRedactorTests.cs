using FluentAssertions;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexLogRedactorTests
{
    [Fact]
    public void Redacts_header_and_query_tokens()
    {
        PlexLogRedactor.Redact("X-Plex-Token: secret-token-value extra")
            .Should().Be("X-Plex-Token: *** extra");
        PlexLogRedactor.Redact("GET /library?X-Plex-Token=secret-token-value")
            .Should().Be("GET /library?X-Plex-Token=***");
        PlexLogRedactor.Redact("https://host/a?Token=secret-token-value&foo=1")
            .Should().Be("https://host/a?Token=***&foo=1");
        PlexLogRedactor.Redact("Plex__Token=secret-token-value extra")
            .Should().Be("Plex__Token=*** extra");
        PlexLogRedactor.Redact("no secrets here").Should().Be("no secrets here");
    }
}
