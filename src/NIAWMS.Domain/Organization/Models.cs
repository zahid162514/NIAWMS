namespace NIAWMS.Domain.Organization;

public sealed class Department
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class Employee
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EmployeeCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public Guid DepartmentId { get; set; }
    public Guid? UserId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public string Outcome { get; set; } = "Success";
    public string? Reason { get; set; }
    public string CorrelationId { get; set; } = "";
}

public sealed class RuleException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

public static class OrganizationRules
{
    public static string NormalizeCode(string value)
    {
        var code = value.Trim().ToUpperInvariant();
        if (code.Length is < 1 or > 64 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw new RuleException("InvalidCode");
        return code;
    }

    public static void RequireAdministratorSurvives(bool removesActiveAdministrator, int activeAdministrators)
    {
        if (removesActiveAdministrator && activeAdministrators <= 1)
            throw new RuleException("LastAdministrator");
    }
}
