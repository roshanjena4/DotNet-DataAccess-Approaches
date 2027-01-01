using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;
using EfCoreCodeFirst.Api.Repositories;

namespace EfCoreCodeFirst.Api.Auth;

public interface IAuthService
{
    Task RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken ct);
    Task LogoutAsync(string refreshToken, CancellationToken ct);
}

public sealed class AuthService(
    IAuthRepository repository,
    ITokenService tokens,
    IPasswordHasher<User> passwordHasher,
    IOptions<JwtOptions> jwt) : IAuthService
{
    public async Task RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = Normalize(request.Email);
        if (await repository.GetUserByEmailAsync(email, ct) is not null)
            throw new ConflictException("This email is already registered.");

        // The role is never taken from the request, otherwise anybody could register as Admin.
        var user = new User { Email = email, Role = Roles.User, CreatedAt = DateTime.UtcNow };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password); // PBKDF2 + random salt

        // Two simultaneous requests can both pass the check above; the UNIQUE constraint is the real guard.
        await repository.AddUserAsync(user, ct);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await repository.GetUserByEmailAsync(Normalize(request.Email), ct);

        // The same message for "unknown email" and "wrong password", so the response does not confirm accounts.
        if (user is null ||
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            throw new InvalidCredentialsException("Invalid email or password.");

        return await IssueTokensAsync(user, ct);
    }

    public async Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var stored = await repository.GetRefreshTokenAsync(tokens.Hash(refreshToken), ct);
        if (stored is null || stored.ExpiresAt <= DateTime.UtcNow)
            throw new InvalidCredentialsException("Invalid refresh token.");

        // Rotation: each refresh token works once. TryRevoke is one atomic UPDATE, so two parallel calls cannot both win.
        if (!await repository.TryRevokeRefreshTokenAsync(stored.Id, ct))
        {
            // Already used: it may have been stolen, so end every session of this user.
            await repository.RevokeAllRefreshTokensAsync(stored.UserId, ct);
            throw new InvalidCredentialsException("Invalid refresh token.");
        }

        var user = await repository.GetUserByIdAsync(stored.UserId, ct)
            ?? throw new InvalidCredentialsException("Invalid refresh token.");

        return await IssueTokensAsync(user, ct);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var stored = await repository.GetRefreshTokenAsync(tokens.Hash(refreshToken), ct);
        if (stored is not null)
            await repository.TryRevokeRefreshTokenAsync(stored.Id, ct);
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var (accessToken, expiresAt) = tokens.CreateAccessToken(user);
        var refreshToken = tokens.CreateRefreshToken();

        await repository.AddRefreshTokenAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokens.Hash(refreshToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(jwt.Value.RefreshTokenDays)
        }, ct);

        return new TokenResponse(accessToken, expiresAt, refreshToken, user.Role);
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
