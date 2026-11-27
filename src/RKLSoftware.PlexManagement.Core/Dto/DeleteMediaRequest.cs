namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class DeleteMediaRequest
{
    public DeleteMode Mode { get; set; }
    public string? ConfirmationTitle { get; set; }
    public string? MediaId { get; set; }
    public string? Reason { get; set; }
}

public enum DeleteMode
{
    MediaAndMetadata = 1,
    MediaVersion = 2
}

public sealed class DeleteMediaResult
{
    public bool Ok { get; init; }
    public DeleteMode Mode { get; init; }
    public string RatingKey { get; init; } = "";

    public static DeleteMediaResult Succeeded(DeleteMode mode, string ratingKey)
        => new() { Ok = true, Mode = mode, RatingKey = ratingKey };
}

public sealed class EmptyTrashRequest
{
    public string? ConfirmationTitle { get; set; }
    public bool RefreshFirst { get; set; }
    public string? Reason { get; set; }
}

public sealed class EmptyTrashResult
{
    public bool Ok { get; init; }
    public string SectionKey { get; init; } = "";
    public bool Refreshed { get; init; }

    public static EmptyTrashResult Succeeded(string sectionKey, bool refreshed)
        => new() { Ok = true, SectionKey = sectionKey, Refreshed = refreshed };
}
