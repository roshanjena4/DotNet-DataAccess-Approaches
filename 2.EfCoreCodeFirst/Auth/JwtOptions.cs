using System.ComponentModel.DataAnnotations;

namespace EfCoreCodeFirst.Api.Auth;

/// <summary>Strongly typed "Jwt" configuration section, validated when the app starts.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "";

    [Required]
    public string Audience { get; init; } = "";

    // HS256 needs a key of at least 256 bits (32 bytes).
    [Required, MinLength(32)]
    public string Key { get; init; } = "";

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; init; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 7;
}
