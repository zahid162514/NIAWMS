namespace NIAWMS.Application.Identity;

public static class Roles
{
    public const string Administrator = "SystemAdministrator";
    public static readonly string[] All = [Administrator, "WarehouseManager", "WarehouseOperator", "DepartmentManager", "Employee", "Auditor"];
    public static readonly string[] Privileged = [Administrator, "WarehouseManager", "WarehouseOperator", "DepartmentManager"];
}

