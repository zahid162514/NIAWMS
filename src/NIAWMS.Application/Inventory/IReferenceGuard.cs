using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public interface IReferenceGuard
{
    Task GuardAsync(IEnumerable<Guid> categoryIds,IEnumerable<Guid> itemIds,IEnumerable<Guid> warehouseIds,IEnumerable<Guid> locationIds);
}
