using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public sealed record RequestScope(Guid EmployeeId,Guid DepartmentId,bool ReadAll,bool ReadDepartment);
