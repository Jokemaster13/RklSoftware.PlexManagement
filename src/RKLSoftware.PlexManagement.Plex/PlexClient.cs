using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Plex;

public sealed class PlexClient : IPlexClient
{
    private readonly HttpClient _http;
    private readonly PlexOptions _options;

    public PlexClient(HttpClient http, IOptions<PlexOptions> options)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<PlexIdentity> GetIdentityAsync(CancellationToken ct)
    {
        var container = await GetJsonAsync<PlexIdentityContainer>("/identity", _options.IdentityTimeoutSeconds, ct)
            .ConfigureAwait(false);
        return new PlexIdentity
        {
            MachineIdentifier = container.MachineIdentifier,
            Version = container.Version,
            Claimed = container.Claimed
        };
    }

    public async Task<PlexServerInfo> GetServerInfoAsync(CancellationToken ct)
    {
        var container = await GetJsonAsync<PlexServerInfoContainer>("/", _options.IdentityTimeoutSeconds, ct)
            .ConfigureAwait(false);
        return new PlexServerInfo
        {
            MachineIdentifier = container.MachineIdentifier,
            Version = container.Version,
            FriendlyName = container.FriendlyName,
            AllowMediaDeletion = container.AllowMediaDeletion
        };
    }

    public async Task<IReadOnlyList<PlexSection>> GetSectionsAsync(CancellationToken ct)
    {
        var container = await GetJsonAsync<PlexSectionsContainer>("/library/sections", _options.RequestTimeoutSeconds, ct)
            .ConfigureAwait(false);
        return container.Directory ?? [];
    }

    public async Task<PlexPagedResult<PlexMetadataSummary>> GetSectionItemsAsync(
        string sectionKey, PlexLibraryType type, int start, int size, string? titleQuery, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionKey);
        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        var path = $"/library/sections/{Uri.EscapeDataString(sectionKey)}/all?type={(int)type}";
        var query = titleQuery?.Trim();
        if (query is { Length: >= 2 })
        {
            path += "&title=" + Uri.EscapeDataString(query);
        }

