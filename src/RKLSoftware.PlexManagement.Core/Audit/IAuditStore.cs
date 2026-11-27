namespace RKLSoftware.PlexManagement.Core.Audit;

public interface IAuditStore
{
    Task EnsureFileAsync(CancellationToken cancellationToken = default);
    Task AppendAsync(DeleteAuditEntry entry, CancellationToken cancellationToken = default);
    Task<(int Total, IReadOnlyList<DeleteAuditEntry> Items)> ListAsync(
        int start, int size, CancellationToken cancellationToken = default);
}
