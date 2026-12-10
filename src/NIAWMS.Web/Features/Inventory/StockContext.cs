using NIAWMS.Application.Inventory;

namespace NIAWMS.Web.Features.Inventory;

public sealed record StockContext(StockTarget Target, string Label, bool IsStatus);
