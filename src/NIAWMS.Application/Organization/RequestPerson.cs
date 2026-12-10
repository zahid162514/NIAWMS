using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Organization;
public sealed record RequestPerson(Guid Id,Guid DepartmentId,string Name);
