namespace NIAWMS.Application.Organization;

public sealed record DepartmentSummary(Guid Id, string Code, string Name, bool IsActive);
public sealed record EmployeeSummary(Guid Id, string Code, string Name, Guid DepartmentId, Guid? UserId, bool IsActive);
public sealed record OrganizationSnapshot(IReadOnlyList<DepartmentSummary> Departments, IReadOnlyList<EmployeeSummary> Employees);
