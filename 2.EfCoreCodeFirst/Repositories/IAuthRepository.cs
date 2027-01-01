using EfCoreCodeFirst.Api.Entities;

namespace EfCoreCodeFirst.Api.Repositories;

public interface IAuthRepository
{
    Task<User?> GetUserByEmailAsync(string email, CancellationToken ct);
    Task<User?> GetUserByIdAsync(int id, CancellationToken ct);
    Task AddUserAsync(User user, CancellationToken ct);

    Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash, CancellationToken ct);
    Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct);

    /// <summary>Returns false when the token had already been revoked.</summary>
    Task<bool> TryRevokeRefreshTokenAsync(int id, CancellationToken ct);
    Task RevokeAllRefreshTokensAsync(int userId, CancellationToken ct);
}
