using BankCore.Application.DTOs;
using BankCore.Application.Services;
using BankCore.Domain.Entities;

namespace BankCore.Tests.Unit;

/// <summary>Tests deposits, withdrawals, and account creation rules.</summary>
public class AccountServiceTests
{
    [Fact]
    public async Task Deposit_IncreasesBalanceAndRecordsTransaction()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var tx = await service.DepositAsync(checking.Id, new DepositDto(250m, "Paycheck"));

        Assert.Equal(TransactionType.Deposit.ToString(), tx.Type);
        Assert.Equal(250m, tx.Amount);
        Assert.Equal(1250m, tx.BalanceAfter);
        Assert.Equal("Paycheck", tx.Description);

        var after = await db.Context.Accounts.FindAsync(checking.Id);
        Assert.Equal(1250m, after!.Balance);
    }

    [Fact]
    public async Task Deposit_ZeroAmount_Rejected()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DepositAsync(checking.Id, new DepositDto(0m, null)));
    }

    [Fact]
    public async Task Withdraw_DecreasesBalanceAndRecordsTransaction()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var tx = await service.WithdrawAsync(checking.Id, new WithdrawDto(400m, "ATM"));

        Assert.Equal(TransactionType.Withdrawal.ToString(), tx.Type);
        Assert.Equal(600m, tx.BalanceAfter);

        var after = await db.Context.Accounts.FindAsync(checking.Id);
        Assert.Equal(600m, after!.Balance);
    }

    [Fact]
    public async Task Withdraw_OverBalance_RejectedWithPreciseMessage_AndBalanceUnchanged()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.WithdrawAsync(checking.Id, new WithdrawDto(1000.01m, null)));

        Assert.Contains(checking.AccountNumber, ex.Message);
        Assert.Contains("1000.01", ex.Message);
        Assert.Contains("1000.00", ex.Message);

        var after = await db.Context.Accounts.FindAsync(checking.Id);
        Assert.Equal(1000m, after!.Balance);
        Assert.Empty(db.Context.Transactions);
    }

    [Fact]
    public async Task Withdraw_ExactBalance_LeavesZero()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var tx = await service.WithdrawAsync(checking.Id, new WithdrawDto(1000m, null));

        Assert.Equal(0m, tx.BalanceAfter);
    }

    [Fact]
    public async Task CreateAccount_CheckingWithRate_Rejected()
    {
        using var db = new TestDbContext();
        var (customer, _, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(new CreateAccountDto(customer.Id, AccountType.Checking, 0.05m, 0)));
        Assert.Contains("do not earn interest", ex.Message);
    }

    [Fact]
    public async Task CreateAccount_WithInitialDeposit_RecordsDeposit()
    {
        using var db = new TestDbContext();
        var (customer, _, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var created = await service.CreateAsync(
            new CreateAccountDto(customer.Id, AccountType.Savings, 0.03m, 200m));

        Assert.Equal(200m, created.Balance);
        Assert.Equal("Savings", created.Type);
        Assert.Equal(10, created.AccountNumber.Length);

        var txs = db.Context.Transactions.Where(t => t.AccountId == created.Id).ToList();
        Assert.Single(txs);
        Assert.Equal(TransactionType.Deposit.ToString(), txs[0].Type.ToString());
        Assert.Equal(200m, txs[0].BalanceAfter);
    }

    [Fact]
    public async Task GetByNumber_ReturnsAccount()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new AccountService(db.Context);

        var found = await service.GetByNumberAsync("1000000001");
        Assert.Equal(checking.Id, found.Id);
    }
}
