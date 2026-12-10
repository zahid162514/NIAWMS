namespace NIAWMS.Application.Identity;

public sealed record AccountSummary(Guid Id, string UserName, bool IsActive, bool MustChangePassword, bool MfaEnabled, string[] Roles);
