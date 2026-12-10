using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NIAWMS.Application.Import;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Import;
public sealed class ImportPolicy(IConfiguration config):IImportPolicy
{
    public void RequireApply()
    {if(!config.GetValue<bool>("Imports:Enabled")||!config.GetValue<bool>("Operations:MaintenanceMode")||config.GetValue<bool>("Operations:ReadOnly"))throw new RuleException("ImportMaintenanceModeRequired");}
}
public sealed class SqlImportStore(NiawmsDbContext db):IImportStore
{
    private void RequireTransaction(){if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Import locks require transaction.");}
    public Task<ImportRow?> RowAsync(string source,ImportType type,string key,bool forUpdate=false)
    {
        if(forUpdate)RequireTransaction();
        var q=forUpdate?db.ImportRows.FromSqlInterpolated($"SELECT * FROM [ImportRows] WITH (UPDLOCK,HOLDLOCK) WHERE [SourceSystem]={source} AND [RecordType]={type.ToString()} AND [SourceKey]={key}"):db.ImportRows.AsNoTracking();
        return q.SingleOrDefaultAsync(r=>r.SourceSystem==source&&r.RecordType==type&&r.SourceKey==key);
    }
    public async Task<ImportReferences?> ReferencesAsync(string itemCode,string locationCode)
    {
        var rows=await (from i in db.CatalogItems.AsNoTracking() join c in db.Categories on i.CategoryId equals c.Id
            from l in db.StorageLocations join w in db.Warehouses on l.WarehouseId equals w.Id
            where i.Code==itemCode&&l.Code==locationCode
            select new ImportReferences(i.Id,l.Id,i.TrackingType,i.UnitCode,i.IsActive&&c.IsActive&&l.IsActive&&w.IsActive,
                db.StockBalances.Where(b=>b.CatalogItemId==i.Id&&b.StorageLocationId==l.Id).Select(b=>b.Quantity).FirstOrDefault())).Take(2).ToArrayAsync();
        if(rows.Length>1)throw new RuleException("ImportAmbiguousLocation");return rows.SingleOrDefault();
    }
    public Task<ImportBatch?> BatchAsync(string source,ImportType type,string digest,bool forUpdate=false)
    {
        if(forUpdate)RequireTransaction();
        var q=forUpdate?db.ImportBatches.FromSqlInterpolated($"SELECT * FROM [ImportBatches] WITH (UPDLOCK,HOLDLOCK) WHERE [SourceSystem]={source} AND [RecordType]={type.ToString()} AND [Digest]={digest}"):db.ImportBatches.AsNoTracking();
        return q.SingleOrDefaultAsync(b=>b.SourceSystem==source&&b.RecordType==type&&b.Digest==digest);
    }
    public Task<int> AcceptedAsync(Guid batchId)=>db.ImportRows.CountAsync(r=>r.BatchId==batchId);
    public void Add(ImportBatch batch)=>db.ImportBatches.Add(batch);
    public void Add(ImportRow row)=>db.ImportRows.Add(row);
}
