namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class ActivityResponse
{
    public IList<SessionDto> Sessions { get; set; } = [];
    public IList<ServerActivityDto> Activities { get; set; } = [];
}

public sealed class SessionDto
{
    public string SessionKey { get; set; } = "";
    public string RatingKey { get; set; } = "";
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string? ShowTitle { get; set; }
    public string? UserTitle { get; set; }
    public string? PlayerTitle { get; set; }
    public string? PlayerProduct { get; set; }
    public string? State { get; set; }
    public string? Location { get; set; }
    public string Stream { get; set; } = "Direct play";
    public int? ProgressPercent { get; set; }
    public string? Position { get; set; }
    public string? Duration { get; set; }
    public string? ThumbUrl { get; set; }
}

public sealed class ServerActivityDto
{
    public string Uuid { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public string? Type { get; set; }
    public int? Progress { get; set; }
}
