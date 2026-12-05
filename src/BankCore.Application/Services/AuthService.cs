using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Application.Services;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterAsync(RegisterDto dto, CancellationToken ct = default);
    Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken ct = default);
    Task<AuthResponseDto> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}

public class AuthService(
    IAppDbContext db,
    IPasswordHasher hasher,
    IJwtTokenService tokens) : IAuthService
{
    // Refresh tokens live 7 days; access tokens are short-lived (see Jwt:ExpiryMinutes).
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.Email == dto.Email, ct))
            throw new InvalidOperationException($"An account with email '{dto.Email}' already exists.");

        var user = new User
        {
            Email = dto.Email,
            PasswordHash = hasher.Hash(dto.Password),
            Role = UserRole.Customer
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email, ct);

        if (user is null || !hasher.Verify(dto.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password.");

        return await BuildResponseAsync(user, ct);
    }

    /// <summary>
    /// Rotates a refresh token: the presented token is revoked and a new
    /// access + refresh token pair is returned. A revoked/expired token
    /// cannot be reused.
    /// </summary>
    public async Task<AuthResponseDto> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var stored = await FindActiveTokenAsync(refreshToken, ct)
            ?? throw new UnauthorizedAccessException("Invalid or expired refresh token.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == stored.UserId, ct)
            ?? throw new UnauthorizedAccessException("Invalid or expired refresh token.");

        var (raw, replacement) = CreateRefreshToken(user.Id);
        stored.RevokedAt = DateTime.UtcNow;
        stored.ReplacedByTokenHash = replacement.TokenHash;
        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(ct);

        return new AuthResponseDto(
            tokens.CreateToken(user),
            user.Email,
            user.Role.ToString(),
            tokens.GetAccessTokenExpiry(),
            raw,
            replacement.ExpiresAt);
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        var stored = await FindActiveTokenAsync(refreshToken, ct);
        if (stored is null)
            return; // revoking an unknown token is a no-op (do not leak info)

        stored.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<AuthResponseDto> BuildResponseAsync(User user, CancellationToken ct)
    {
        var (raw, entity) = CreateRefreshToken(user.Id);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);

        return new AuthResponseDto(
            tokens.CreateToken(user),
            user.Email,
            user.Role.ToString(),
            tokens.GetAccessTokenExpiry(),
            raw,
            entity.ExpiresAt);
    }

    private async Task<RefreshToken?> FindActiveTokenAsync(string rawToken, CancellationToken ct)
    {
        var hash = HashToken(rawToken);
        var stored = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        return stored is { IsActive: true } ? stored : null;
    }

    private (string Raw, RefreshToken Entity) CreateRefreshToken(int userId)
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var entity = new RefreshToken
        {
            UserId = userId,
            TokenHash = HashToken(raw),
            ExpiresAt = DateTime.UtcNow.Add(RefreshTokenLifetime)
        };
        return (raw, entity);
    }

    private static string HashToken(string rawToken)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
