using BankCore.Application.Common;
using BankCore.Application.DTOs;
using BankCore.Application.Services;
using BankCore.Domain.Entities;

namespace BankCore.Tests.Unit;

/// <summary>Tests the atomic transfer: the rule that makes or breaks a bank.</summary>
public class TransferServiceTests
{
    [Fact]
    public async Task Transfer_Success_MovesMoneyAndRecordsBothLegs()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        var result = await service.TransferAsync(new TransferDto(checking.Id, savings.Id, 250m, "Move to savings"));

        Assert.Equal(TransactionType.TransferOut.ToString(), result.Debit.Type);
        Assert.Equal(250m, result.Debit.Amount);
        Assert.Equal(750m, result.Debit.BalanceAfter);
        Assert.Equal(savings.AccountNumber, result.Debit.Reference);

        Assert.Equal(TransactionType.TransferIn.ToString(), result.Credit.Type);
        Assert.Equal(5250m, result.Credit.BalanceAfter);
        Assert.Equal(checking.AccountNumber, result.Credit.Reference);

        var afterFrom = await db.Context.Accounts.FindAsync(checking.Id);
        var afterTo = await db.Context.Accounts.FindAsync(savings.Id);
        Assert.Equal(750m, afterFrom!.Balance);
        Assert.Equal(5250m, afterTo!.Balance);
    }

    [Fact]
    public async Task Transfer_SameAccount_Rejected()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.TransferAsync(new TransferDto(checking.Id, checking.Id, 10m, null)));
        Assert.Contains("same account", ex.Message);
    }

    [Fact]
    public async Task Transfer_InsufficientFunds_RejectedWithPreciseMessage_AndNothingChanges()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.TransferAsync(new TransferDto(checking.Id, savings.Id, 1000.01m, null)));

        Assert.Contains(checking.AccountNumber, ex.Message);
        Assert.Contains("1000.01", ex.Message);
        Assert.Contains("1000.00", ex.Message);

        // All-or-nothing: the failed transfer left both balances untouched.
        var afterFrom = await db.Context.Accounts.FindAsync(checking.Id);
        var afterTo = await db.Context.Accounts.FindAsync(savings.Id);
        Assert.Equal(1000m, afterFrom!.Balance);
        Assert.Equal(5000m, afterTo!.Balance);
        Assert.Empty(db.Context.Transactions);
    }

    [Fact]
    public async Task Transfer_ZeroAmount_Rejected()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.TransferAsync(new TransferDto(checking.Id, savings.Id, 0m, null)));
    }

    [Fact]
    public async Task Transfer_NegativeAmount_Rejected()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.TransferAsync(new TransferDto(checking.Id, savings.Id, -50m, null)));
    }

    [Fact]
    public async Task Transfer_MissingSourceAccount_ThrowsNotFound()
    {
        using var db = new TestDbContext();
        var (_, _, savings) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.TransferAsync(new TransferDto(999, savings.Id, 10m, null)));
    }

    [Fact]
    public async Task Transfer_MissingDestinationAccount_ThrowsNotFound_SourceUnchanged()
    {
        using var db = new TestDbContext();
        var (_, checking, _) = TestSeed.Basic(db.Context);
        var service = new TransferService(db.Context);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.TransferAsync(new TransferDto(checking.Id, 999, 10m, null)));

        var afterFrom = await db.Context.Accounts.FindAsync(checking.Id);
        Assert.Equal(1000m, afterFrom!.Balance);
    }

    [Fact]
    public async Task Transfer_StaleRowVersion_ThrowsConflict()
    {
        using var db = new TestDbContext();
        var (_, checking, savings) = TestSeed.Basic(db.Context);
        var accounts = new AccountService(db.Context);
        var transfers = new TransferService(db.Context);

        var staleVersion = (byte[])checking.RowVersion.Clone();

        // Someone else moves the account first (RowVersion regenerates).
        await accounts.DepositAsync(checking.Id, new DepositDto(100m, null));

        var ex = await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            transfers.TransferAsync(new TransferDto(checking.Id, savings.Id, 10m, null, staleVersion)));
        Assert.Contains("changed by someone else", ex.Message);
    }
}
