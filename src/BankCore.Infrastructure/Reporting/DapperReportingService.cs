using System.Data;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Infrastructure.Persistence;

namespace BankCore.Infrastructure.Reporting;

/// <summary>
/// Read-only reporting with Dapper (raw SQL, no EF Core tracking). This is
/// the deliberate second data-access style in the codebase: EF Core owns the
/// writes (transactions, balances, audit), Dapper owns the heavy reads.
/// The connection string comes from the EF Core DbContext itself, so Dapper
/// always talks to the same database the app is using (SQLite locally,
/// SQL Server in production, throwaway file in tests).
/// The SQL is written once and works on both providers: SQLite and
/// SQL Server both accept these simple queries.
/// </summary>
public class DapperReportingService(AppDbContext db) : IReportingService
{
    private IDbConnection CreateConnection()
    {
        var connectionString = db.Database.GetConnectionString()
            ?? throw new InvalidOperationException("No database connection string is configured.");
        return db.Database.IsSqlServer()
            ? new SqlConnection(connectionString)
            : new SqliteConnection(connectionString);
    }

    public async Task<IReadOnlyList<StatementRowDto>> GetStatementAsync(
        int accountId, DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
    {
        const string sql = """
            SELECT Id, CreatedAt, Type, Amount, BalanceAfter, Description, Reference
            FROM "Transactions"
            WHERE AccountId = @AccountId
              AND (@From IS NULL OR CreatedAt >= @From)
              AND (@To IS NULL OR CreatedAt <= @To)
            ORDER BY CreatedAt DESC, Id DESC
            """;

        using var connection = CreateConnection();
        var rows = await connection.QueryAsync<StatementRowDto>(sql, new
        {
            AccountId = accountId,
            From = from,
            To = to
        });
        return rows.ToList();
    }

    public async Task<BankSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
              (SELECT COUNT(*) FROM "Customers" WHERE IsDeleted = 0) AS TotalCustomers,
              (SELECT COUNT(*) FROM "Accounts") AS TotalAccounts,
              (SELECT COALESCE(SUM(Balance), 0) FROM "Accounts") AS TotalBalance,
              (SELECT COALESCE(SUM(Amount), 0) FROM "Transactions" WHERE Type = 'Deposit') AS TotalDeposits,
              (SELECT COALESCE(SUM(Amount), 0) FROM "Transactions" WHERE Type = 'Withdrawal') AS TotalWithdrawals,
              (SELECT COALESCE(SUM(Amount), 0) FROM "Transactions" WHERE Type = 'TransferOut') AS TotalTransferred,
              (SELECT COALESCE(SUM(Amount), 0) FROM "Transactions" WHERE Type = 'Interest') AS TotalInterestPaid
            """;

        using var connection = CreateConnection();
        return await connection.QuerySingleAsync<BankSummaryDto>(sql);
    }
}
