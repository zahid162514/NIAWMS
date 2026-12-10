using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Tests;
public sealed class AccountPolicyTests
{
    [Theory][InlineData(false,false)][InlineData(true,false)][InlineData(false,true)]
    public void PermissionAndMfaAreBothRequired(bool permission,bool mfa)
    {
        var actor=new ActorContext(Guid.NewGuid(),null,null,new HashSet<string>(permission ? ["Accounts.Manage"] : []),mfa);
        Assert.Throws<RuleException>(()=>AccountPolicy.RequireAdministrator(actor));
    }
    [Fact] public void VerifiedAdministratorCanManageAccounts() => AccountPolicy.RequireAdministrator(new(Guid.NewGuid(),null,null,new HashSet<string>{"Accounts.Manage"},true));
}
