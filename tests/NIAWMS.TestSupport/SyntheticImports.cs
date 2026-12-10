using NIAWMS.Application.Import;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:IImportStore
{
    public Dictionary<Guid,ImportBatch> ImportBatches {get;}=[];
    public Dictionary<(string Source,ImportType Type,string Key),ImportRow> ImportRows {get;}=[];
    public int? FailImportAfterRows {get;set;}
    public Task<ImportRow?> RowAsync(string source,ImportType type,string key,bool forUpdate=false)=>Task.FromResult(ImportRows.GetValueOrDefault((source,type,key)));
    public Task<ImportReferences?> ReferencesAsync(string itemCode,string locationCode)
    {
        var item=Items.Values.SingleOrDefault(i=>i.Code==itemCode);var locations=Locations.Values.Where(l=>l.Code==locationCode).ToArray();
        if(locations.Length>1)throw new RuleException("ImportAmbiguousLocation");var location=locations.SingleOrDefault();
        return Task.FromResult<ImportReferences?>(item is null||location is null?null:new(item.Id,location.Id,item.TrackingType,item.UnitCode,item.IsActive&&Categories[item.CategoryId].IsActive&&location.IsActive&&Warehouses[location.WarehouseId].IsActive,Balances.GetValueOrDefault((item.Id,location.Id))?.Quantity??0));
    }
    public Task<ImportBatch?> BatchAsync(string source,ImportType type,string digest,bool forUpdate=false)=>Task.FromResult(ImportBatches.Values.SingleOrDefault(b=>b.SourceSystem==source&&b.RecordType==type&&b.Digest==digest));
    public Task<int> AcceptedAsync(Guid batchId)=>Task.FromResult(ImportRows.Values.Count(r=>r.BatchId==batchId));
    public void Add(ImportBatch batch){batch.RowVersion=Next();ImportBatches.Add(batch.Id,batch);}
    public void Add(ImportRow row)
    {
        ImportRows.Add((row.SourceSystem,row.RecordType,row.SourceKey),row);
        if(FailImportAfterRows is {} after&&ImportRows.Count>after)throw new IOException("Synthetic failure while staging provenance");
    }
}
public sealed class SyntheticImportPolicy:IImportPolicy
{
    public bool Enabled {get;set;}=true;
    public void RequireApply(){if(!Enabled)throw new RuleException("ImportMaintenanceModeRequired");}
}
