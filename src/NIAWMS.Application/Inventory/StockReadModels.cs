using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public sealed record StockSearch(string? Term=null,Guid? LocationId=null,bool HideZero=false,int Page=1);
public sealed record MovementSearch(Guid? ItemId=null,Guid? LocationId=null,int Page=1);
public sealed record StockRow(Guid ItemId,string ItemCode,string Item,Guid LocationId,string LocationCode,string Location,decimal Quantity,string UnitCode);
public sealed record StockChoice(Guid Id,string Code,string Name,string? Unit=null);
public sealed record StockLookups(IReadOnlyList<StockChoice> Items,IReadOnlyList<StockChoice> Locations,
    IReadOnlyList<StockChoice> Employees,IReadOnlyList<StockChoice> Departments,bool CanPost);
public sealed record StockTarget(StockChoice Item,StockChoice Location,decimal Balance);
public sealed record MovementRow(Guid Id,string Reference,StockMovementType Type,DateTimeOffset PostedAtUtc,
    string Item,string Location,decimal Delta,string UnitCode);
public sealed record MovementLeg(Guid ItemId,Guid LocationId,string Item,string Location,decimal Delta,string Unit,decimal BalanceAfter,decimal CurrentBalance);
public sealed record MovementDetails(StockMovement Movement,string Item,string Location,string? Recipient,decimal CurrentBalance)
{public IReadOnlyList<MovementLeg> Legs {get;init;}=[];}
