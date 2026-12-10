namespace NIAWMS.Application.Identity;

public sealed record AuditSummary(DateTimeOffset AtUtc, Guid ActorId, string Action, string EntityType, Guid EntityId, string? Reason);
