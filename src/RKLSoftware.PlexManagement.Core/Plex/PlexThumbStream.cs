namespace RKLSoftware.PlexManagement.Core.Plex;

public sealed class PlexThumbStream
{
    public byte[] Bytes { get; init; } = [];
    public string ContentType { get; init; } = "image/jpeg";
}
