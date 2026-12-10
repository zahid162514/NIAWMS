using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public static class RequestPermissions
{
    public const string Read="Requests.Read",Create="Requests.Create",Decide="Requests.Decide",All="Requests.ReadAll",Department="Requests.ReadDepartment",Mfa="Requests.RequireMfa";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)
    {
        var result=new HashSet<string>();
        foreach(var role in roles)
        {
            if(Roles.Privileged.Contains(role))result.Add(Mfa);
            if(role=="Employee")result.UnionWith([Read,Create]);
            if(role=="DepartmentManager")result.UnionWith([Read,Create,Decide,Department,Mfa]);
            if(role is "WarehouseManager" or "WarehouseOperator")result.UnionWith([Read,Create,All,Mfa]);
            if(role=="Auditor")result.UnionWith([Read,All]);
        }
        return result;
    }
}
