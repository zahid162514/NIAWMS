using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Import;
public sealed class PilotImporter(IImportStore store,ICatalogStore catalog,IStockPostingService posting,IIdempotentExecutor executor,
    ICurrentActor current,IUnitOfWork unit,IAuditWriter audit,IClock clock,IImportPolicy policy,NIAWMS.Application.Organization.IPeopleDirectory people):IPilotImporter
{
    private async Task<ActorContext> Authorize(ImportType type)
    {
        var actor=await current.RequireAsync();
        if(actor.EmployeeId is null||!actor.MfaSatisfied||!actor.Permissions.Contains(type==ImportType.Assets?CatalogPermissions.Manage:StockPermissions.Post))throw new RuleException("Forbidden");
        var person=await people.PersonAsync(actor.UserId);if(person is null||person.Id!=actor.EmployeeId)throw new RuleException("ActiveEmployeeRequired");
        return actor;
    }
    public async Task<ImportValidation> DryRunAsync(byte[] bytes,string source,ImportType type,DateOnly? date)
    {
        await Authorize(type);var document=PilotCsv.Parse(bytes,source,type,date);var errors=document.Errors.ToList();
        var today=DateOnly.FromDateTime(clock.UtcNow.ToOffset(TimeSpan.FromHours(6)).DateTime);
        if(type==ImportType.OpeningStock?(date is null||date.Value.Year<2000||date>today):date is not null)errors.Add(new(0,"InvalidBusinessDate"));
        var totals=new Dictionary<(Guid Item,Guid Location),decimal>();
        foreach(var row in document.Rows)try
        {
            var references=await Validate(document,row);
            if(type==ImportType.OpeningStock&&references is not null)
            {
                var key=(references.ItemId,references.LocationId);decimal total;
                try{total=checked(totals.GetValueOrDefault(key,references.Balance)+row.Quantity!.Value);}catch(OverflowException){throw new RuleException("QuantityOutOfRange");}
                if(total>StockQuantity.Maximum)throw new RuleException("QuantityOutOfRange");totals[key]=total;
            }
        }
        catch(RuleException error){errors.Add(new(row.Line,error.Code));}
        return new(document,errors);
    }
    private async Task<ImportReferences?> Validate(PilotDocument document,PilotRow row)
    {
        var previous=await store.RowAsync(document.Source,document.Type,row.Key);
        if(previous is not null){Match(previous,row);return null;}
        var references=await store.ReferencesAsync(row.ItemCode,row.LocationCode);
        if(references is not {Active:true})throw new RuleException("ImportActiveReferencesRequired");
        if(document.Type==ImportType.Assets)
        {
            if(references.TrackingType!=TrackingType.Serialized)throw new RuleException("InvalidAssetRegistration");
            if(await catalog.AssetByTagAsync(row.Tag!) is not null)throw new RuleException("DuplicateTag");
        }
        else
        {
            if(references.TrackingType!=TrackingType.Quantity)throw new RuleException("QuantityItemRequired");
            StockQuantity.Require(row.Quantity!.Value,references.Unit);
        }
        return references;
    }
    private static OperationResult Match(ImportRow previous,PilotRow row)
    {
        if(previous.RowHash!=row.Hash)throw new RuleException("ImportSourceConflict");
        return new(previous.ResultId,previous.ResultBalance,previous.ResultKind);
    }
    public async Task<ImportSummary> ApplyAsync(byte[] bytes,string source,ImportType type,DateOnly? date,CancellationToken cancellationToken=default)
    {
        policy.RequireApply();var actor=await Authorize(type);
        var preview=await DryRunAsync(bytes,source,type,date);if(!preview.Valid)throw new RuleException("ImportValidationFailed");
        var document=preview.Document;
        var batch=await store.BatchAsync(document.Source,type,document.Digest);
        if(batch is null)
        {
            try{batch=await unit.ExecuteAsync(async()=>{
                actor=await Authorize(type);policy.RequireApply();
                var existing=await store.BatchAsync(document.Source,type,document.Digest,true);if(existing is not null)return existing;
                var created=new ImportBatch(document.Source,type,document.FileHash,document.Digest,actor.UserId,document.Rows.Count,clock.UtcNow);
                store.Add(created);audit.Stage(actor.UserId,"ImportStarted","ImportBatch",created.Id);return created;
            },cancellationToken);}
            catch(RuleException e)when(e.Code=="Conflict"){batch=await store.BatchAsync(document.Source,type,document.Digest);if(batch is null)throw;}
        }
        var added=0;var replayed=0;
        foreach(var row in document.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();policy.RequireApply();actor=await Authorize(type);
            var previous=await store.RowAsync(document.Source,type,row.Key);
            if(previous is not null){Match(previous,row);replayed++;continue;}
            var key=new Guid(Convert.FromHexString(PilotCsv.Hash(document.Source,type.ToString(),row.Key)).AsSpan(0,16));
            var applied=false;
            try
            {
                await executor.ExecuteResultAsync(new(actor.UserId,"Import.Row.v1",key,row.Hash),async receipt=>
                {
                    var fresh=await Authorize(type);policy.RequireApply();
                    var winner=await store.RowAsync(document.Source,type,row.Key,true);if(winner is not null)return Match(winner,row);
                    var references=await Validate(document,row)??throw new RuleException("Conflict");
                    OperationResult result;
                    if(type==ImportType.Assets)result=new(await CatalogService.StageAssetRegistrationAsync(catalog,audit,clock,fresh,
                        new(references.ItemId,row.Tag!,row.Serial,row.Make!,row.Model!,references.LocationId,row.Condition!.Value)),null,"Asset");
                    else
                    {
                        var posted=await posting.PostAsync(receipt,fresh,StockMovementType.Receipt,references.ItemId,references.LocationId,row.Quantity!.Value,date!.Value,row.Reference!,"",null,null);
                        result=new(posted.MovementId,posted.NewBalance,"Movement");
                    }
                    store.Add(new ImportRow(batch.Id,document.Source,type,row.Key,row.Hash,result.Id,result.Kind,result.Balance,receipt,clock.UtcNow));
                    audit.Stage(fresh.UserId,"ImportRowApplied","ImportBatch",batch.Id);applied=true;return result;
                });
            }
            catch(RuleException error)when(error.Code=="Conflict")
            {
                // Different operators have different receipt namespaces; durable provenance decides the winner.
                var winner=await store.RowAsync(document.Source,type,row.Key);if(winner is null)throw;Match(winner,row);applied=false;
            }
            if(applied)added++;else replayed++;
        }
        await unit.ExecuteAsync(async()=>{
            var fresh=await Authorize(type);policy.RequireApply();var locked=await store.BatchAsync(document.Source,type,document.Digest,true)??throw new RuleException("NotFound");
            if(locked.CompletedUtc is null){locked.Complete(fresh.UserId,await store.AcceptedAsync(locked.Id),clock.UtcNow);audit.Stage(fresh.UserId,"ImportCompleted","ImportBatch",locked.Id);}
            return true;
        },cancellationToken);
        return new(batch.Id,document.Rows.Count,added,replayed);
    }
}
