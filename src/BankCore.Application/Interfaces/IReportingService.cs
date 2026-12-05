using BankCore.Application.DTOs;

namespace BankCore.Application.Interfaces;

/// <summary>
/// Read-only reporting, implemented with Dapper (raw SQL) in Infrastructure —
/// the one place in the codebase that does not go through EF Core. Banks
/// commonly use a lightweight micro-ORM for heavy read/report queries while
/// EF Core owns the writes; this interface is the seam between the two.
/// </summary>
public interface IReportingService
{
    /// <summary>Account statement: the account's transactions, newest first, with running balances.</summary>
    Task<IReadOnlyList<StatementRowDto>> GetStatementAsync(int accountId, DateTime? from = null, DateTime? to = null, CancellationToken ct = default);

    /// <summary>Bank-wide totals: accounts, balances, and sums per transaction type.</summary>
    Task<BankSummaryDto> GetSummaryAsync(CancellationToken ct = default);
}
