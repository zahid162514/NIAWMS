using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.Application.Maintenance;
public static class MaintenancePermissions
{
    public const string Read="Maintenance.Read",Report="Maintenance.Report",Work="Maintenance.Work",Manage="Maintenance.Manage",All="Maintenance.ReadAll",Department="Maintenance.ReadDepartment",Mfa="Maintenance.RequireMfa";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)
    {
        var result=new HashSet<string>();foreach(var role in roles)
        {
            if(NIAWMS.Application.Identity.Roles.Privileged.Contains(role))result.Add(Mfa);
            if(role=="Employee")result.UnionWith([Read,Report]);
            if(role=="DepartmentManager")result.UnionWith([Read,Report,Department]);
            if(role is "WarehouseManager" or "WarehouseOperator")result.UnionWith([Read,Report,Work,All]);
            if(role=="WarehouseManager")result.Add(Manage);
            if(role=="Auditor")result.UnionWith([Read,All]);
        }return result;
    }
}
