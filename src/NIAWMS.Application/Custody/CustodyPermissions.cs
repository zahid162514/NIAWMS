using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Custody;
public static class CustodyPermissions
{
    public const string Read="Custody.Read",Operate="Custody.Operate",All="Custody.ReadAll",Department="Custody.ReadDepartment";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)
    {
        var result=new HashSet<string>();
        foreach(var role in roles)
        {
            if(role=="Employee")result.Add(Read);
            if(role=="DepartmentManager")result.UnionWith([Read,Department]);
            if(role is "WarehouseManager" or "WarehouseOperator")result.UnionWith([Read,All,Operate]);
            if(role=="Auditor")result.UnionWith([Read,All]);
        }
        return result;
    }
}
