using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public static class StockPermissions
{
    public const string Read="Stock.Read",Post="Stock.Post",Review="Stock.Review";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)
    {
        var set=new HashSet<string>();
        foreach(var role in roles)
        {
            if(role is "WarehouseManager" or "WarehouseOperator")set.UnionWith([Read,Post]);
            else if(role=="Auditor")set.Add(Read);
            if(role=="WarehouseManager")set.Add(Review);
        }
        return set;
    }
    public static void Require(ActorContext actor,bool write=false)
    {
        if(actor.EmployeeId is null || !actor.Permissions.Contains(write?Post:Read) || (write&&!actor.MfaSatisfied))
            throw new NIAWMS.Domain.Organization.RuleException("Forbidden");
    }
}
