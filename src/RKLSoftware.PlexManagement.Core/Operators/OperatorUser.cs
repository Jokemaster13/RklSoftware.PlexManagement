namespace RKLSoftware.PlexManagement.Core.Operators;

public sealed class OperatorUser
{
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LockoutUntilUtc { get; set; }
}
