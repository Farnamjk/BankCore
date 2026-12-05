using BankCore.Domain.Entities;

namespace BankCore.Application.Interfaces;

public interface IJwtTokenService
{
    string CreateToken(User user);
    DateTime GetAccessTokenExpiry();
}
