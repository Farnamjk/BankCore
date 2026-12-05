namespace BankCore.Domain.Entities;

/// <summary>A bank customer. One customer can own several accounts.</summary>
public class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Soft delete: true means the customer is hidden from every query.</summary>
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public ICollection<Account> Accounts { get; set; } = new List<Account>();
}
