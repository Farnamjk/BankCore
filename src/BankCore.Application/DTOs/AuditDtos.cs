namespace BankCore.Application.DTOs;

public record AuditLogReadDto(
    int Id,
    string EntityName,
    int EntityId,
    string Action,
    string UserEmail,
    DateTime CreatedAt,
    string? OldValues,
    string? NewValues);
