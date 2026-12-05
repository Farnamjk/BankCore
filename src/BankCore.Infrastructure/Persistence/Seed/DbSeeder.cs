using Microsoft.EntityFrameworkCore;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;
using BankCore.Infrastructure.Persistence;

namespace BankCore.Infrastructure.Persistence.Seed;

/// <summary>
/// Seeds realistic demo data on first run (only when the database is empty).
/// Demo accounts: admin@bankcore.local / Admin123! (Admin),
/// user@bankcore.local / User123! (Customer).
///
/// The seeded transactions are written so they add up exactly to each
/// account's balance — the ledger and the balances can never disagree.
/// </summary>
public class DbSeeder(AppDbContext db, IPasswordHasher hasher)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
            return; // already seeded

        var sara = new Customer { FullName = "Sara Ahmadi", Email = "sara.ahmadi@example.com", Phone = "+1 416 555 0132" };
        var david = new Customer { FullName = "David Chen", Email = "david.chen@example.com", Phone = "+1 647 555 0187" };
        db.Customers.AddRange(sara, david);
        await db.SaveChangesAsync(ct);

        var saraChecking = new Account
        {
            AccountNumber = "1000000001", CustomerId = sara.Id,
            Type = AccountType.Checking, Currency = "USD",
            Balance = 4250.00m, AnnualInterestRate = 0
        };
        var saraSavings = new Account
        {
            AccountNumber = "1000000002", CustomerId = sara.Id,
            Type = AccountType.Savings, Currency = "USD",
            Balance = 12800.00m, AnnualInterestRate = 0.025m
        };
        var davidChecking = new Account
        {
            AccountNumber = "1000000003", CustomerId = david.Id,
            Type = AccountType.Checking, Currency = "USD",
            Balance = 980.50m, AnnualInterestRate = 0
        };
        var davidSavings = new Account
        {
            AccountNumber = "1000000004", CustomerId = david.Id,
            Type = AccountType.Savings, Currency = "USD",
            Balance = 25000.00m, AnnualInterestRate = 0.03m
        };
        db.Accounts.AddRange(saraChecking, saraSavings, davidChecking, davidSavings);
        await db.SaveChangesAsync(ct);

        var daysAgo = DateTime.UtcNow.AddDays(-6);

        // Sara's checking: 4500.00 - 750.00 + 500.00 (transfer in) = 4250.00
        db.Transactions.AddRange(
            new Transaction { AccountId = saraChecking.Id, Type = TransactionType.Deposit, Amount = 4500.00m, BalanceAfter = 4500.00m, Description = "Opening deposit", CreatedAt = daysAgo },
            new Transaction { AccountId = saraChecking.Id, Type = TransactionType.Withdrawal, Amount = 750.00m, BalanceAfter = 3750.00m, Description = "ATM withdrawal", CreatedAt = daysAgo.AddDays(1) },
            new Transaction { AccountId = saraChecking.Id, Type = TransactionType.TransferIn, Amount = 500.00m, BalanceAfter = 4250.00m, Description = "Transfer from David Chen", Reference = "1000000003", CreatedAt = daysAgo.AddDays(3) });

        // Sara's savings: 15000.00 - 2200.00 = 12800.00
        db.Transactions.AddRange(
            new Transaction { AccountId = saraSavings.Id, Type = TransactionType.Deposit, Amount = 15000.00m, BalanceAfter = 15000.00m, Description = "Opening deposit", CreatedAt = daysAgo },
            new Transaction { AccountId = saraSavings.Id, Type = TransactionType.Withdrawal, Amount = 2200.00m, BalanceAfter = 12800.00m, Description = "Home renovation", CreatedAt = daysAgo.AddDays(2) });

        // David's checking: 2000.00 - 519.50 - 500.00 (transfer out) = 980.50
        db.Transactions.AddRange(
            new Transaction { AccountId = davidChecking.Id, Type = TransactionType.Deposit, Amount = 2000.00m, BalanceAfter = 2000.00m, Description = "Opening deposit", CreatedAt = daysAgo },
            new Transaction { AccountId = davidChecking.Id, Type = TransactionType.Withdrawal, Amount = 519.50m, BalanceAfter = 1480.50m, Description = "Monthly bills", CreatedAt = daysAgo.AddDays(1) },
            new Transaction { AccountId = davidChecking.Id, Type = TransactionType.TransferOut, Amount = 500.00m, BalanceAfter = 980.50m, Description = "Transfer to Sara Ahmadi", Reference = "1000000001", CreatedAt = daysAgo.AddDays(3) });

        // David's savings: 25000.00
        db.Transactions.Add(
            new Transaction { AccountId = davidSavings.Id, Type = TransactionType.Deposit, Amount = 25000.00m, BalanceAfter = 25000.00m, Description = "Opening deposit", CreatedAt = daysAgo });

        db.Users.AddRange(
            new User { Email = "admin@bankcore.local", PasswordHash = hasher.Hash("Admin123!"), Role = UserRole.Admin },
            new User { Email = "user@bankcore.local", PasswordHash = hasher.Hash("User123!"), Role = UserRole.Customer });

        await db.SaveChangesAsync(ct);
    }
}