        var container = await GetJsonAsync<PlexMetadataContainer>(
                path, _options.RequestTimeoutSeconds, ct, start, size)
            .ConfigureAwait(false);
        return ToPage(container);
    }

    public async Task<PlexPagedResult<PlexMetadataSummary>> GetRecentlyAddedAsync(
        PlexLibraryType type, int start, int size, CancellationToken ct, string? sectionKey = null)
    {
        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);
        var path = string.IsNullOrWhiteSpace(sectionKey)
            ? $"/library/recentlyAdded?type={(int)type}"
            : $"/library/sections/{Uri.EscapeDataString(sectionKey)}/all?type={(int)type}&sort=addedAt:desc";
        var container = await GetJsonAsync<PlexMetadataContainer>(
                path, _options.RequestTimeoutSeconds, ct, start, size)
            .ConfigureAwait(false);
        return ToPage(container);
    }

    public async Task<IReadOnlyList<PlexSessionItem>> GetSessionsAsync(CancellationToken ct)
    {
        var container = await GetJsonAsync<PlexSessionsContainer>(
                "/status/sessions", _options.RequestTimeoutSeconds, ct)
            .ConfigureAwait(false);
        return container.Metadata ?? [];
    }

    public async Task<IReadOnlyList<PlexActivityItem>> GetActivitiesAsync(CancellationToken ct)
    {
        try
        {
            var container = await GetJsonAsync<PlexActivitiesContainer>(
                    "/activities", _options.RequestTimeoutSeconds, ct)
                .ConfigureAwait(false);
            return container.Activity ?? [];
        }
        catch (PlexClientException ex) when (ex.Kind == PlexClientErrorKind.NotFound)
        {
            return [];
        }
    }

    public async Task<PlexPagedResult<PlexMetadataSummary>> GetChildrenAsync(
        string ratingKey, int start, int size, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);
        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        var path = $"/library/metadata/{Uri.EscapeDataString(ratingKey)}/children";
        var container = await GetJsonAsync<PlexMetadataContainer>(
                path, _options.RequestTimeoutSeconds, ct, start, size)
            .ConfigureAwait(false);
        return ToPage(container);
    }

    public async Task<PlexMetadataDetail> GetMetadataAsync(string ratingKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);
        var path = $"/library/metadata/{Uri.EscapeDataString(ratingKey)}";
        var container = await GetJsonAsync<PlexMetadataContainer>(path, _options.RequestTimeoutSeconds, ct)
            .ConfigureAwait(false);
        var item = container.Metadata?.FirstOrDefault();
        if (item is null)
        {
            throw new PlexClientException(PlexClientErrorKind.NotFound, "Plex item was not found.");
        }

        item.LibrarySectionId ??= container.LibrarySectionId;
        item.LibrarySectionTitle ??= container.LibrarySectionTitle;
        return item;
    }

    public Task DeleteMetadataAsync(string ratingKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);
        var path = $"/library/metadata/{Uri.EscapeDataString(ratingKey)}";
        return SendMutatingAsync(HttpMethod.Delete, path, ct);
    }

    public Task DeleteMediaAsync(string ratingKey, string mediaId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaId);
        var path =
            $"/library/metadata/{Uri.EscapeDataString(ratingKey)}/media/{Uri.EscapeDataString(mediaId)}";
        return SendMutatingAsync(HttpMethod.Delete, path, ct);
    }

    public async Task RefreshSectionAsync(string sectionKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionKey);
        var path = $"/library/sections/{Uri.EscapeDataString(sectionKey)}/refresh";

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.RequestTimeoutSeconds)));

        try
        {
            using var post = CreateRequest(HttpMethod.Post, path);
            using var postResponse = await _http.SendAsync(post, linked.Token).ConfigureAwait(false);
            if (postResponse.IsSuccessStatusCode)
            {
                return;
            }

            if (postResponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
            {
                using var get = CreateRequest(HttpMethod.Get, path);
                using var getResponse = await _http.SendAsync(get, linked.Token).ConfigureAwait(false);
                if (getResponse.IsSuccessStatusCode)
                {
                    return;
                }

                ThrowMutatingFailure(getResponse);
            }

            ThrowMutatingFailure(postResponse);
        }
        catch (PlexClientException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex request timed out.");
        }
        catch (HttpRequestException ex)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex is unreachable.", inner: ex);
        }
    }

    public Task EmptyTrashAsync(string sectionKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionKey);
        var path = $"/library/sections/{Uri.EscapeDataString(sectionKey)}/emptyTrash";
        return SendMutatingAsync(HttpMethod.Put, path, ct);
    }

    public async Task<PlexThumbStream> GetThumbAsync(string ratingKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);
        var item = await GetMetadataAsync(ratingKey, ct).ConfigureAwait(false);
        if (_http.BaseAddress is null
            || !PlexThumb.TryResolve(_http.BaseAddress, item.Thumb, out var target))
        {
            throw new PlexClientException(PlexClientErrorKind.NotFound, "Plex item has no thumb.");
        }

        var path = string.IsNullOrEmpty(target.Query) ? target.AbsolutePath : target.PathAndQuery;
        using var response = await SendGetAsync(path, _options.RequestTimeoutSeconds, ct, accept: "image/*")
            .ConfigureAwait(false);
        EnsureSuccess(response);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        var contentType = response.Content.Headers.ContentType?.MediaType;
        return new PlexThumbStream
        {
            Bytes = bytes,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType
        };
    }

    private static PlexPagedResult<PlexMetadataSummary> ToPage(PlexMetadataContainer container)
    {
        IReadOnlyList<PlexMetadataSummary> items = container.Metadata ?? [];
        var total = container.TotalSize > 0 ? container.TotalSize : container.Size;
        return new PlexPagedResult<PlexMetadataSummary>
        {
            Total = total,
            Start = container.Offset,
            Size = container.Size,
            Items = items
        };
    }

    private async Task<T> GetJsonAsync<T>(
        string path, int timeoutSeconds, CancellationToken ct, int? start = null, int? size = null)
        where T : class
    {
        using var response = await SendGetAsync(path, timeoutSeconds, ct, start, size).ConfigureAwait(false);
        EnsureSuccess(response);
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var envelope = await JsonSerializer.DeserializeAsync<PlexEnvelope<T>>(stream, PlexJson.Options, ct)
            .ConfigureAwait(false);
        if (envelope?.MediaContainer is null)
        {
            throw new PlexClientException(PlexClientErrorKind.Unexpected, "Plex response was missing MediaContainer.");
        }

        return envelope.MediaContainer;
    }

    private async Task SendMutatingAsync(HttpMethod method, string path, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.DeleteTimeoutSeconds)));

        try
        {
            using var request = CreateRequest(method, path);
            using var response = await _http.SendAsync(request, linked.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            ThrowMutatingFailure(response);
        }
        catch (PlexClientException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex request timed out.");
        }
        catch (HttpRequestException ex)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex is unreachable.", inner: ex);
        }
    }

    private async Task<HttpResponseMessage> SendGetAsync(
        string path, int timeoutSeconds, CancellationToken ct, int? start = null, int? size = null,
        string? accept = "application/json")
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)));

        try
        {
            return await GetWithRetry(() => CreateRequest(HttpMethod.Get, path, start, size, accept), linked.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex request timed out.");
        }
        catch (HttpRequestException ex)
        {
            throw new PlexClientException(PlexClientErrorKind.Unreachable, "Plex is unreachable.", inner: ex);
        }
    }

    private async Task<HttpResponseMessage> GetWithRetry(Func<HttpRequestMessage> create, CancellationToken ct)
    {
        try
        {
            var first = await _http.SendAsync(create(), ct).ConfigureAwait(false);
            if (first.StatusCode is not (HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable))
            {
                return first;
            }

            first.Dispose();
        }
        catch (HttpRequestException)
        {
            // One retry on transport failure.
        }

        return await _http.SendAsync(create(), ct).ConfigureAwait(false);
    }

    private static void ThrowMutatingFailure(HttpResponseMessage response)
    {
        var code = (int)response.StatusCode;
        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => PlexClientErrorKind.Unauthorized,
            HttpStatusCode.NotFound => PlexClientErrorKind.NotFound,
            _ => PlexClientErrorKind.DeleteFailed
        };
        var message = kind switch
        {
            PlexClientErrorKind.Unauthorized =>
                "Plex token rejected. Check the Token value in Plex configuration (user-secrets or Plex__Token).",
            PlexClientErrorKind.NotFound => "Plex item was not found.",
            _ => $"Plex could not delete this item. Logged status {code}."
        };
        throw new PlexClientException(kind, message, code);
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method, string path, int? start = null, int? size = null, string? accept = "application/json")
    {
        if (string.IsNullOrEmpty(path) || path[0] != '/')
        {
            throw new ArgumentException("Plex request paths must start with '/'.", nameof(path));
        }

        if (Uri.TryCreate(path, UriKind.Absolute, out _))
        {
            throw new ArgumentException("Plex request paths must be relative.", nameof(path));
        }

        var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrEmpty(_options.Token))
        {
            request.Headers.TryAddWithoutValidation("X-Plex-Token", _options.Token);
        }

        request.Headers.TryAddWithoutValidation("X-Plex-Client-Identifier", _options.ClientIdentifier);
        request.Headers.TryAddWithoutValidation(
            "X-Plex-Product",
            string.IsNullOrWhiteSpace(_options.ProductName) ? "RKL Plex Management" : _options.ProductName);
        request.Headers.TryAddWithoutValidation(
            "X-Plex-Version",
            typeof(PlexClient).Assembly.GetName().Version?.ToString() ?? "1.0.0");
        request.Headers.TryAddWithoutValidation("X-Plex-Platform", "Windows");
        if (!string.IsNullOrWhiteSpace(accept))
        {
            request.Headers.Accept.ParseAdd(accept);
        }
        if (start is int startValue)
        {
            request.Headers.TryAddWithoutValidation(
                "X-Plex-Container-Start", startValue.ToString(CultureInfo.InvariantCulture));
        }

        if (size is int sizeValue)
        {
            request.Headers.TryAddWithoutValidation(
                "X-Plex-Container-Size", sizeValue.ToString(CultureInfo.InvariantCulture));
        }

        return request;
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var code = (int)response.StatusCode;
        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => PlexClientErrorKind.Unauthorized,
            HttpStatusCode.NotFound => PlexClientErrorKind.NotFound,
            _ => PlexClientErrorKind.Unexpected
        };
        var message = kind switch
        {
            PlexClientErrorKind.Unauthorized =>
                "Plex token rejected. Check the Token value in Plex configuration (user-secrets or Plex__Token).",
            PlexClientErrorKind.NotFound => "Plex item was not found.",
            _ => $"Plex returned HTTP {code}."
        };
        throw new PlexClientException(kind, message, code);
    }
}
