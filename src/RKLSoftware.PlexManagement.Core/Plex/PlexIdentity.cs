namespace RKLSoftware.PlexManagement.Core.Plex;

public sealed class PlexIdentity
{
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public bool Claimed { get; set; }
}

public sealed class PlexServerInfo
{
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public string? FriendlyName { get; set; }
    public bool AllowMediaDeletion { get; set; }
}
