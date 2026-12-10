using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace NIAWMS.Infrastructure.Persistence;
internal static class SqlConflict
{
    public static bool IsUnique(Exception error,string name)
    {
        var sql=error as SqlException??error.InnerException as SqlException;
        return sql is not null&&sql.Number is 2601 or 2627&&sql.Message.Contains("'"+name+"'",StringComparison.Ordinal);
    }
    private static readonly string[] UniqueNames=[
        "UX_ImportRow_Source_Type_Key","UX_ImportBatch_Source_Type_Digest","UX_OperationReceipt_Actor_Operation_Key","UX_StockBalance_Item_Location","UX_Movement_Count","UX_Movement_Adjustment","UX_RequestDecision_Request","UX_Checkout_Request","UX_Custody_Checkout","UX_Custody_OneOpenPerAsset","UX_Return_Custody","UX_Ticket_SourceReturn",
        "IX_Assets_AssetTag","IX_CatalogItems_Code","IX_Categories_Code","IX_Warehouses_Code",
        "IX_StorageLocations_WarehouseId_Code","IX_Departments_Code","IX_Employees_EmployeeCode","IX_Employees_UserId",
        "UserNameIndex","RoleNameIndex","IX_StockMovements_Reference","IX_StockMovements_OperationReceiptId"];
    public static bool IsExpected(Exception error)
    {
        if(error is DbUpdateConcurrencyException)return true;
        var sql=error as SqlException??error.InnerException as SqlException;
        return sql is not null && (sql.Number==1205 || (sql.Number is 2601 or 2627
            && UniqueNames.Any(name=>sql.Message.Contains("'"+name+"'",StringComparison.Ordinal))));
    }
}
