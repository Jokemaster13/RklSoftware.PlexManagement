namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class LibraryDto
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Type { get; set; } = "";
}

public sealed class LibrariesResponse
{
    public IList<LibraryDto> Items { get; set; } = [];
}
