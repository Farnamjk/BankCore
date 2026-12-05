using Microsoft.EntityFrameworkCore;
using BankCore.Application.Common;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Application.Services;

public interface IAccountService
{
    Task<PagedResult<AccountReadDto>> ListAsync(AccountQuery query, CancellationToken ct = default);
    Task<AccountReadDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<AccountReadDto> GetByNumberAsync(string accountNumber, CancellationToken ct = default);
    Task<AccountReadDto> CreateAsync(CreateAccountDto dto, CancellationToken ct = default);
    Task<AccountReadDto> UpdateRateAsync(int id, UpdateAccountDto dto, CancellationToken ct = default);
    Task<TransactionReadDto> DepositAsync(int id, DepositDto dto, CancellationToken ct = default);
    Task<TransactionReadDto> WithdrawAsync(int id, WithdrawDto dto, CancellationToken ct = default);
}

public class AccountQuery : PagedQuery
{
    public int? CustomerId { get; set; }
    public AccountType? Type { get; set; }
}

public class AccountService(IAppDbContext db) : IAccountService
{
    // Account numbers are 10 digits starting at 1000000001. The number is
    // generated in code and checked for uniqueness before insert.
    private static readonly Random Random = new();

    public async Task<PagedResult<AccountReadDto>> ListAsync(AccountQuery query, CancellationToken ct = default)
    {
        var q = db.Accounts.Include(a => a.Customer).AsQueryable();

        if (query.CustomerId is not null)
            q = q.Where(a => a.CustomerId == query.CustomerId.Value);

        if (query.Type is not null)
            q = q.Where(a => a.Type == query.Type.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(a => a.AccountNumber.Contains(s) || a.Customer!.FullName.Contains(s));
        }

        q = query.SortDir.ToLowerInvariant() == "desc"
            ? q.OrderByDescending(a => a.CreatedAt)
            : q.OrderBy(a => a.CreatedAt);

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AccountReadDto>
        {
            Items = items.Select(ToDto).ToList(),
            TotalCount = total,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<AccountReadDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var account = await LoadAccountAsync(id, ct);
        return ToDto(account);
    }

    public async Task<AccountReadDto> GetByNumberAsync(string accountNumber, CancellationToken ct = default)
    {
        var account = await db.Accounts.Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.AccountNumber == accountNumber, ct)
            ?? throw new KeyNotFoundException($"Account {accountNumber} was not found.");
        return ToDto(account);
    }

    public async Task<AccountReadDto> CreateAsync(CreateAccountDto dto, CancellationToken ct = default)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == dto.CustomerId, ct)
            ?? throw new KeyNotFoundException($"Customer {dto.CustomerId} was not found.");

        // Checking accounts never earn interest; a rate on a checking
        // account is a data error, not a feature — reject it up front.
        if (dto.Type == AccountType.Checking && dto.AnnualInterestRate != 0)
            throw new InvalidOperationException("Checking accounts do not earn interest (AnnualInterestRate must be 0).");

        var account = new Account
        {
            AccountNumber = await GenerateAccountNumberAsync(ct),
            CustomerId = customer.Id,
            Type = dto.Type,
            Currency = "USD",
            Balance = 0,
            AnnualInterestRate = dto.AnnualInterestRate
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);

        // An opening deposit is just a normal deposit, recorded the same way.
        if (dto.InitialDeposit > 0)
            await DepositAsync(account.Id, new DepositDto(dto.InitialDeposit, "Opening deposit"), ct);

        return await GetByIdAsync(account.Id, ct);
    }

    public async Task<AccountReadDto> UpdateRateAsync(int id, UpdateAccountDto dto, CancellationToken ct = default)
    {
        var account = await LoadAccountAsync(id, ct);

        if (account.Type == AccountType.Checking && dto.AnnualInterestRate != 0)
            throw new InvalidOperationException("Checking accounts do not earn interest (AnnualInterestRate must be 0).");

        // Optimistic concurrency: a stale RowVersion fails with 409.
        if (dto.RowVersion is not null)
            db.Entry(account).Property(a => a.RowVersion).OriginalValue = dto.RowVersion;

        account.AnnualInterestRate = dto.AnnualInterestRate;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(
                $"Account {id} was changed by someone else. Reload it and try again.", ex);
        }

        return await GetByIdAsync(id, ct);
    }

    /// <summary>
    /// Money in: balance goes up and a Deposit transaction row is written
    /// with the new balance, in one transaction — the balance and the ledger
    /// can never disagree.
    /// </summary>
    public async Task<TransactionReadDto> DepositAsync(int id, DepositDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            throw new InvalidOperationException("Deposit amount must be greater than zero.");

        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            var account = await LoadAccountAsync(id, ct);
            account.Balance += dto.Amount;

            var transaction = new Transaction
            {
                AccountId = account.Id,
                Type = TransactionType.Deposit,
                Amount = dto.Amount,
                BalanceAfter = account.Balance,
                Description = string.IsNullOrWhiteSpace(dto.Description) ? "Deposit" : dto.Description
            };
            db.Transactions.Add(transaction);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ToTransactionDto(transaction, account.AccountNumber);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Money out: the balance is checked BEFORE it is touched, so a
    /// withdrawal can never take an account below zero.
    /// </summary>
    public async Task<TransactionReadDto> WithdrawAsync(int id, WithdrawDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            throw new InvalidOperationException("Withdrawal amount must be greater than zero.");

        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            var account = await LoadAccountAsync(id, ct);

            if (dto.RowVersion is not null)
                db.Entry(account).Property(a => a.RowVersion).OriginalValue = dto.RowVersion;

            if (account.Balance < dto.Amount)
                throw new InvalidOperationException(
                    $"Insufficient funds in account {account.AccountNumber}: " +
                    $"requested {dto.Amount:0.00}, available {account.Balance:0.00}.");

            account.Balance -= dto.Amount;

            var transaction = new Transaction
            {
                AccountId = account.Id,
                Type = TransactionType.Withdrawal,
                Amount = dto.Amount,
                BalanceAfter = account.Balance,
                Description = string.IsNullOrWhiteSpace(dto.Description) ? "Withdrawal" : dto.Description
            };
            db.Transactions.Add(transaction);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new ConcurrencyConflictException(
                    $"Account {id} was changed by someone else. Reload it and try again.", ex);
            }

            await tx.CommitAsync(ct);
            return ToTransactionDto(transaction, account.AccountNumber);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    /// <summary>Generates a unique 10-digit account number (1000000001..1999999999).</summary>
    private async Task<string> GenerateAccountNumberAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var number = (1000000000 + Random.Next(1, 999999999)).ToString();
            if (!await db.Accounts.AnyAsync(a => a.AccountNumber == number, ct))
                return number;
        }
        throw new InvalidOperationException("Could not generate a unique account number.");
    }

    private async Task<Account> LoadAccountAsync(int id, CancellationToken ct)
    {
        return await db.Accounts.Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new KeyNotFoundException($"Account {id} was not found.");
    }

    private static AccountReadDto ToDto(Account a) => new(
        a.Id, a.AccountNumber, a.CustomerId, a.Customer?.FullName,
        a.Type.ToString(), a.Currency, a.Balance, a.AnnualInterestRate,
        a.CreatedAt, a.RowVersion);

    private static TransactionReadDto ToTransactionDto(Transaction t, string accountNumber) => new(
        t.Id, t.AccountId, accountNumber, t.Type.ToString(),
        t.Amount, t.BalanceAfter, t.Description, t.Reference, t.CreatedAt);
}
