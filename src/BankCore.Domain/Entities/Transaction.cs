namespace BankCore.Domain.Entities;

/// <summary>
/// One money movement on one account — the bank's ledger. Together with the
/// account balance this is the full history of the account: a statement is
/// just these rows in date order. BalanceAfter is a snapshot of the account
/// balance right after this movement, so a statement never has to be
/// recomputed from scratch.
/// </summary>
public class Transaction
{
    public int Id { get; set; }
    public int AccountId { get; set; }

    public TransactionType Type { get; set; }

    /// <summary>Always positive. The Type says the direction (in or out).</summary>
    public decimal Amount { get; set; }

    /// <summary>Account balance immediately after this movement was applied.</summary>
    public decimal BalanceAfter { get; set; }

    /// <summary>Human-readable note, e.g. "ATM withdrawal" or "Monthly salary".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// For transfers: the other account's number (the destination for a
    /// TransferOut, the source for a TransferIn). Null for other types.
    /// </summary>
    public string? Reference { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Account? Account { get; set; }
}
