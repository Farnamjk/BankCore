using Microsoft.EntityFrameworkCore;
using BankCore.Application.Common;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Application.Services;

public interface ITransferService
{
    Task<TransferResultDto> TransferAsync(TransferDto dto, CancellationToken ct = default);
    Task<PagedResult<TransactionReadDto>> ListAsync(TransactionQuery query, CancellationToken ct = default);
    Task<TransactionReadDto> GetByIdAsync(int id, CancellationToken ct = default);
}

public class TransactionQuery : PagedQuery
{
    public int? AccountId { get; set; }
    public TransactionType? Type { get; set; }
}

/// <summary>Both legs of a transfer, returned together: money out of the source, money into the destination.</summary>
public record TransferResultDto(
    TransactionReadDto Debit,
    TransactionReadDto Credit);

public class TransferService(IAppDbContext db) : ITransferService
{
    public async Task<PagedResult<TransactionReadDto>> ListAsync(TransactionQuery query, CancellationToken ct = default)
    {
        var q = db.Transactions.Include(t => t.Account).AsQueryable();

        if (query.AccountId is not null)
            q = q.Where(t => t.AccountId == query.AccountId.Value);

        if (query.Type is not null)
            q = q.Where(t => t.Type == query.Type.Value);

        q = q.OrderByDescending(t => t.CreatedAt);

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<TransactionReadDto>
        {
            Items = items.Select(t => ToDto(t, t.Account?.AccountNumber)).ToList(),
            TotalCount = total,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<TransactionReadDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var transaction = await db.Transactions.Include(t => t.Account)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new KeyNotFoundException($"Transaction {id} was not found.");
        return ToDto(transaction, transaction.Account?.AccountNumber);
    }

    /// <summary>
    /// Moves money between two accounts atomically: both accounts are loaded
    /// and EVERYTHING is validated before either balance is touched, and the
    /// two balance updates + the two transaction rows commit in one database
    /// transaction. A failure anywhere rolls everything back — money is
    /// never created, lost, or half-moved.
    /// </summary>
    public async Task<TransferResultDto> TransferAsync(TransferDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            throw new InvalidOperationException("Transfer amount must be greater than zero.");

        if (dto.FromAccountId == dto.ToAccountId)
            throw new InvalidOperationException("Cannot transfer to the same account.");

        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            // Load both accounts up front so the whole transfer is validated
            // before any balance is touched (all-or-nothing).
            var from = await db.Accounts.FirstOrDefaultAsync(a => a.Id == dto.FromAccountId, ct)
                ?? throw new KeyNotFoundException($"Account {dto.FromAccountId} was not found.");

            var to = await db.Accounts.FirstOrDefaultAsync(a => a.Id == dto.ToAccountId, ct)
                ?? throw new KeyNotFoundException($"Account {dto.ToAccountId} was not found.");

            if (dto.RowVersion is not null)
                db.Entry(from).Property(a => a.RowVersion).OriginalValue = dto.RowVersion;

            if (from.Balance < dto.Amount)
                throw new InvalidOperationException(
                    $"Insufficient funds in account {from.AccountNumber}: " +
                    $"requested {dto.Amount:0.00}, available {from.Balance:0.00}.");

            if (from.Currency != to.Currency)
                throw new InvalidOperationException(
                    $"Currency mismatch: {from.AccountNumber} is {from.Currency}, " +
                    $"{to.AccountNumber} is {to.Currency}.");

            var description = string.IsNullOrWhiteSpace(dto.Description)
                ? $"Transfer to {to.AccountNumber}"
                : dto.Description;

            // Both legs now, then one SaveChanges: either both persist or neither does.
            from.Balance -= dto.Amount;
            var debit = new Transaction
            {
                AccountId = from.Id,
                Type = TransactionType.TransferOut,
                Amount = dto.Amount,
                BalanceAfter = from.Balance,
                Description = description,
                Reference = to.AccountNumber
            };

            to.Balance += dto.Amount;
            var credit = new Transaction
            {
                AccountId = to.Id,
                Type = TransactionType.TransferIn,
                Amount = dto.Amount,
                BalanceAfter = to.Balance,
                Description = string.IsNullOrWhiteSpace(dto.Description)
                    ? $"Transfer from {from.AccountNumber}"
                    : dto.Description,
                Reference = from.AccountNumber
            };

            db.Transactions.AddRange(debit, credit);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new ConcurrencyConflictException(
                    $"Account {from.Id} was changed by someone else. Reload it and try again.", ex);
            }

            await tx.CommitAsync(ct);

            return new TransferResultDto(
                ToDto(debit, from.AccountNumber),
                ToDto(credit, to.AccountNumber));
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static TransactionReadDto ToDto(Transaction t, string? accountNumber) => new(
        t.Id, t.AccountId, accountNumber, t.Type.ToString(),
        t.Amount, t.BalanceAfter, t.Description, t.Reference, t.CreatedAt);
}
