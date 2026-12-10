using System.Text;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Import;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class PilotImportTests
{
    private readonly SyntheticWorkspace d=new();private readonly FixedActor actor=new("WarehouseOperator");private readonly SyntheticImportPolicy policy=new();
    private IPilotImporter App=>new PilotImporter(d,d,new StockPostingService(d,d,d,d,d,d),d,actor,d,d,d,policy,d);
    [Fact]public async Task WholeFilePreflightRejectsCumulativeBalanceOverflow()
    {
        var bytes=Stock("one,HDMI,A,999999999999999,REF\ntwo,HDMI,A,1,REF");
        Assert.Contains((await App.DryRunAsync(bytes,"PILOT",ImportType.OpeningStock,Date)).Errors,e=>e.Code=="QuantityOutOfRange");
        await Assert.ThrowsAsync<RuleException>(()=>App.ApplyAsync(bytes,"PILOT",ImportType.OpeningStock,Date));Assert.Empty(d.ImportBatches);
    }
    private static readonly DateOnly Date=new(2026,1,1);
    private static byte[] Stock(string body="one,HDMI,A,10,SYNTHETIC-OPENING")=>Encoding.UTF8.GetBytes("SourceKey,ItemCode,LocationCode,Quantity,Reference\n"+body+"\n");
    private static byte[] Asset(string body="one,CAMERA,CAM-NEW,SYNTH-NEW,Demo,Model,A,Good")=>Encoding.UTF8.GetBytes("SourceKey,ItemCode,AssetTag,SerialNumber,Make,Model,LocationCode,Condition\n"+body+"\n");
    [Fact]public async Task DryRunWritesNothingAndOpeningReplaySurvivesDifferentOperatorAndBatch()
    {
        Assert.True((await App.DryRunAsync(Stock(),"pilot",ImportType.OpeningStock,Date)).Valid);Assert.Empty(d.Audit);Assert.Empty(d.ImportBatches);Assert.Empty(d.Receipts);Assert.Empty(d.Balances);
        var first=await App.ApplyAsync(Stock(),"pilot",ImportType.OpeningStock,Date);Assert.Equal(1,first.NewlyApplied);Assert.Equal(10,d.Balances.Values.Single().Quantity);Assert.Single(d.Movements);Assert.Single(d.ImportRows);
        actor.Actor=FixedActor.ForRole("WarehouseManager");var replay=await App.ApplyAsync(Stock("ONE,HDMI,A,10.000,SYNTHETIC-OPENING"),"PILOT",ImportType.OpeningStock,Date);
        Assert.Equal(0,replay.NewlyApplied);Assert.Equal(1,replay.Replayed);Assert.NotEqual(first.BatchId,replay.BatchId);Assert.Single(d.Movements);Assert.Single(d.Receipts);Assert.Equal(2,d.ImportBatches.Count);
        var batch=d.ImportBatches[first.BatchId];Assert.NotNull(batch.CompletedUtc);Assert.Equal(1,batch.AcceptedRows);
    }
    [Fact]public async Task ChangedSourceHashCannotApplyUnderAnotherOperator()
    {
        await App.ApplyAsync(Stock(),"PILOT",ImportType.OpeningStock,Date);actor.Actor=FixedActor.ForRole("WarehouseManager");
        var preview=await App.DryRunAsync(Stock("one,HDMI,A,11,SYNTHETIC-OPENING"),"pilot",ImportType.OpeningStock,Date);Assert.Contains(preview.Errors,e=>e.Code=="ImportSourceConflict"&&e.Row==2);
        Assert.Equal("ImportValidationFailed",(await Assert.ThrowsAsync<RuleException>(()=>App.ApplyAsync(Stock("one,HDMI,A,11,SYNTHETIC-OPENING"),"PILOT",ImportType.OpeningStock,Date))).Code);Assert.Single(d.Movements);Assert.Equal(10,d.Balances.Values.Single().Quantity);
    }
    [Fact]public async Task InterruptedRowsRollBackBusinessProvenanceAuditAndReceiptThenResume()
    {
        var bytes=Stock("one,HDMI,A,10,SYNTHETIC-ONE\ntwo,HDMI,A,20,SYNTHETIC-TWO");d.FailImportAfterRows=1;
        await Assert.ThrowsAsync<IOException>(()=>App.ApplyAsync(bytes,"PILOT",ImportType.OpeningStock,Date));
        Assert.Single(d.Movements);Assert.Single(d.ImportRows);Assert.Single(d.Receipts);Assert.Equal(10,d.Balances.Values.Single().Quantity);Assert.Null(d.ImportBatches.Values.Single().CompletedUtc);
        Assert.Single(d.Audit,a=>a.Action=="StockReceived");Assert.Single(d.Audit,a=>a.Action=="ImportRowApplied");d.FailImportAfterRows=null;
        var resumed=await App.ApplyAsync(bytes,"PILOT",ImportType.OpeningStock,Date);Assert.Equal(1,resumed.NewlyApplied);Assert.Equal(1,resumed.Replayed);Assert.Equal(30,d.Balances.Values.Single().Quantity);Assert.Equal(2,d.ImportRows.Count);Assert.Equal(2,d.ImportBatches.Values.Single().AcceptedRows);
    }
    [Fact]public async Task AssetRegistrationAndProvenanceRollbackTogether()
    {
        d.FailBeforeCompletion=true;await Assert.ThrowsAsync<IOException>(()=>App.ApplyAsync(Asset(),"PILOT",ImportType.Assets,null));Assert.Equal(2,d.Assets.Count);Assert.Empty(d.ImportRows);Assert.Empty(d.Receipts);Assert.DoesNotContain(d.Audit,a=>a.Action=="AssetRegistered");
        d.FailBeforeCompletion=false;var first=await App.ApplyAsync(Asset(),"PILOT",ImportType.Assets,null);var second=await App.ApplyAsync(Asset(),"PILOT",ImportType.Assets,null);
        Assert.Equal(first.BatchId,second.BatchId);Assert.Equal(1,second.Replayed);Assert.Equal(3,d.Assets.Count);Assert.Empty(d.Balances);Assert.Empty(d.Movements);Assert.Equal("Asset",d.ImportRows.Values.Single().ResultKind);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")][InlineData("SystemAdministrator")]
    public async Task UnauthorizedRolesCannotEvenDryRun(string role)
    {actor.Actor=FixedActor.ForRole(role);Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DryRunAsync(Stock(),"PILOT",ImportType.OpeningStock,Date))).Code);Assert.Empty(d.ImportBatches);}
    [Fact]public async Task MfaAndMaintenanceAreRequiredForApply()
    {
        actor.Actor=actor.Actor with{MfaSatisfied=false};await Assert.ThrowsAsync<RuleException>(()=>App.DryRunAsync(Stock(),"PILOT",ImportType.OpeningStock,Date));
        actor.Actor=FixedActor.ForRole("WarehouseOperator");policy.Enabled=false;Assert.True((await App.DryRunAsync(Stock(),"PILOT",ImportType.OpeningStock,Date)).Valid);
        Assert.Equal("ImportMaintenanceModeRequired",(await Assert.ThrowsAsync<RuleException>(()=>App.ApplyAsync(Stock(),"PILOT",ImportType.OpeningStock,Date))).Code);Assert.Empty(d.ImportBatches);
    }
    [Theory]
    [InlineData("one,HDMI,A,1.1,REF","WholeUnitsRequired")]
    [InlineData("one,HDMI,UNKNOWN,1,REF","ImportActiveReferencesRequired")]
    [InlineData("one,CAMERA,A,1,REF","QuantityItemRequired")]
    [InlineData("one,HDMI,A,-1,REF","InvalidQuantity")]
    [InlineData("one,HDMI,A,1,REF\nONE,HDMI,A,1,REF","ImportDuplicateSourceKey")]
    public async Task AnyInvalidRowPreventsTheEntireApply(string body,string error)
    {
        var bytes=Stock(body);var validation=await App.DryRunAsync(bytes,"PILOT",ImportType.OpeningStock,Date);Assert.Contains(validation.Errors,e=>e.Code==error);
        await Assert.ThrowsAsync<RuleException>(()=>App.ApplyAsync(bytes,"PILOT",ImportType.OpeningStock,Date));Assert.Empty(d.ImportBatches);Assert.Empty(d.Movements);
    }
    [Fact]public async Task CsvEncodingHeadersQuotesLimitsAndDatesAreStrict()
    {
        Assert.Equal("ImportUtf8Required",Assert.Throws<RuleException>(()=>PilotCsv.Parse([0xFF],"PILOT",ImportType.Assets,null)).Code);
        Assert.Throws<RuleException>(()=>PilotCsv.Parse(new byte[PilotCsv.MaximumBytes+1],"PILOT",ImportType.Assets,null));
        Assert.Throws<RuleException>(()=>PilotCsv.Parse(Encoding.UTF8.GetBytes("bad,header\na,b"),"PILOT",ImportType.Assets,null));
        Assert.Throws<RuleException>(()=>PilotCsv.Parse(Stock("one,HDMI,A,1,\"unclosed"),"PILOT",ImportType.OpeningStock,Date));
        var quoted=await App.DryRunAsync(Asset("one,CAMERA,CAM-NEW,SYNTH-NEW,\"Demo, Ltd\",\"Model \"\"A\"\"\",A,Good"),"PILOT",ImportType.Assets,null);Assert.True(quoted.Valid);Assert.Equal("Demo, Ltd",quoted.Document.Rows.Single().Make);
        Assert.Contains((await App.DryRunAsync(Stock(),"PILOT",ImportType.OpeningStock,null)).Errors,e=>e.Code=="InvalidBusinessDate");
        Assert.Contains((await App.DryRunAsync(Stock(),"PILOT",ImportType.OpeningStock,new(2099,1,1))).Errors,e=>e.Code=="InvalidBusinessDate");
    }
}
