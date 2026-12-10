using System.Text;

using NIAWMS.Application.Import;
using NIAWMS.Application.Inventory;
using NIAWMS.Application.Maintenance;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;

namespace NIAWMS.Application.Tests;

public sealed class PeopleDirectoryTests
{
    // This adapter implements no request operations. The three consumers must work with it alone.
    private sealed class DirectoryOnly(RequestPerson? result) : IPeopleDirectory
    {
        public List<Guid> Calls { get; } = [];
        public Task<RequestPerson?> PersonAsync(Guid userId)
        {
            Calls.Add(userId);
            return Task.FromResult(result);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrMismatchedEmployeePreservesEachUseCasesError(bool mismatch)
    {
        var workspace = new SyntheticWorkspace();
        var actor = new FixedActor("WarehouseOperator");
        var directory = new DirectoryOnly(mismatch ? new RequestPerson(Guid.NewGuid(), Guid.NewGuid(), "Mismatch") : null);
        var maintenance = new MaintenanceService(workspace, workspace, workspace, directory, workspace, workspace, actor, workspace, workspace);
        var reporting = new ReportingQueries(workspace, actor, directory, workspace);
        var importer = new PilotImporter(workspace, workspace, new StockPostingService(workspace, workspace, workspace, workspace, workspace, workspace), workspace, actor, workspace, workspace, workspace, new SyntheticImportPolicy(), directory);
        var csv = Encoding.UTF8.GetBytes("SourceKey,ItemCode,LocationCode,Quantity,Reference\none,HDMI,A,1,SYNTHETIC\n");
        var expected = mismatch ? "Forbidden" : "ActiveEmployeeRequired";
        Assert.Equal(expected, (await Assert.ThrowsAsync<RuleException>(() => maintenance.ListAsync(new()))).Code);
        Assert.Equal(expected, (await Assert.ThrowsAsync<RuleException>(() => reporting.ReadAsync(new()))).Code);
        Assert.Equal("ActiveEmployeeRequired", (await Assert.ThrowsAsync<RuleException>(() => importer.DryRunAsync(csv, "PILOT", ImportType.OpeningStock, DateOnly.FromDateTime(workspace.UtcNow.UtcDateTime)))).Code);
        Assert.Equal(Enumerable.Repeat(actor.Actor.UserId, 3).ToArray(), directory.Calls.ToArray());
        Assert.Empty(workspace.Audit);
        Assert.Empty(workspace.ImportBatches);
    }

    [Fact]
    public async Task AuthorizedReadersAndImporterAcceptDirectoryWithoutRequestOperations()
    {
        var workspace = new SyntheticWorkspace();
        var actor = new FixedActor("WarehouseOperator");
        var person = await workspace.PersonAsync(actor.Actor.UserId);
        Assert.NotNull(person);
        var directory = new DirectoryOnly(person);
        var maintenance = new MaintenanceService(workspace, workspace, workspace, directory, workspace, workspace, actor, workspace, workspace);
        var reporting = new ReportingQueries(workspace, actor, directory, workspace);
        var importer = new PilotImporter(workspace, workspace, new StockPostingService(workspace, workspace, workspace, workspace, workspace, workspace), workspace, actor, workspace, workspace, workspace, new SyntheticImportPolicy(), directory);
        Assert.Empty((await maintenance.ListAsync(new())).Rows);
        Assert.NotEmpty((await reporting.ReadAsync(new())).Data.Rows);
        var csv = Encoding.UTF8.GetBytes("SourceKey,ItemCode,LocationCode,Quantity,Reference\none,HDMI,A,1,SYNTHETIC\n");
        Assert.True((await importer.DryRunAsync(csv, "PILOT", ImportType.OpeningStock, DateOnly.FromDateTime(workspace.UtcNow.UtcDateTime))).Valid);
        Assert.Equal(Enumerable.Repeat(actor.Actor.UserId, 3).ToArray(), directory.Calls.ToArray());
        Assert.Empty(workspace.Audit);
        Assert.Empty(workspace.ImportBatches);
    }

    [Fact]
    public async Task SyntheticDirectoryRejectsUnknownInactiveEmployeeAndInactiveDepartment()
    {
        var workspace = new SyntheticWorkspace();
        IPeopleDirectory directory = workspace;
        var actor = FixedActor.ForRole("Employee");
        var employee = workspace.Employees.Single(e => e.Id == actor.EmployeeId);
        var department = workspace.Departments.Single(d => d.Id == employee.DepartmentId);
        Assert.Equal(new RequestPerson(employee.Id, employee.DepartmentId, employee.DisplayName), await directory.PersonAsync(actor.UserId));
        Assert.Null(await directory.PersonAsync(Guid.NewGuid()));
        employee.IsActive = false;
        Assert.Null(await directory.PersonAsync(actor.UserId));
        employee.IsActive = true;
        department.IsActive = false;
        Assert.Null(await directory.PersonAsync(actor.UserId));
    }
}
