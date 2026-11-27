namespace RKLSoftware.PlexManagement.Core.Plex;

public enum PlexClientErrorKind
{
    Unauthorized,
    NotFound,
    DeleteFailed,
    Unreachable,
    Unexpected
}

public sealed class PlexClientException : Exception
{
    public PlexClientException(PlexClientErrorKind kind, string message, int? statusCode = null, Exception? inner = null)
        : base(message, inner)
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public PlexClientErrorKind Kind { get; }

    public int? StatusCode { get; }
}
