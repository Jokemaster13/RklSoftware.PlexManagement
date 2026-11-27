using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexSectionItemsTests
{
    private const string Token = "secret-token-value";

    [Fact]
    public async Task GetSectionItems_sends_type_and_container_headers()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"size":2,"totalSize":100,"offset":50,"Metadata":[{"ratingKey":1416,"title":"Dune","year":2021,"duration":9300000}]}}""")
        };
        var client = CreateClient(handler);

        var page = await client.GetSectionItemsAsync("1", PlexLibraryType.Movie, 50, 50, null, CancellationToken.None);

        page.Total.Should().Be(100);
        page.Start.Should().Be(50);
        page.Items.Should().ContainSingle();
        page.Items[0].RatingKey.Should().Be("1416");
        page.Items[0].Title.Should().Be("Dune");

        handler.Requests.Should().ContainSingle();
        var request = handler.Requests[0];
        request.Method.Should().Be("GET");
        request.Uri.AbsolutePath.Should().Be("/library/sections/1/all");
        request.Uri.Query.Should().Be("?type=1");
        request.ContainerStart.Should().Be("50");
        request.ContainerSize.Should().Be("50");
        request.Token.Should().Be(Token);
        request.Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task GetSectionItems_adds_title_only_for_two_or_more_characters()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{"size":0,"Metadata":[]}}""")
        };
        var client = CreateClient(handler);

        await client.GetSectionItemsAsync("1", PlexLibraryType.Movie, 0, 50, "a", CancellationToken.None);
        handler.Requests[0].Uri.Query.Should().Be("?type=1");

        await client.GetSectionItemsAsync("1", PlexLibraryType.Movie, 0, 50, "  dune  ", CancellationToken.None);
        handler.Requests[1].Uri.Query.Should().Be("?type=1&title=dune");
        handler.Requests[1].ContainerStart.Should().Be("0");
        handler.Requests[1].ContainerSize.Should().Be("50");
    }

    [Fact]
    public async Task GetSectionItems_clamps_size_to_100()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{"size":0}}""")
        };
        var client = CreateClient(handler);

        await client.GetSectionItemsAsync("1", PlexLibraryType.Movie, -10, 500, null, CancellationToken.None);

        handler.Requests[0].ContainerStart.Should().Be("0");
        handler.Requests[0].ContainerSize.Should().Be("100");
    }

    [Fact]
    public async Task GetSectionItems_uses_show_type_2()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{"size":0}}""")
        };
        var client = CreateClient(handler);

        await client.GetSectionItemsAsync("2", PlexLibraryType.Show, 0, 50, null, CancellationToken.None);

        handler.Requests[0].Uri.ToString().Should().Be("http://127.0.0.1:32400/library/sections/2/all?type=2");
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
