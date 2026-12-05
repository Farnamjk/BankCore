using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Application.Services;
using BankCore.Domain.Entities;
using BankCore.Infrastructure.Security;

namespace BankCore.Tests.Unit;

/// <summary>Tests register / login / refresh-token rotation / revoke.</summary>
public class AuthServiceTests
{
    private sealed class StubJwtTokenService : IJwtTokenService
    {
        public string CreateToken(User user) => "test-access-token";
        public DateTime GetAccessTokenExpiry() => DateTime.UtcNow.AddMinutes(15);
    }

    private static AuthService CreateService(TestDbContext db)
        => new(db.Context, new PasswordHasher(), new StubJwtTokenService());

    [Fact]
    public async Task Register_ThenLogin_ReturnsToken()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        var registered = await service.RegisterAsync(new RegisterDto("new@example.com", "Secret123"));
        Assert.Equal("test-access-token", registered.Token);
        Assert.Equal("Customer", registered.Role);
        Assert.NotNull(registered.RefreshToken);

        var loggedIn = await service.LoginAsync(new LoginDto("new@example.com", "Secret123"));
        Assert.Equal("test-access-token", loggedIn.Token);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Rejected()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        await service.RegisterAsync(new RegisterDto("dup@example.com", "Secret123"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterAsync(new RegisterDto("dup@example.com", "Secret123")));
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsUnauthorized()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        await service.RegisterAsync(new RegisterDto("user@example.com", "Secret123"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginDto("user@example.com", "WrongPass")));
    }

    [Fact]
    public async Task Login_UnknownEmail_ThrowsUnauthorized()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginDto("nobody@example.com", "Secret123")));
    }

    [Fact]
    public async Task Refresh_RotatesToken_OldTokenCannotBeReused()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        var first = await service.RegisterAsync(new RegisterDto("rot@example.com", "Secret123"));
        var refreshed = await service.RefreshAsync(first.RefreshToken!);

        Assert.NotEqual(first.RefreshToken, refreshed.RefreshToken);
        Assert.NotNull(refreshed.RefreshToken);

        // The old refresh token was revoked by the rotation.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshAsync(first.RefreshToken!));
    }

    [Fact]
    public async Task Refresh_InvalidToken_ThrowsUnauthorized()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshAsync("not-a-real-token"));
    }

    [Fact]
    public async Task Revoke_ThenRefresh_Fails()
    {
        using var db = new TestDbContext();
        var service = CreateService(db);

        var login = await service.RegisterAsync(new RegisterDto("rev@example.com", "Secret123"));
        await service.RevokeAsync(login.RefreshToken!);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshAsync(login.RefreshToken!));
    }
}
