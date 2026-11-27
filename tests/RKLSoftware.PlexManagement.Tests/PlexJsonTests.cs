using System.Text.Json;
using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexJsonTests
{
    [Fact]
    public void Numeric_media_id_deserializes_to_string()
    {
        var media = JsonSerializer.Deserialize<PlexMedia>("""{"id":12345,"width":1920}""", PlexJson.Options);
        media.Should().NotBeNull();
        media!.Id.Should().Be("12345");
        media.Width.Should().Be(1920);
    }

    [Fact]
    public void String_media_id_deserializes()
    {
        var media = JsonSerializer.Deserialize<PlexMedia>("""{"id":"abc-9"}""", PlexJson.Options);
        media.Should().NotBeNull();
        media!.Id.Should().Be("abc-9");
    }

    [Fact]
    public void Envelope_keeps_plex_property_names()
    {
        var envelope = JsonSerializer.Deserialize<PlexEnvelope<PlexServerInfoContainer>>(
            """{"MediaContainer":{"allowMediaDeletion":true,"machineIdentifier":"m1"}}""",
            PlexJson.Options);
        envelope.Should().NotBeNull();
        envelope!.MediaContainer.Should().NotBeNull();
        envelope.MediaContainer!.AllowMediaDeletion.Should().BeTrue();
        envelope.MediaContainer.MachineIdentifier.Should().Be("m1");
    }
}
