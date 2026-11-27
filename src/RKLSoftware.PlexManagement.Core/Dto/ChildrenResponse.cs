namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class ChildrenResponse
{
    public int Total { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
    public IList<MovieListItemDto> Items { get; set; } = [];
}
