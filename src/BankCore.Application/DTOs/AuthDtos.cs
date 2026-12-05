using System.ComponentModel.DataAnnotations;

namespace BankCore.Application.DTOs;

public record RegisterDto(
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(100, MinimumLength = 6)] string Password);

public record LoginDto(
    [Required, EmailAddress] string Email,
    [Required] string Password);

/// <summary>Returned by login/register/refresh. Access token is short-lived (15 min); use the refresh token to renew it.</summary>
public record AuthResponseDto(
    string Token,
    string Email,
    string Role,
    DateTime ExpiresAt,
    string? RefreshToken = null,
    DateTime? RefreshTokenExpiresAt = null);

public record RefreshTokenRequestDto(
    [Required] string RefreshToken);

public record RevokeTokenRequestDto(
    [Required] string RefreshToken);
