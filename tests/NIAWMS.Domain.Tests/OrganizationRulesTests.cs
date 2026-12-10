using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class OrganizationRulesTests
{
    [Theory][InlineData(" prod-01 ","PROD-01")][InlineData("it_02","IT_02")]
    public void CodesHaveCanonicalIdentity(string input,string expected) => Assert.Equal(expected,OrganizationRules.NormalizeCode(input));
    [Theory][InlineData("")][InlineData("<script>")][InlineData("a b")]
    public void InvalidCodesCannotBecomeMasterKeys(string input) => Assert.Throws<RuleException>(()=>OrganizationRules.NormalizeCode(input));
    [Fact] public void LastActiveAdministratorCannotBeRemoved() => Assert.Throws<RuleException>(()=>OrganizationRules.RequireAdministratorSurvives(true,1));
    [Fact] public void ReplacementAdministratorAllowsAccessRevocation() => OrganizationRules.RequireAdministratorSurvives(true,2);
}
