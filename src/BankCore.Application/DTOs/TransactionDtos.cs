namespace BankCore.Application.DTOs;

public record TransactionReadDto(
    int Id,
    int AccountId,
    string? AccountNumber,
    string Type,
    decimal Amount,
    decimal BalanceAfter,
    string Description,
    string? Reference,
    DateTime CreatedAt);

/// <summary>
/// One row of an account statement, read with Dapper (raw SQL).
/// A class with settable properties (not a positional record): Dapper
/// materializes by setting properties, and SQLite returns dates as text,
/// so a constructor with exact types cannot be matched.
/// </summary>
public class StatementRowDto
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Type { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
}

/// <summary>
/// Bank-wide totals, aggregated with Dapper (raw SQL).
/// Same shape rule as StatementRowDto: settable properties.
/// </summary>
public class BankSummaryDto
{
    public int TotalCustomers { get; set; }
    public int TotalAccounts { get; set; }
    public decimal TotalBalance { get; set; }
    public decimal TotalDeposits { get; set; }
    public decimal TotalWithdrawals { get; set; }
    public decimal TotalTransferred { get; set; }
    public decimal TotalInterestPaid { get; set; }
}
