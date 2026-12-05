using Microsoft.EntityFrameworkCore;
using BankCore.Application.Common;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;
using BankCore.Domain.Entities;

namespace BankCore.Application.Services;

public interface ICustomerService
{
    Task<PagedResult<CustomerReadDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<CustomerReadDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<CustomerReadDto> CreateAsync(CreateCustomerDto dto, CancellationToken ct = default);
    Task<CustomerReadDto> UpdateAsync(int id, UpdateCustomerDto dto, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default); // soft delete
    Task<CustomerReadDto> RestoreAsync(int id, CancellationToken ct = default);
}

public class CustomerService(IAppDbContext db) : ICustomerService
{
    public async Task<PagedResult<CustomerReadDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        var q = db.Customers.Include(c => c.Accounts).AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(c => c.FullName.Contains(s) || c.Email.Contains(s));
        }

        q = query.SortDir.ToLowerInvariant() == "desc"
            ? q.OrderByDescending(c => c.FullName)
            : q.OrderBy(c => c.FullName);

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CustomerReadDto>
        {
            Items = items.Select(ToDto).ToList(),
            TotalCount = total,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<CustomerReadDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var customer = await db.Customers.Include(c => c.Accounts)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException($"Customer {id} was not found.");
        return ToDto(customer);
    }

    public async Task<CustomerReadDto> CreateAsync(CreateCustomerDto dto, CancellationToken ct = default)
    {
        if (await db.Customers.AnyAsync(c => c.Email == dto.Email, ct))
            throw new InvalidOperationException($"A customer with email '{dto.Email}' already exists.");

        var customer = new Customer
        {
            FullName = dto.FullName,
            Email = dto.Email,
            Phone = dto.Phone
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return ToDto(customer);
    }

    public async Task<CustomerReadDto> UpdateAsync(int id, UpdateCustomerDto dto, CancellationToken ct = default)
    {
        var customer = await db.Customers.Include(c => c.Accounts)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException($"Customer {id} was not found.");

        customer.FullName = dto.FullName;
        customer.Phone = dto.Phone;
        await db.SaveChangesAsync(ct);
        return ToDto(customer);
    }

    /// <summary>Soft delete: the customer disappears from every query but the row (and its accounts) stay in the database.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException($"Customer {id} was not found.");

        customer.IsDeleted = true;
        customer.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<CustomerReadDto> RestoreAsync(int id, CancellationToken ct = default)
    {
        var customer = await db.Customers.IgnoreQueryFilters()
            .Include(c => c.Accounts)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException($"Customer {id} was not found.");

        customer.IsDeleted = false;
        customer.DeletedAt = null;
        await db.SaveChangesAsync(ct);
        return ToDto(customer);
    }

    private static CustomerReadDto ToDto(Customer c) => new(
        c.Id, c.FullName, c.Email, c.Phone, c.CreatedAt, c.Accounts.Count);
}
