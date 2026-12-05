using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using BankCore.Application.DTOs;
using BankCore.Application.Services;

namespace BankCore.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Route("api/[controller]")]
public class AuthController(IAuthService service) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto, CancellationToken ct)
        => Ok(await service.RegisterAsync(dto, ct));

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginDto dto, CancellationToken ct)
        => Ok(await service.LoginAsync(dto, ct));

    [HttpPost("refresh")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponseDto>> Refresh(RefreshTokenRequestDto dto, CancellationToken ct)
        => Ok(await service.RefreshAsync(dto.RefreshToken, ct));

    [HttpPost("revoke")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Revoke(RevokeTokenRequestDto dto, CancellationToken ct)
    {
        await service.RevokeAsync(dto.RefreshToken, ct);
        return NoContent();
    }
}
