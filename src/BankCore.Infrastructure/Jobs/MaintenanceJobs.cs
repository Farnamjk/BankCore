using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using BankCore.Application.Interfaces;
using BankCore.Application.Services;

namespace BankCore.Infrastructure.Jobs;

/// <summary>
/// Recurring maintenance, run by Hangfire (daily) and on demand from the
/// admin jobs endpoints. Two jobs:
/// - Daily interest: every savings account earns one day of interest.
/// - Cleanup: expired refresh tokens and old audit rows are pruned.
/// </summary>
public sealed class MaintenanceJobs(
    IAppDbContext db,
    IInterestService interest,
    IConfiguration configuration,
    ILogger<MaintenanceJobs> logger)
{
    public async Task AccrueInterestAsync()
    {
        var result = await interest.AccrueDailyInterestAsync();
        logger.LogInformation(
            "Daily interest finished: {Accounts} savings accounts paid, total {Total:0.00}",
            result.AccountsPaid, result.TotalInterestPaid);
    }

    public async Task CleanupAsync()
    {
        var now = DateTime.UtcNow;

        // Expired refresh tokens, plus revoked ones older than 7 days.
        var expiredTokens = await db.RefreshTokens
            .Where(t => t.ExpiresAt < now || (t.RevokedAt != null && t.RevokedAt < now.AddDays(-7)))
            .ExecuteDeleteAsync();

        // Audit log pruning (retention configurable, default 90 days).
        var retentionDays = configuration.GetValue("Hangfire:AuditRetentionDays", 90);
        var prunedAudits = await db.AuditLogs
            .Where(a => a.CreatedAt < now.AddDays(-retentionDays))
            .ExecuteDeleteAsync();

        logger.LogInformation(
            "Maintenance cleanup finished: {Tokens} refresh tokens removed, {Audits} audit rows pruned",
            expiredTokens, prunedAudits);
    }
}
