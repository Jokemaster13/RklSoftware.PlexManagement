namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class MovieListResponse
{
    public int Total { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
    public string SectionKey { get; set; } = "";
    public string SectionTitle { get; set; } = "";
    public IList<MovieListItemDto> Items { get; set; } = [];
}

public sealed class MovieListItemDto
{
    public string RatingKey { get; set; } = "";
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public int? Index { get; set; }
    public int? LeafCount { get; set; }
    public string? Type { get; set; }
    public string? Duration { get; set; }
    public string? ThumbUrl { get; set; }
    public string ConfirmationDisplay { get; set; } = "";
    public string? ParentRatingKey { get; set; }
    public string? ParentTitle { get; set; }
    public string? GrandparentRatingKey { get; set; }
    public string? GrandparentTitle { get; set; }
}
