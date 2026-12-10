using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public static class CatalogPermissions
{
    public const string Read="Catalog.Read", Manage="Catalog.Manage", History="Assets.History";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)
    {
        var set=new HashSet<string>();
        foreach(var role in roles)
        {
            if(role is "WarehouseManager" or "WarehouseOperator") set.UnionWith([Read,Manage,History]);
            else if(role=="Auditor") set.UnionWith([Read,History]);
            else if(role is "Employee" or "DepartmentManager") set.Add(Read);
        }
        return set;
    }
}
