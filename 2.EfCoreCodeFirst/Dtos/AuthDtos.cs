using System.ComponentModel.DataAnnotations;

namespace EfCoreCodeFirst.Api.Dtos;

public record RegisterRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Required, StringLength(100, MinimumLength = 8)]
    public string Password { get; init; } = "";
}

public record LoginRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Required, StringLength(100)]
    public string Password { get; init; } = "";
}

public record RefreshRequest
{
    [Required, StringLength(200)]
    public string RefreshToken { get; init; } = "";
}

public record TokenResponse(string AccessToken, DateTime AccessTokenExpiresAtUtc, string RefreshToken, string Role);
