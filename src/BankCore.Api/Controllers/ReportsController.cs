using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BankCore.Application.DTOs;
using BankCore.Application.Interfaces;

namespace BankCore.Api.Controllers;

/// <summary>
/// Read-only reporting, served by Dapper (raw SQL) — not EF Core.
/// A statement is the account's transaction ledger in date order;
/// the summary is bank-wide totals.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Route("api/[controller]")]
[Authorize]
public class ReportsController(IReportingService reporting) : ControllerBase
{
    [HttpGet("accounts/{accountId:int}/statement")]
    public async Task<ActionResult<IReadOnlyList<StatementRowDto>>> Statement(
        int accountId,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
        => Ok(await reporting.GetStatementAsync(accountId, from, to, ct));

    [HttpGet("summary")]
    public async Task<ActionResult<BankSummaryDto>> Summary(CancellationToken ct = default)
        => Ok(await reporting.GetSummaryAsync(ct));
}
