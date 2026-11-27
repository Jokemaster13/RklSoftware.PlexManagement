using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Plex;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexClientTests
{
    private const string Token = "secret-token-value";

    [Fact]
    public async Task GetIdentity_uses_relative_identity_path_and_token_header()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"machineIdentifier":"abc","version":"1.40.0","claimed":true}}""")
        };
        var client = CreateClient(handler);

        var identity = await client.GetIdentityAsync(CancellationToken.None);

        identity.MachineIdentifier.Should().Be("abc");
        identity.Version.Should().Be("1.40.0");
        identity.Claimed.Should().BeTrue();
        handler.Requests.Should().ContainSingle();
        var request = handler.Requests[0];
        request.Method.Should().Be("GET");
        request.Uri.ToString().Should().Be("http://127.0.0.1:32400/identity");
        request.Token.Should().Be(Token);
        request.Uri.Query.Should().BeEmpty();
        request.Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task GetServerInfo_maps_allowMediaDeletion_on_200()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = req => req.RequestUri!.AbsolutePath == "/"
                ? ScriptedPlexHandler.Json(
                    """{"MediaContainer":{"machineIdentifier":"abc","version":"1.40.0","allowMediaDeletion":true}}""")
                : ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.NotFound)
        };
        var client = CreateClient(handler);

        var info = await client.GetServerInfoAsync(CancellationToken.None);

        info.AllowMediaDeletion.Should().BeTrue();
        info.MachineIdentifier.Should().Be("abc");
        handler.Requests[0].Uri.ToString().Should().Be("http://127.0.0.1:32400/");
        handler.Requests[0].Token.Should().Be(Token);
    }

    [Fact]
    public async Task GetServerInfo_maps_401_to_unauthorized()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"error":"401"}""", HttpStatusCode.Unauthorized)
        };
        var client = CreateClient(handler);

        var act = async () => await client.GetServerInfoAsync(CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.Unauthorized);
        ex.Which.StatusCode.Should().Be(401);
        ex.Which.Message.Should().NotContain(Token);
    }

    [Fact]
    public async Task GetSections_returns_directories()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json(
                """{"MediaContainer":{"size":2,"Directory":[{"key":1,"title":"Movies","type":"movie"},{"key":"2","title":"TV","type":"show"}]}}""")
        };
        var client = CreateClient(handler);

        var sections = await client.GetSectionsAsync(CancellationToken.None);

        sections.Should().HaveCount(2);
        sections[0].Key.Should().Be("1");
        sections[1].Key.Should().Be("2");
        handler.Requests[0].Uri.AbsolutePath.Should().Be("/library/sections");
    }

    [Fact]
    public async Task Transport_failure_is_unreachable()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => throw new HttpRequestException("connection refused")
        };
        var client = CreateClient(handler);

        var act = async () => await client.GetIdentityAsync(CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.Unreachable);
    }

    [Fact]
    public void Token_is_not_on_default_headers()
    {
        var handler = new ScriptedPlexHandler();
        using var http = new HttpClient(handler)
        {
            BaseAddress = PlexUrl.EnsureTrailingSlash(new Uri("http://127.0.0.1:32400"))
        };
        http.DefaultRequestHeaders.Contains("X-Plex-Token").Should().BeFalse();
        _ = new PlexClient(http, Options.Create(new PlexOptions { Token = Token, BaseUrl = "http://127.0.0.1:32400" }));
        http.DefaultRequestHeaders.Contains("X-Plex-Token").Should().BeFalse();
    }

    [Fact]
    public async Task DeleteMetadata_uses_path_token_header_and_does_not_retry()
    {
        var calls = 0;
        var handler = new ScriptedPlexHandler
        {
            Respond = _ =>
            {
                calls++;
                return ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.ServiceUnavailable);
            }
        };
        var client = CreateClient(handler);

        var act = async () => await client.DeleteMetadataAsync("1416", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.DeleteFailed);
        ex.Which.StatusCode.Should().Be(503);
        calls.Should().Be(1);
        handler.Requests.Should().ContainSingle();
        var request = handler.Requests[0];
        request.Method.Should().Be("DELETE");
        request.Uri.ToString().Should().Be("http://127.0.0.1:32400/library/metadata/1416");
        request.Token.Should().Be(Token);
        request.Uri.ToString().Should().NotContain(Token);
        request.Uri.Query.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteMedia_targets_media_id_without_retry()
    {
        var calls = 0;
        var handler = new ScriptedPlexHandler
        {
            Respond = _ =>
            {
                calls++;
                return ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.Forbidden);
            }
        };
        var client = CreateClient(handler);

        var act = async () => await client.DeleteMediaAsync("1416", "9", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.DeleteFailed);
        ex.Which.StatusCode.Should().Be(403);
        calls.Should().Be(1);
        handler.Requests[0].Method.Should().Be("DELETE");
        handler.Requests[0].Uri.ToString().Should().Be("http://127.0.0.1:32400/library/metadata/1416/media/9");
        handler.Requests[0].Token.Should().Be(Token);
    }

    [Fact]
    public async Task RefreshSection_posts_once_on_200()
    {
        var calls = 0;
        var handler = new ScriptedPlexHandler
        {
            Respond = _ =>
            {
                calls++;
                return ScriptedPlexHandler.Json("""{"MediaContainer":{}}""");
            }
        };
        var client = CreateClient(handler);
        await client.RefreshSectionAsync("1", CancellationToken.None);
        calls.Should().Be(1);
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Method.Should().Be("POST");
        handler.Requests[0].Uri.ToString().Should().Be("http://127.0.0.1:32400/library/sections/1/refresh");
        handler.Requests[0].Token.Should().Be(Token);
        handler.Requests[0].Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task RefreshSection_falls_back_to_get_on_405()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = req => req.Method == HttpMethod.Post
                ? ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.MethodNotAllowed)
                : ScriptedPlexHandler.Json("""{"MediaContainer":{}}""")
        };
        var client = CreateClient(handler);
        await client.RefreshSectionAsync("1", CancellationToken.None);
        handler.Requests.Should().HaveCount(2);
        handler.Requests[0].Method.Should().Be("POST");
        handler.Requests[1].Method.Should().Be("GET");
        handler.Requests[1].Uri.AbsolutePath.Should().Be("/library/sections/1/refresh");
        handler.Requests[1].Token.Should().Be(Token);
    }

    [Fact]
    public async Task RefreshSection_falls_back_to_get_on_404()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = req => req.Method == HttpMethod.Post
                ? ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.NotFound)
                : ScriptedPlexHandler.Json("""{"MediaContainer":{}}""")
        };
        var client = CreateClient(handler);
        await client.RefreshSectionAsync("2", CancellationToken.None);
        handler.Requests[0].Method.Should().Be("POST");
        handler.Requests[1].Method.Should().Be("GET");
        handler.Requests[1].Uri.AbsolutePath.Should().Be("/library/sections/2/refresh");
    }

    [Fact]
    public async Task EmptyTrash_puts_once_without_retry()
    {
        var calls = 0;
        var handler = new ScriptedPlexHandler
        {
            Respond = _ =>
            {
                calls++;
                return ScriptedPlexHandler.Json("""{"MediaContainer":{}}""", HttpStatusCode.ServiceUnavailable);
            }
        };
        var client = CreateClient(handler);

        var act = async () => await client.EmptyTrashAsync("1", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.DeleteFailed);
        ex.Which.StatusCode.Should().Be(503);
        calls.Should().Be(1);
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Method.Should().Be("PUT");
        handler.Requests[0].Uri.ToString().Should().Be("http://127.0.0.1:32400/library/sections/1/emptyTrash");
        handler.Requests[0].Token.Should().Be(Token);
        handler.Requests[0].Uri.ToString().Should().NotContain(Token);
    }

    [Fact]
    public async Task EmptyTrash_200_does_not_throw()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{}}""")
        };
        var client = CreateClient(handler);
        await client.EmptyTrashAsync("1", CancellationToken.None);
        handler.Requests.Should().ContainSingle(r => r.Method == "PUT");
    }

    [Fact]
    public async Task DeleteMetadata_200_does_not_throw()
    {
        var handler = new ScriptedPlexHandler
        {
            Respond = _ => ScriptedPlexHandler.Json("""{"MediaContainer":{}}""")
        };
        var client = CreateClient(handler);
        await client.DeleteMetadataAsync("1416", CancellationToken.None);
        handler.Requests.Should().ContainSingle(r => r.Method == "DELETE");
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
            IdentityTimeoutSeconds = 8,
            RequestTimeoutSeconds = 30
        }));
    }
}
