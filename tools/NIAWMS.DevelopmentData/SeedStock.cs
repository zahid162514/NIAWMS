using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Inventory;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.DevelopmentData;

internal sealed partial class SeedRunner
{
    private async Task Stock()
    {
        await As("demo.operator", async services =>
        {
            var stock = services.GetRequiredService<IStockService>();
            var reviews = services.GetRequiredService<IStockReviewService>();
            var recipient = Id("DEMO-D01");
            var date = DateOnly.FromDateTime(vault.StartedUtc.ToOffset(TimeSpan.FromHours(6)).DateTime);
            for (var number = 17; number <= 32; number++)
            {
                var item = Id($"DEMO-I{number:000}");
                foreach (var bin in new[] { "DEMO-B01-01", "DEMO-B01-02", "DEMO-B01-03", "DEMO-B01-04" })
                {
                    for (var delivery = 1; delivery <= 2; delivery++)
                    {
                        var step = $"receive-{number}-{bin}-{delivery}";
                        await Step(services, step, async () => (await stock.ReceiveAsync(new(item, Id(bin), delivery == 1 ? 500 + number * 10 : 200,
                            "SYNTHETIC delivery " + step, date, Key(step)))).MovementId);
                    }
                    var issue = $"issue-{number}-{bin}";
                    await Step(services, issue, async () => (await stock.IssueAsync(new(item, Id(bin), 5, null, recipient, "Synthetic departmental supplies", Key(issue)))).MovementId);
                }
                var transfer = $"transfer-{number}";
                await Step(services, transfer, async () => (await reviews.TransferAsync(new(item, Id("DEMO-B01-01"), Id("DEMO-B01-02"), 20,
                    "Synthetic replenishment within warehouse", null, Key(transfer)))).MovementId);
            }
        });
        for (var number = 17; number <= 32; number++)
        {
            var itemNumber = number;
            await As("demo.operator", async services =>
            {
                var db = services.GetRequiredService<NiawmsDbContext>();
                var reviews = services.GetRequiredService<IStockReviewService>();
                var item = Id($"DEMO-I{itemNumber:000}"); var bin = Id("DEMO-B01-01");
                var open = $"count-open-{itemNumber}";
                var countId = await Step(services, open, async () => (await reviews.OpenCountAsync(new(item, bin, Key(open)))).Id);
                await Step(services, $"count-submit-{itemNumber}", async () =>
                {
                    var count = await db.InventoryCounts.AsNoTracking().SingleAsync(c => c.Id == countId);
                    return (await reviews.SubmitCountAsync(new(count.Id, count.SnapshotQuantity - 2, "Synthetic physical count observation", count.RowVersion, Key($"count-submit-{itemNumber}")))).Id;
                });
                var proposal = $"adjust-{itemNumber}";
                await Step(services, proposal, async () => (await reviews.SubmitAdjustmentAsync(new(item, bin, 3,
                    "Synthetic independent correction proposal", null, Key(proposal)))).Id);
            });
            if (number % 2 == 0)
                await As("demo.reviewer", async services =>
                {
                    var db = services.GetRequiredService<NiawmsDbContext>();
                    var reviews = services.GetRequiredService<IStockReviewService>();
                    await Step(services, $"count-approve-{itemNumber}", async () =>
                    {
                        var countId = Id($"count-open-{itemNumber}");
                        var count = await db.InventoryCounts.AsNoTracking().SingleAsync(c => c.Id == countId);
                        return (await reviews.DecideCountAsync(new(count.Id, count.RowVersion, true, "Synthetic independent verification", Key($"count-approve-{itemNumber}")))).Id;
                    });
                    await Step(services, $"adjust-approve-{itemNumber}", async () =>
                    {
                        var proposalId = Id($"adjust-{itemNumber}");
                        var proposal = await db.AdjustmentProposals.AsNoTracking().SingleAsync(p => p.Id == proposalId);
                        return (await reviews.DecideAdjustmentAsync(new(proposal.Id, proposal.RowVersion, true, "Synthetic independent review", Key($"adjust-approve-{itemNumber}")))).Id;
                    });
                });
        }
    }
}
