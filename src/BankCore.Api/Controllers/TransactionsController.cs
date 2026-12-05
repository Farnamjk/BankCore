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
public class TransactionsController(ITransferService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? accountId = null,
        [FromQuery] TransactionType? type = null,
        CancellationToken ct = default)
        => Ok(await service.ListAsync(new TransactionQuery
        {
            Page = page, PageSize = pageSize,
            AccountId = accountId, Type = type
        }, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TransactionReadDto>> Get(int id, CancellationToken ct)
        => Ok(await service.GetByIdAsync(id, ct));

    /// <summary>Move money between two accounts. Atomic: both legs post together or neither does.</summary>
    [HttpPost("transfer")]
    [Authorize(Policy = "CanManageTransactions")]
    public async Task<ActionResult<TransferResultDto>> Transfer(TransferDto dto, CancellationToken ct)
        => Ok(await service.TransferAsync(dto, ct));
}
