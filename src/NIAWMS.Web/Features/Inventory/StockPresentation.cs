using NIAWMS.Application.Common.Pagination;
using System.Globalization;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Web.Controllers;

namespace NIAWMS.Web.Features.Inventory;
public sealed record StockIndexPage(Page<StockRow> Data,StockSearch Search,StockLookups Lookups);
public sealed record MovementIndexPage(Page<MovementRow> Data,MovementSearch Search);
public sealed record StockFormPage(StockPostInput Input,StockLookups Lookups,StockTarget? Target,bool Issue);
public sealed record StockBalancePreview(StockTarget Target,string Mode);
public static class StockPresentation
{
    public static string Quantity(decimal value)=>value.ToString("#,0.###",CultureInfo.InvariantCulture);
    public static string InputQuantity(decimal value)=>value.ToString(CultureInfo.InvariantCulture);
    public static string Delta(decimal value)=>(value>0?"+":"")+Quantity(value);
    public static string Error(string code)=>code switch
    {
        "InsufficientStock"=>"There is not enough stock in this location. No issue was posted.",
        "InvalidQuantity"=>"Enter a positive quantity with at most three decimal places and no more than 999999999999999.999.",
        "QuantityOutOfRange"=>"This posting would exceed the supported balance. Review the quantity.",
        "WholeUnitsRequired"=>"This item uses EA (each). Enter a whole quantity.",
        "RecipientRequired"=>"Choose one employee or one department, never both.",
        "ActiveRecipientRequired"=>"Choose an active employee in an active department, or an active department.",
        "QuantityItemRequired"=>"Choose an active quantity-managed catalog item. Serialized assets use their own workflow.",
        "InvalidStockTarget" or "ActiveLocationRequired" or "ActiveCategoryRequired"=>"The item or location is no longer available for posting. Review the setup before trying again.",
        "InvalidBusinessDate"=>"Choose a receipt business date no later than today in Asia/Dhaka.",
        "InvalidOperationKey"=>"The operation key is missing or invalid. Start a new transaction only after checking whether the previous one posted.",
        "IdempotencyConflict"=>"This operation key was already used with different information. Restore the original submission to retry, or deliberately start a new transaction.",
        "Conflict"=>"Another operation changed this record. Review the current stock, then retry with this same operation key.",
        "PostingOutcomeUnknown"=>"The posting outcome could not be confirmed. Retry the exact submission with this same operation key; do not start a second transaction.",
        "InvalidStockText"=>"Check the reference or reason and its length.",
        _=>"The posting could not be completed. Review the information before trying again."
    };
    public static string ErrorField(string code)=>code switch
    {
        "InvalidQuantity" or "QuantityOutOfRange" or "WholeUnitsRequired" or "InsufficientStock"=>"Quantity",
        "InvalidBusinessDate"=>"BusinessDate", "RecipientRequired" or "ActiveRecipientRequired"=>"RecipientChoice", _=>""
    };
}

