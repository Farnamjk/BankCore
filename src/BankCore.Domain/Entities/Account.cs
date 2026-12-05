namespace BankCore.Domain.Entities;

/// <summary>
/// A bank account. Balance is the single source of truth for how much money
/// is in the account; every change to it is recorded as a Transaction row
/// (with the balance after the change) and as an AuditLog row.
/// </summary>
public class Account
{
    public int Id { get; set; }

    /// <summary>Unique 10-digit account number, e.g. "1000000001". Never reused.</summary>
    public string AccountNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }
    public AccountType Type { get; set; } = AccountType.Checking;

    /// <summary>Single currency for the whole sample: USD.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Current balance. Never goes below zero (withdrawals and transfers check first).</summary>
    public decimal Balance { get; set; }

    /// <summary>
    /// Annual interest rate as a fraction (0.025 = 2.5% per year). Only
    /// savings accounts earn interest; checking accounts use 0.
    /// Daily interest = Balance * AnnualInterestRate / 365.
    /// </summary>
    public decimal AnnualInterestRate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optimistic-concurrency token: fresh random value per account, regenerated on every update by AppDbContext.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray()[..8];

    public Customer? Customer { get; set; }
    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
