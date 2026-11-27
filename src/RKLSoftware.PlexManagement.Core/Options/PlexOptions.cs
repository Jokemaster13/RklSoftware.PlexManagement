namespace RKLSoftware.PlexManagement.Core.Options;

public sealed class PlexOptions
{
    public const string SectionName = "Plex";

    public string BaseUrl { get; set; } = "";
    public string Token { get; set; } = "";
    public string ClientIdentifier { get; set; } = "rkl-plex-management";
    public string ProductName { get; set; } = "RKL Plex Management";
    public int RequestTimeoutSeconds { get; set; } = 30;
    public int IdentityTimeoutSeconds { get; set; } = 8;
    public int DeleteTimeoutSeconds { get; set; } = 60;
    public int HttpClientCeilingSeconds { get; set; } = 90;
    public int PageSize { get; set; } = 50;

    public override string ToString()
        => $"PlexOptions {{ BaseUrl = {BaseUrl}, Token = (redacted) }}";
}
