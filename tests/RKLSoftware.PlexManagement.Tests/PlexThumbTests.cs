using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexThumbTests
{
    private static readonly Uri BaseAddress = PlexUrl.EnsureTrailingSlash(new Uri("http://127.0.0.1:32400"));
    private const string Token = "secret-token-value";

    [Fact]
    public void Resolve_accepts_relative_library_thumb()
    {
        PlexThumb.TryResolve(BaseAddress, "/library/metadata/1416/thumb", out var target).Should().BeTrue();
        target.Should().Be(new Uri("http://127.0.0.1:32400/library/metadata/1416/thumb"));
    }

    [Fact]
    public void Resolve_accepts_same_host_absolute_thumb()
    {
        PlexThumb.TryResolve(BaseAddress, "http://127.0.0.1:32400/library/metadata/1416/thumb", out var target)
            .Should().BeTrue();
        target.AbsolutePath.Should().Be("/library/metadata/1416/thumb");
    }

    [Theory]
    [InlineData("https://evil.example/library/metadata/1416/thumb")]
    [InlineData("http://127.0.0.1:32401/library/metadata/1416/thumb")]
    [InlineData("/identity")]
    [InlineData("/library/metadata/../secret")]
    [InlineData("ftp://127.0.0.1:32400/library/metadata/1416/thumb")]
    [InlineData("")]
    [InlineData(null)]
    public void Resolve_rejects_off_host_and_unsafe_thumbs(string? thumb)
    {
        PlexThumb.TryResolve(BaseAddress, thumb, out _).Should().BeFalse();
    }

    [Fact]
    public async Task GetThumb_fetches_relative_thumb_with_token_header()
    {
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF };
        var handler = new ScriptedPlexHandler
        {
            Respond = req => req.RequestUri!.AbsolutePath == "/library/metadata/1416/thumb"
                ? ScriptedPlexHandler.Bytes(jpeg)
                : ScriptedPlexHandler.Json(
                    """{"MediaContainer":{"Metadata":[{"ratingKey":1416,"title":"Dune","type":"movie","thumb":"/library/metadata/1416/thumb"}]}}""")
        };
        var client = CreateClient(handler);

        var thumb = await client.GetThumbAsync("1416", CancellationToken.None);

        thumb.Bytes.Should().Equal(jpeg);
        thumb.ContentType.Should().Be("image/jpeg");
        handler.Requests.Should().HaveCount(2);
        handler.Requests[0].Uri.AbsolutePath.Should().Be("/library/metadata/1416");
        handler.Requests[1].Uri.AbsolutePath.Should().Be("/library/metadata/1416/thumb");
        handler.Requests[1].Token.Should().Be(Token);
        handler.Requests[1].Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task GetThumb_rejects_absolute_off_host_thumb_without_fetching_it()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"Metadata":[{"ratingKey":1416,"thumb":"https://evil.example/library/metadata/1416/thumb"}]}}""")
        };
        var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<PlexClientException>(
            () => client.GetThumbAsync("1416", CancellationToken.None));
        ex.Kind.Should().Be(PlexClientErrorKind.NotFound);
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Uri.AbsolutePath.Should().Be("/library/metadata/1416");
        handler.Requests.Should().NotContain(r => r.Uri.Host == "evil.example");
    }

    [Fact]
    public async Task GetMetadata_uses_library_metadata_path()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"librarySectionTitle":"Movies","Metadata":[{"ratingKey":1416,"title":"Dune","type":"movie","Media":[{"id":9,"Part":[{"id":11,"file":"M:\\Dune.mkv"}]}]}]}}""")
        };
        var client = CreateClient(handler);

        var item = await client.GetMetadataAsync("1416", CancellationToken.None);

        item.Title.Should().Be("Dune");
        item.Media.Should().ContainSingle();
        item.Media![0].Id.Should().Be("9");
        item.Media[0].Part![0].File.Should().Be(@"M:\Dune.mkv");
        item.LibrarySectionTitle.Should().Be("Movies");
        handler.Requests[0].Uri.AbsolutePath.Should().Be("/library/metadata/1416");
        handler.Requests[0].Token.Should().Be(Token);
        handler.Requests[0].Uri.ToString().Should().NotContain(Token);
    }

    private static PlexClient CreateClient(ScriptedPlexHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = BaseAddress };
        return new PlexClient(http, Options.Create(new PlexOptions
        {
            BaseUrl = "http://127.0.0.1:32400",
            Token = Token,
            RequestTimeoutSeconds = 30
        }));
    }
}
