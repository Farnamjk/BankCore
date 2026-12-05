using Microsoft.EntityFrameworkCore;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Application.Services;

public interface IInterestService
{
    /// <summary>Runs one day of interest on every savings account with a positive balance.</summary>
    Task<InterestRunResult> AccrueDailyInterestAsync(CancellationToken ct = default);

    /// <summary>Pure calculation, easy to unit test: one day of interest on a balance.</summary>
    static decimal DailyInterest(decimal balance, decimal annualRate)
        => decimal.Round(balance * annualRate / 365m, 2, MidpointRounding.AwayFromZero);
}

public record InterestRunResult(
    int AccountsPaid,
    decimal TotalInterestPaid);

public class InterestService(IAppDbContext db) : IInterestService
{
    public async Task<InterestRunResult> AccrueDailyInterestAsync(CancellationToken ct = default)
    {
        // One transaction for the whole run: either every savings account
        // gets its interest or none does.
        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            var savings = await db.Accounts
                .Where(a => a.Type == AccountType.Savings
                    && a.AnnualInterestRate > 0
                    && a.Balance > 0)
                .ToListAsync(ct);

            var paid = 0;
            var total = 0m;

            foreach (var account in savings)
            {
                var interest = IInterestService.DailyInterest(account.Balance, account.AnnualInterestRate);
                if (interest <= 0)
                    continue;

                account.Balance += interest;
                total += interest;
                paid++;

                db.Transactions.Add(new Transaction
                {
                    AccountId = account.Id,
                    Type = TransactionType.Interest,
                    Amount = interest,
                    BalanceAfter = account.Balance,
                    Description = $"Daily interest ({account.AnnualInterestRate:P2} p.a.)"
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new InterestRunResult(paid, total);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
