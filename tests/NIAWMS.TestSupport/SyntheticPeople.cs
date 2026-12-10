using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
namespace NIAWMS.TestSupport;

public static class SyntheticPeople
{
    public static readonly Guid ProductionId=Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid ItId=Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static IReadOnlyList<Department> Departments =>
    [new(){Id=ProductionId,Code="PRODUCTION",Name="Synthetic Production"},new(){Id=ItId,Code="IT",Name="Synthetic IT"}];
    public static Employee ForRole(string role)
    {
        var index=Array.IndexOf(Roles.All,role);
        if(index<0) throw new RuleException("UnknownSyntheticRole");
        return new Employee
        {
            Id=Guid.Parse($"00000000-0000-0000-0000-{200+index:D12}"),
            UserId=Guid.Parse($"00000000-0000-0000-0000-{100+index:D12}"),
            EmployeeCode="SYNTH-"+index,DisplayName="Synthetic "+role,
            DepartmentId=role=="Auditor"?ItId:ProductionId
        };
    }
}
