namespace BankCore.Domain.Entities;

/// <summary>
/// One audit record per create/update/delete of a business entity,
/// written by the EF Core save-changes interceptor. For money movements the
/// Account rows carry the old/new balance as JSON — that is the audit trail
/// of who changed a balance, when, and by how much.
/// </summary>
public class AuditLog
{
    public int Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string Action { get; set; } = string.Empty; // Created | Updated | Deleted | SoftDeleted | Restored
    public string UserEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? OldValues { get; set; } // JSON
    public string? NewValues { get; set; } // JSON
}
