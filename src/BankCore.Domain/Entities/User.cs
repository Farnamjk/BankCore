namespace BankCore.Domain.Entities;

/// <summary>A login account for the API (admin or customer). Separate from Customer: a Customer is a bank client, a User is a login.</summary>
public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Customer;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
