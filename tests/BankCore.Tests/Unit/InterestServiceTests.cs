using Microsoft.EntityFrameworkCore;
using BankCore.Application.Services;
using BankCore.Domain.Entities;

namespace BankCore.Tests.Unit;

/// <summary>Tests daily interest: the math and the nightly run.</summary>
public class InterestServiceTests
{
    [Theory]
    [InlineData(10000, 0.025, 0.68)]   // 10000 * 2.5% / 365 = 0.6849... -> 0.68
    [InlineData(12800, 0.025, 0.88)]   // 12800 * 2.5% / 365 = 0.8767... -> 0.88
    [InlineData(25000, 0.03, 2.05)]    // 25000 * 3.0% / 365 = 2.0547... -> 2.05
    [InlineData(0, 0.025, 0)]
    [InlineData(1000, 0, 0)]
    public void DailyInterest_Math(decimal balance, decimal rate, decimal expected)
    {
        Assert.Equal(expected, IInterestService.DailyInterest(balance, rate));
    }

    [Fact]
    public async Task Accrue_PaysSavingsOnly_CheckingUntouched()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var service = new InterestService(db.Context);

        var result = await service.AccrueDailyInterestAsync();

        Assert.Equal(1, result.AccountsPaid);
        Assert.Equal(0.34m, result.TotalInterestPaid); // 5000 * 2.5% / 365 = 0.3424 -> 0.34

        var afterChecking = await db.Context.Accounts.FindAsync(checking.Id);
        var afterSavings = await db.Context.Accounts.FindAsync(savings.Id);
        Assert.Equal(1000m, afterChecking!.Balance);
        Assert.Equal(5000.34m, afterSavings!.Balance);
    }

    [Fact]
    public async Task Accrue_RecordsInterestTransactionWithCorrectBalanceAfter()
    {
        using var db = new TestDbContext();
        var (_, _, savings) = TestSeed.Basic(db.Context);
        var service = new InterestService(db.Context);

        await service.AccrueDailyInterestAsync();

        var txs = db.Context.Transactions.Where(t => t.AccountId == savings.Id).ToList();
        Assert.Single(txs);
        Assert.Equal(TransactionType.Interest, txs[0].Type);
        Assert.Equal(0.34m, txs[0].Amount);
        Assert.Equal(5000.34m, txs[0].BalanceAfter);
    }

    [Fact]
    public async Task Accrue_ZeroBalanceSavings_Skipped()
    {
        using var db = new TestDbContext();
        var (customer, _, _) = TestSeed.Basic(db.Context);
        db.Context.Accounts.Add(new Account
        {
            AccountNumber = "1000000009", CustomerId = customer.Id,
            Type = AccountType.Savings, Currency = "USD",
            Balance = 0m, AnnualInterestRate = 0.05m
        });
        db.Context.SaveChanges();

        var service = new InterestService(db.Context);
        var result = await service.AccrueDailyInterestAsync();

        Assert.Equal(1, result.AccountsPaid); // only the 5000.00 savings account
    }

    [Fact]
    public async Task Accrue_TinyBalance_RoundsToZero_Skipped()
    {
        using var db = new TestDbContext();
        var (customer, _, _) = TestSeed.Basic(db.Context);
        db.Context.Accounts.Add(new Account
        {
            AccountNumber = "1000000008", CustomerId = customer.Id,
            Type = AccountType.Savings, Currency = "USD",
            Balance = 1m, AnnualInterestRate = 0.01m // 1 * 1% / 365 = 0.000027 -> 0.00
        });
        db.Context.SaveChanges();

        var service = new InterestService(db.Context);
        var result = await service.AccrueDailyInterestAsync();

        Assert.Equal(1, result.AccountsPaid); // only the 5000.00 savings account
        var tiny = await db.Context.Accounts.FirstAsync(a => a.AccountNumber == "1000000008");
        Assert.Equal(1m, tiny.Balance);
    }
}
