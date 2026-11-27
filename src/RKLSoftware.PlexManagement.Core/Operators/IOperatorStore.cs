namespace RKLSoftware.PlexManagement.Core.Operators;

public interface IOperatorStore
{
    Task EnsureSeededAsync(CancellationToken cancellationToken = default);
    Task<bool> HasAnyUsersAsync(CancellationToken cancellationToken = default);
    Task<OperatorUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task AddAsync(OperatorUser user, CancellationToken cancellationToken = default);
    Task UpdateAsync(OperatorUser user, CancellationToken cancellationToken = default);
    OperatorUser CreateUser(string username, string password, string fullName, string email);
}
