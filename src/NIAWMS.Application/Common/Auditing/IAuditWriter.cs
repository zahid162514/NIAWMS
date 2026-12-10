namespace NIAWMS.Application.Common.Auditing;

public interface IAuditWriter { void Stage(Guid actorId, string action, string entityType, Guid entityId, string? reason = null); }

