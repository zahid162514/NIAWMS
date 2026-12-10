using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Maintenance;
using NIAWMS.Application.Requests;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.DevelopmentData;

internal sealed partial class SeedRunner
{
    private async Task Equipment()
    {
        for (var number = 0; number < 84; number++)
        {
            var requestNumber = number; var department = number % 6; var stage = number / 12;
            var assetId = Id($"DEMO-ASSET-{number + 1:0000}");
            await As(EmployeeAccount(department), async services =>
            {
                var requests = services.GetRequiredService<IRequestService>();
                var db = services.GetRequiredService<NiawmsDbContext>();
                var draft = $"request-{requestNumber}";
                var id = await Step(services, draft, async () => (await requests.SaveAsync(new(null, assetId,
                    $"Synthetic {DepartmentNames[department]} equipment booking {requestNumber + 1:000}", vault.StartedUtc.AddHours(-1), vault.StartedUtc.AddDays(7 + requestNumber % 14), [], Key(draft)))).Id);
                if (stage >= 1)
                    await Step(services, $"request-submit-{requestNumber}", async () =>
                    {
                        var request = await db.EquipmentRequests.AsNoTracking().SingleAsync(r => r.Id == id);
                        return (await requests.SubmitAsync(new(id, request.RowVersion, Key($"request-submit-{requestNumber}")))).Id;
                    });
                if (stage == 4)
                    await Step(services, $"request-cancel-{requestNumber}", async () =>
                    {
                        var request = await db.EquipmentRequests.AsNoTracking().SingleAsync(r => r.Id == id);
                        return (await requests.CancelAsync(new(id, request.RowVersion, Key($"request-cancel-{requestNumber}"), "Synthetic booking no longer required"))).Id;
                    });
            });
            if (stage >= 2 && stage != 4)
                await As(ApproverAccount(department), async services =>
                {
                    await Step(services, $"request-decide-{requestNumber}", async () =>
                    {
                        var id = Id($"request-{requestNumber}");
                        var request = await services.GetRequiredService<NiawmsDbContext>().EquipmentRequests.AsNoTracking().SingleAsync(r => r.Id == id);
                        return (await services.GetRequiredService<IRequestService>().DecideAsync(new(id, request.RowVersion,
                            Key($"request-decide-{requestNumber}"), stage == 3 ? "Synthetic request rejected for scheduling" : "Synthetic department approval", stage != 3))).Id;
                    });
                });
            if (stage >= 5)
                await As("demo.operator", async services =>
                {
                    var db = services.GetRequiredService<NiawmsDbContext>();
                    var custody = services.GetRequiredService<ICustodyService>();
                    var custodyId = await Step(services, $"checkout-{requestNumber}", async () =>
                    {
                        var id = Id($"request-{requestNumber}");
                        var request = await db.EquipmentRequests.AsNoTracking().SingleAsync(r => r.Id == id);
                        var asset = await db.Assets.AsNoTracking().SingleAsync(a => a.Id == assetId);
                        return (await custody.CheckoutAsync(new(id, assetId, asset.Condition, request.RowVersion, asset.RowVersion, Key($"checkout-{requestNumber}")))).Id;
                    });
                    if (stage == 6)
                        await Step(services, $"return-{requestNumber}", async () =>
                        {
                            var details = await custody.DetailsAsync(custodyId); var damaged = requestNumber % 2 == 1;
                            return (await custody.ReturnAsync(new(custodyId, assetId, Id("DEMO-B01-01"), damaged ? AssetCondition.Damaged : AssetCondition.Good,
                                "", damaged ? InspectionOutcome.Failed : InspectionOutcome.Passed,
                                damaged ? "Synthetic damaged casing noted at physical return" : "Synthetic receiving inspection passed", true,
                                details.Custody.RowVersion, details.AssetVersion, details.RequestVersion, Key($"return-{requestNumber}")))).Id;
                        });
                });
        }
        for (var number = 100; number < 112; number++)
        {
            var assetNumber = number; var assetId = Id($"DEMO-ASSET-{number:0000}");
            await As("demo.operator", async services =>
            {
                var maintenance = services.GetRequiredService<IMaintenanceService>();
                await Step(services, $"fault-{assetNumber}", async () =>
                {
                    var asset = await maintenance.AssetAsync(assetId);
                    return (await maintenance.ReportAsync(new(assetId, "Synthetic service fault: intermittent equipment check", asset.Asset.RowVersion, Key($"fault-{assetNumber}")))).Id;
                });
                if (assetNumber % 2 == 0)
                    await Step(services, $"inspect-{assetNumber}", async () =>
                    {
                        var details = await maintenance.TicketAsync(Id($"fault-{assetNumber}"));
                        return (await maintenance.InspectAsync(new(details.Ticket.Id, "Synthetic workshop inspection passed", InspectionOutcome.Passed,
                            details.Ticket.RowVersion, details.Context.Asset.RowVersion, Key($"inspect-{assetNumber}")))).Id;
                    });
            });
            if (number % 4 == 0)
                await As("demo.manager", async services =>
                {
                    var maintenance = services.GetRequiredService<IMaintenanceService>();
                    await Step(services, $"close-{assetNumber}", async () =>
                    {
                        var details = await maintenance.TicketAsync(Id($"fault-{assetNumber}"));
                        return (await maintenance.CloseAsync(new(details.Ticket.Id, "Synthetic repair verified and fault closed", InspectionOutcome.Passed,
                            details.Ticket.RowVersion, details.Context.Asset.RowVersion, Key($"close-{assetNumber}")))).Id;
                    });
                    await Step(services, $"clear-{assetNumber}", async () =>
                    {
                        var asset = await maintenance.AssetAsync(assetId);
                        return (await maintenance.ClearAsync(new(assetId, "Synthetic final clearance inspection", asset.Asset.RowVersion, Key($"clear-{assetNumber}"), InspectionOutcome.Passed, AssetCondition.Good))).Id;
                    });
                });
        }
    }
}
