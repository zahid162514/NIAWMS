using NIAWMS.Application.Identity;
namespace NIAWMS.Application.Tests;
public sealed class SessionPolicyTests
{
    private static readonly DateTimeOffset Now=DateTimeOffset.FromUnixTimeSeconds(100000);
    [Fact] public void CurrentVerifiedSessionIsAccepted() => Assert.True(SessionPolicy.IsCurrent(new(true,"stamp",2,true),"stamp","2","99900",true,Now));
    [Fact] public void DisabledAccountIsRejected() => Assert.False(SessionPolicy.IsCurrent(new(false,"stamp",2,true),"stamp","2","99900",true,Now));
    [Fact] public void RoleVersionChangeRejectsOldSession() => Assert.False(SessionPolicy.IsCurrent(new(true,"stamp",3,true),"stamp","2","99900",true,Now));
    [Fact] public void PasswordStampChangeRejectsOldSession() => Assert.False(SessionPolicy.IsCurrent(new(true,"new-stamp",2,true),"stamp","2","99900",true,Now));
    [Fact] public void ResetMfaRejectsMfaSession() => Assert.False(SessionPolicy.IsCurrent(new(true,"stamp",2,false),"stamp","2","99900",true,Now));
    [Theory][InlineData("0")][InlineData("100001")][InlineData("invalid")]
    public void AbsoluteExpiryAndInvalidIssuanceFail(string issued) => Assert.False(SessionPolicy.IsCurrent(new(true,"stamp",2,true),"stamp","2",issued,true,Now));
}
