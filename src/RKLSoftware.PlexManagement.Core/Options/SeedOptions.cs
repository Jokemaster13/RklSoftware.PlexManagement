namespace RKLSoftware.PlexManagement.Core.Options;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string Username { get; set; } = "admin";
    public string Password { get; set; } = "";
    public string FullName { get; set; } = "Administrator";
    public string Email { get; set; } = "admin@localhost";
}
