namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class AuditListResponse
{
    public int Total { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
    public IList<AuditRowDto> Items { get; set; } = [];
}

public sealed class AuditRowDto
{
    public string Id { get; set; } = "";
    public DateTime UtcTimestamp { get; set; }
    public string UserName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Action { get; set; } = "";
    public string RatingKey { get; set; } = "";
    public string Title { get; set; } = "";
    public string MediaType { get; set; } = "";
    public bool Success { get; set; }
    public int? PlexStatusCode { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Reason { get; set; }
}
