using NIAWMS.Application.Common.Authorization;
namespace NIAWMS.Application.Identity;

public static class AccountPolicy
{
    public static void RequireAdministrator(ActorContext actor)
    {
        if (!actor.MfaSatisfied || !actor.Permissions.Contains("Accounts.Manage"))
            throw new NIAWMS.Domain.Organization.RuleException("Forbidden");
    }
}

