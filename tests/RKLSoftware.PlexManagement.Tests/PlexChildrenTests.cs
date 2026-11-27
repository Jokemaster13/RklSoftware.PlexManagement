using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexChildrenTests
{
    private const string Token = "secret-token-value";

    [Fact]
    public async Task GetChildren_sends_metadata_children_path_and_container_headers()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"size":2,"totalSize":5,"offset":0,"Metadata":[{"ratingKey":12,"title":"Season 1","index":1,"leafCount":13,"type":"season"}]}}""")
        };
        var client = CreateClient(handler);

        var page = await client.GetChildrenAsync("5", 0, 50, CancellationToken.None);

        page.Total.Should().Be(5);
        page.Items.Should().ContainSingle();
        page.Items[0].RatingKey.Should().Be("12");
        page.Items[0].Title.Should().Be("Season 1");
        page.Items[0].Index.Should().Be(1);
        page.Items[0].LeafCount.Should().Be(13);

        handler.Requests.Should().ContainSingle();
        var request = handler.Requests[0];
        request.Method.Should().Be("GET");
        request.Uri.AbsolutePath.Should().Be("/library/metadata/5/children");
        request.Uri.Query.Should().BeEmpty();
        request.ContainerStart.Should().Be("0");
        request.ContainerSize.Should().Be("50");
        request.Token.Should().Be(Token);
        request.Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task GetChildren_clamps_size_and_escapes_rating_key()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{"size":0}}""")
        };
        var client = CreateClient(handler);

        await client.GetChildrenAsync("abc xyz", -4, 400, CancellationToken.None);

        handler.Requests[0].Uri.AbsolutePath.Should().Be("/library/metadata/abc%20xyz/children");
        handler.Requests[0].ContainerStart.Should().Be("0");
        handler.Requests[0].ContainerSize.Should().Be("100");
    }

    [Fact]
    public async Task GetChildren_maps_404()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"error":"not found"}""", HttpStatusCode.NotFound)
        };
        var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<PlexClientException>(
            () => client.GetChildrenAsync("999", 0, 50, CancellationToken.None));
        ex.Kind.Should().Be(PlexClientErrorKind.NotFound);
    }

    private static PlexClient CreateClient(ScriptedPlexHandler handler)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = PlexUrl.EnsureTrailingSlash(new Uri("http://127.0.0.1:32400"))
        };
        return new PlexClient(http, Options.Create(new PlexOptions
        {
            BaseUrl = "http://127.0.0.1:32400",
            Token = Token,
            RequestTimeoutSeconds = 30
        }));
    }
}
