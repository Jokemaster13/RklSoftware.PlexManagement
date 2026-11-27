namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class PlexStatusDto
{
    public bool Configured { get; set; }
    public bool Reachable { get; set; }
    public bool TokenValid { get; set; }
    public bool AllowMediaDeletion { get; set; }
    public bool EnableDelete { get; set; }
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public string? BaseUrlHost { get; set; }
    public string? ServerName { get; set; }
    public string? Error { get; set; }
    public IList<LibraryDto> Libraries { get; set; } = [];
    public IList<MovieListItemDto> RecentlyAddedMovies { get; set; } = [];
    public IList<MovieListItemDto> RecentlyAddedShows { get; set; } = [];
}
