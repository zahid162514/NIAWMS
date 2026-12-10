using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
namespace NIAWMS.Application.Import;
public interface IImportStore
{
    Task<ImportRow?> RowAsync(string source,ImportType type,string key,bool forUpdate=false);
    Task<ImportReferences?> ReferencesAsync(string itemCode,string locationCode);
    Task<ImportBatch?> BatchAsync(string source,ImportType type,string digest,bool forUpdate=false);
    Task<int> AcceptedAsync(Guid batchId);
    void Add(ImportBatch batch);
    void Add(ImportRow row);
}
