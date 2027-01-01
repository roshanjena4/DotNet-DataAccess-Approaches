using Dapper;
using DapperCrud.Api.Data;
using DapperCrud.Api.Entities;

namespace DapperCrud.Api.Repositories;

public sealed class AuthRepository(IDbConnectionFactory factory) : IAuthRepository
{
    public async Task<User?> GetUserByEmailAsync(string email, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<User>(new CommandDefinition(
            "SELECT Id, Email, PasswordHash, Role, CreatedAt FROM dbo.Users WHERE Email = @email",
            new { email }, cancellationToken: ct));
    }

    public async Task<User?> GetUserByIdAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<User>(new CommandDefinition(
            "SELECT Id, Email, PasswordHash, Role, CreatedAt FROM dbo.Users WHERE Id = @id",
            new { id }, cancellationToken: ct));
    }

    public async Task AddUserAsync(User user, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO dbo.Users (Email, PasswordHash, Role) VALUES (@Email, @PasswordHash, @Role)",
            new { user.Email, user.PasswordHash, user.Role }, cancellationToken: ct));
    }

    public async Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<RefreshToken>(new CommandDefinition(
            "SELECT Id, UserId, TokenHash, ExpiresAt, CreatedAt, RevokedAt FROM dbo.RefreshTokens WHERE TokenHash = @hash",
            new { hash = HashParameter(tokenHash) }, cancellationToken: ct));
    }

    public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO dbo.RefreshTokens (UserId, TokenHash, ExpiresAt) VALUES (@UserId, @Hash, @ExpiresAt)",
            new { token.UserId, Hash = HashParameter(token.TokenHash), token.ExpiresAt }, cancellationToken: ct));
    }

    public async Task<bool> TryRevokeRefreshTokenAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE Id = @id AND RevokedAt IS NULL",
            new { id }, cancellationToken: ct)) == 1;
    }

    public async Task RevokeAllRefreshTokensAsync(int userId, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE UserId = @userId AND RevokedAt IS NULL",
            new { userId }, cancellationToken: ct));
    }

    // The column is CHAR(64), but Dapper sends strings as NVARCHAR by default. That mismatch makes SQL Server
    // convert the COLUMN and can turn an index seek into a scan, so we state the exact type.
    private static DbString HashParameter(string hash) => new() { Value = hash, IsAnsi = true, IsFixedLength = true, Length = 64 };
}
