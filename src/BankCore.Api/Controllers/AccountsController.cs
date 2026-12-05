using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BankCore.Application.DTOs;
using BankCore.Application.Services;
using BankCore.Domain.Entities;

namespace BankCore.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Route("api/[controller]")]
[Authorize]
public class AccountsController(IAccountService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? customerId = null,
        [FromQuery] AccountType? type = null,
        [FromQuery] string? search = null,
        [FromQuery] string sortDir = "asc",
        CancellationToken ct = default)
        => Ok(await service.ListAsync(new AccountQuery
        {
            Page = page, PageSize = pageSize,
            CustomerId = customerId, Type = type, Search = search, SortDir = sortDir
        }, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AccountReadDto>> Get(int id, CancellationToken ct)
        => Ok(await service.GetByIdAsync(id, ct));

    [HttpGet("by-number/{accountNumber}")]
    public async Task<ActionResult<AccountReadDto>> GetByNumber(string accountNumber, CancellationToken ct)
        => Ok(await service.GetByNumberAsync(accountNumber, ct));

    [HttpPost]
    [Authorize(Policy = "CanManageAccounts")]
    public async Task<ActionResult<AccountReadDto>> Create(CreateAccountDto dto, CancellationToken ct)
    {
        var created = await service.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}/rate")]
    [Authorize(Policy = "CanManageAccounts")]
    public async Task<ActionResult<AccountReadDto>> UpdateRate(int id, UpdateAccountDto dto, CancellationToken ct)
        => Ok(await service.UpdateRateAsync(id, dto, ct));

    [HttpPost("{id:int}/deposit")]
    [Authorize(Policy = "CanManageTransactions")]
    public async Task<ActionResult<TransactionReadDto>> Deposit(int id, DepositDto dto, CancellationToken ct)
        => Ok(await service.DepositAsync(id, dto, ct));

    [HttpPost("{id:int}/withdraw")]
    [Authorize(Policy = "CanManageTransactions")]
    public async Task<ActionResult<TransactionReadDto>> Withdraw(int id, WithdrawDto dto, CancellationToken ct)
        => Ok(await service.WithdrawAsync(id, dto, ct));
}
