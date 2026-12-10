using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
namespace NIAWMS.Application.Import;
public sealed record ImportError(int Row,string Code);
public sealed record PilotRow(int Line,string Key,string Hash,string ItemCode,string LocationCode,string? Tag,string? Serial,string? Make,string? Model,AssetCondition? Condition,decimal? Quantity,string? Reference);
public sealed record PilotDocument(string Source,ImportType Type,string FileHash,string Digest,DateOnly? BusinessDate,IReadOnlyList<PilotRow> Rows,IReadOnlyList<ImportError> Errors);
public sealed record ImportValidation(PilotDocument Document,IReadOnlyList<ImportError> Errors){public bool Valid=>Errors.Count==0;}
public sealed record ImportSummary(Guid BatchId,int Rows,int NewlyApplied,int Replayed);
public sealed record ImportReferences(Guid ItemId,Guid LocationId,TrackingType TrackingType,string Unit,bool Active,decimal Balance=0);
