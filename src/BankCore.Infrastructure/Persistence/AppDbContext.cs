using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = default)
        => Database.BeginTransactionAsync(ct);

    public override EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class
        => base.Entry(entity);

    public override int SaveChanges()
    {
        RegenerateRowVersions();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        RegenerateRowVersions();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Gives every modified Account a fresh concurrency token. The
    /// WHERE clause of the UPDATE still uses the ORIGINAL token value, so a
    /// stale client token fails with DbUpdateConcurrencyException (409).
    /// </summary>
    private void RegenerateRowVersions()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is Account && entry.State == EntityState.Modified)
                entry.Property("RowVersion").CurrentValue = Guid.NewGuid().ToByteArray()[..8];
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Customer>(e =>
        {
            e.HasIndex(c => c.Email).IsUnique();
            e.HasQueryFilter(c => !c.IsDeleted);
            e.HasMany(c => c.Accounts)
                .WithOne(a => a.Customer)
                .HasForeignKey(a => a.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Account>(e =>
        {
            e.Property(a => a.Balance).HasPrecision(18, 2);
            e.Property(a => a.AnnualInterestRate).HasPrecision(5, 4);
            // Plain concurrency token (ValueGenerated.Never): SQLite has no
            // server-side rowversion, so the token is assigned in the entity
            // constructor and regenerated on every update in SaveChangesAsync.
            e.Property(a => a.RowVersion).IsConcurrencyToken();
            e.Property(a => a.Type).HasConversion<string>();
            e.HasIndex(a => a.AccountNumber).IsUnique();
            e.HasIndex(a => a.CustomerId);
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.Property(t => t.Amount).HasPrecision(18, 2);
            e.Property(t => t.BalanceAfter).HasPrecision(18, 2);
            e.Property(t => t.Type).HasConversion<string>();
            e.HasIndex(t => t.AccountId);
            e.HasIndex(t => t.CreatedAt);
            e.HasOne(t => t.Account)
                .WithMany(a => a.Transactions)
                .HasForeignKey(t => t.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Role).HasConversion<string>();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash);
            e.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => new { a.EntityName, a.CreatedAt });
            e.HasIndex(a => a.CreatedAt);
        });
    }
}
