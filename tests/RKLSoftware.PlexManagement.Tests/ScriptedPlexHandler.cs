using System.Net;
using System.Text;

namespace RKLSoftware.PlexManagement.Tests;

internal sealed class ScriptedPlexHandler : HttpMessageHandler
{
    public List<(string Method, Uri Uri, string? Token, string? ContainerStart, string? ContainerSize)> Requests { get; } = [];

    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.OK);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.TryGetValues("X-Plex-Token", out var tokens);
        request.Headers.TryGetValues("X-Plex-Container-Start", out var starts);
        request.Headers.TryGetValues("X-Plex-Container-Size", out var sizes);
        Requests.Add((
            request.Method.Method,
            request.RequestUri!,
            tokens?.FirstOrDefault(),
            starts?.FirstOrDefault(),
            sizes?.FirstOrDefault()));
        return Task.FromResult(Respond(request));
    }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    public static HttpResponseMessage Bytes(byte[] body, string contentType = "image/jpeg")
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(body)
        };
        response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return response;
    }
}
