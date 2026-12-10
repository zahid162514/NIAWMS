using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Common.Transactions;
public sealed record OperationResult(Guid Id,decimal? Balance,string Kind);
