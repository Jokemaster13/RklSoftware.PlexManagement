namespace RKLSoftware.PlexManagement.Core.Plex;

public enum PlexLibraryType
{
    Movie = 1,
    Show = 2
}

public sealed class PlexPagedResult<T>
{
    public int Total { get; init; }
    public int Start { get; init; }
    public int Size { get; init; }
    public IReadOnlyList<T> Items { get; init; } = [];
}
