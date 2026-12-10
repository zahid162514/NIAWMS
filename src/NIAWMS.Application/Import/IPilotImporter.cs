using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
namespace NIAWMS.Application.Import;
public interface IPilotImporter
{
    Task<ImportValidation> DryRunAsync(byte[] bytes,string source,ImportType type,DateOnly? businessDate);
    Task<ImportSummary> ApplyAsync(byte[] bytes,string source,ImportType type,DateOnly? businessDate,CancellationToken cancellationToken=default);
}
