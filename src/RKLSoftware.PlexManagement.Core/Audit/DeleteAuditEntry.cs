namespace RKLSoftware.PlexManagement.Core.Audit;

public sealed class DeleteAuditEntry
{
    public string Id { get; set; } = "";
    public DateTime UtcTimestamp { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? ClientIp { get; set; }
    public string Action { get; set; } = "";
    public string RatingKey { get; set; } = "";
    public string? MediaId { get; set; }
    public string Title { get; set; } = "";
    public string MediaType { get; set; } = "";
    public string? LibrarySectionId { get; set; }
    public IList<string> FilePaths { get; set; } = [];
    public string? Reason { get; set; }
    public bool Success { get; set; }
    public int? PlexStatusCode { get; set; }
    public string? ErrorMessage { get; set; }
}
