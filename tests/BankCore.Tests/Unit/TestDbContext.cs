using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BankCore.Domain.Entities;
using BankCore.Infrastructure.Persistence;

namespace BankCore.Tests.Unit;

/// <summary>An AppDbContext backed by an in-memory SQLite database (one open connection per instance).</summary>
public sealed class TestDbContext : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDbContext()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        Context = new AppDbContext(options);
        Context.Database.EnsureCreated();
    }

    public AppDbContext Context { get; }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}

/// <summary>Seeds the minimal data the service unit tests need.</summary>
public static class TestSeed
{
    /// <summary>One customer with a checking account (1000.00) and a savings account (5000.00 at 2.5%).</summary>
    public static (Customer Customer, Account Checking, Account Savings) Basic(AppDbContext db)
    {
        var customer = new Customer { FullName = "Test User", Email = "test@example.com", Phone = "555-0100" };
        db.Customers.Add(customer);
        db.SaveChanges();

        var checking = new Account
        {
            AccountNumber = "1000000001", CustomerId = customer.Id,
            Type = AccountType.Checking, Currency = "USD",
            Balance = 1000m, AnnualInterestRate = 0
        };
        var savings = new Account
        {
            AccountNumber = "1000000002", CustomerId = customer.Id,
            Type = AccountType.Savings, Currency = "USD",
            Balance = 5000m, AnnualInterestRate = 0.025m
        };
        db.Accounts.AddRange(checking, savings);
        db.SaveChanges();

        return (customer, checking, savings);
    }
}
