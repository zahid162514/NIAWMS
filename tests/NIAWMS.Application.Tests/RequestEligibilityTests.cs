using NIAWMS.Application.Requests;

using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class RequestEligibilityTests
{
    [Fact]public async Task AdministratorEmployeeCombinationStillRequiresPrivilegedMfa()
    {
        var d=new SyntheticWorkspace();var actor=new FixedActor("Employee");actor.Actor=actor.Actor with{Permissions=RequestPermissions.ForRoles(["SystemAdministrator","Employee"]),MfaSatisfied=false};
        var app=new RequestService(d,actor,d,d,d);
        Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>app.SaveAsync(new(null,d.Assets.Keys.First(),"Synthetic",d.UtcNow,d.UtcNow.AddDays(1),[],Guid.NewGuid())))).Code);
        Assert.Empty(d.Requests);
    }
    [Fact]public async Task InactiveAssetIsRecheckedAtSubmissionAndFailedCommandHasNoReceiptOrAudit()
    {
        var d=new SyntheticWorkspace();var actor=new FixedActor("Employee");var app=new RequestService(d,actor,d,d,d);var asset=d.Assets.Values.First();
        var result=await app.SaveAsync(new(null,asset.Id,"Synthetic recording",d.UtcNow.AddHours(1),d.UtcNow.AddDays(1),[],Guid.NewGuid()));var r=d.Requests[result.Id];var audits=d.Audit.Count;var receipts=d.Receipts.Count;
        asset.Deactivate(asset.RowVersion,d.UtcNow);var command=new RequestActionCommand(r.Id,r.RowVersion.ToArray(),Guid.NewGuid());
        Assert.Equal("InvalidRequestAsset",(await Assert.ThrowsAsync<RuleException>(()=>app.SubmitAsync(command))).Code);
        Assert.Equal(audits,d.Audit.Count);Assert.Equal(receipts,d.Receipts.Count);Assert.Null(d.Requests[r.Id].SubmittedAtUtc);Assert.DoesNotContain((await app.AssetsAsync(null)).Rows,a=>a.Id==asset.Id);
    }
    [Fact]public async Task EmptyKeyAndMissingPersonCannotCreateAnyDraft()
    {
        var d=new SyntheticWorkspace();var actor=new FixedActor("Employee");var app=new RequestService(d,actor,d,d,d);var command=new SaveDraftCommand(null,d.Assets.Keys.First(),"Synthetic",d.UtcNow,d.UtcNow.AddDays(1),[],Guid.Empty);
        Assert.Equal("InvalidOperationKey",(await Assert.ThrowsAsync<RuleException>(()=>app.SaveAsync(command))).Code);
        d.Employees.RemoveAll(e=>e.Id==actor.Actor.EmployeeId);Assert.Equal("ActiveEmployeeRequired",(await Assert.ThrowsAsync<RuleException>(()=>app.SaveAsync(command with{OperationKey=Guid.NewGuid()}))).Code);Assert.Empty(d.Requests);Assert.Empty(d.Receipts);Assert.Empty(d.Audit);
    }
}
