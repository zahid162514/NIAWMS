namespace NIAWMS.Application.Common.Authorization;

public sealed record ActorContext(Guid UserId, Guid? EmployeeId, Guid? DepartmentId,
    IReadOnlySet<string> Permissions, bool MfaSatisfied);
