using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.DevelopmentData;

internal sealed partial class SeedRunner
{
    private static readonly string[] DepartmentNames = ["Production", "IT", "Studio", "Events", "Operations", "Administration"];
    private static string EmployeeAccount(int department) => department == 0 ? "demo.employee" : $"demo.employee.{department + 1}";
    private static string ApproverAccount(int department) => $"demo.approver.{department + 1}";

    private async Task Identities()
    {
        await using (var scope = provider.CreateAsyncScope())
            await PrepareAccount(scope.ServiceProvider, "demo.admin", Roles.Administrator, null, true);
        await As("demo.admin", async services =>
        {
            var administration = services.GetRequiredService<IAdministrationService>();
            var db = services.GetRequiredService<NiawmsDbContext>();
            for (var department = 0; department < DepartmentNames.Length; department++)
            {
                var code = $"DEMO-D{department + 1:00}";
                var name = DepartmentNames[department];
                await Step(services, code, async () =>
                {
                    var existing = await db.Departments.SingleOrDefaultAsync(d => d.Code == code);
                    if (existing is null) await administration.SaveDepartmentAsync(null, code, "Synthetic " + name, true);
                    return await db.Departments.Where(d => d.Code == code).Select(d => d.Id).SingleAsync();
                });
            }
            for (var number = 1; number <= 48; number++)
            {
                var code = $"DEMO-E{number:000}";
                var department = (number - 1) / 8;
                await Step(services, code, async () =>
                {
                    if (!await db.Employees.AnyAsync(e => e.EmployeeCode == code))
                        await administration.SaveEmployeeAsync(null, code, $"Synthetic {DepartmentNames[department]} Person {number:000}", Id($"DEMO-D{department + 1:00}"), null, true);
                    return await db.Employees.Where(e => e.EmployeeCode == code).Select(e => e.Id).SingleAsync();
                });
            }
            foreach (var (name, role, employee) in new[]
            {
                ("demo.manager", "WarehouseManager", 1), ("demo.reviewer", "WarehouseManager", 2),
                ("demo.operator", "WarehouseOperator", 3), ("demo.auditor", "Auditor", 5)
            }) await PrepareAccount(services, name, role, Id($"DEMO-E{employee:000}"));
            for (var department = 0; department < 6; department++)
            {
                await PrepareAccount(services, EmployeeAccount(department), "Employee", Id($"DEMO-E{department * 8 + 4:000}"));
                await PrepareAccount(services, ApproverAccount(department), "DepartmentManager", Id($"DEMO-E{department * 8 + 6:000}"));
            }
        });
    }

    private async Task Catalog()
    {
        await As("demo.operator", async services =>
        {
            var catalog = services.GetRequiredService<ICatalogService>();
            var db = services.GetRequiredService<NiawmsDbContext>();
            var categories = new[] { "Cameras", "Computers", "Audio", "Lighting", "Studio equipment", "Cables", "Office supplies", "Maintenance supplies" };
            for (var number = 0; number < categories.Length; number++)
            {
                var code = $"DEMO-C{number + 1:00}"; var name = categories[number];
                await Step(services, code, async () => await db.Categories.Where(c => c.Code == code).Select(c => (Guid?)c.Id).SingleOrDefaultAsync()
                    ?? await catalog.SaveMasterAsync(new(MasterKind.Category, null, code, "Synthetic " + name, true, null, [])));
            }
            // The frozen pilot supports exactly one warehouse, with multiple bins.
            for (var warehouse = 1; warehouse <= 1; warehouse++)
            {
                var code = $"DEMO-W{warehouse:00}";
                var warehouseId = await Step(services, code, async () => await db.Warehouses.Where(w => w.Code == code).Select(w => (Guid?)w.Id).SingleOrDefaultAsync()
                    ?? await catalog.SaveMasterAsync(new(MasterKind.Warehouse, null, code, "Synthetic warehouse " + warehouse, true, null, [])));
                for (var bin = 1; bin <= 16; bin++)
                {
                    var binCode = $"DEMO-B{warehouse:00}-{bin:00}";
                    await Step(services, binCode, async () => await db.StorageLocations.Where(l => l.Code == binCode).Select(l => (Guid?)l.Id).SingleOrDefaultAsync()
                        ?? await catalog.SaveMasterAsync(new(MasterKind.Location, null, binCode, $"Synthetic warehouse {warehouse} bin {bin}", true, warehouseId, [])));
                }
            }
            var names = new[] { "Mirrorless camera", "Video camera", "Laptop", "Monitor", "Wireless microphone", "Audio recorder", "LED panel", "Light stand",
                "Tripod", "Teleprompter", "Camera lens", "Video switcher", "Network switch", "Projector", "Gimbal", "Portable speaker" };
            for (var number = 1; number <= 32; number++)
            {
                var code = $"DEMO-I{number:000}";
                var serialized = number <= 16;
                var category = serialized ? (number - 1) % 5 + 1 : (number - 17) % 3 + 6;
                var name = serialized ? names[number - 1] : new[] { "HDMI cable", "Network cable", "Cleaning fluid", "Cable ties" }[(number - 17) % 4] + $" type {number - 16}";
                var unit = serialized ? "EA" : new[] { "EA", "M", "L", "EA" }[(number - 17) % 4];
                await Step(services, code, async () => await db.CatalogItems.Where(i => i.Code == code).Select(i => (Guid?)i.Id).SingleOrDefaultAsync()
                    ?? await catalog.SaveItemAsync(new(null, code, "Synthetic " + name, Id($"DEMO-C{category:00}"), serialized ? TrackingType.Serialized : TrackingType.Quantity, unit, true, [])));
            }
            for (var number = 1; number <= 240; number++)
            {
                var tag = $"DEMO-ASSET-{number:0000}";
                var item = (number - 1) % 16 + 1; var warehouse = 1; var bin = (number - 1) % 16 + 1;
                await Step(services, tag, async () => await db.Assets.Where(a => a.AssetTag == tag).Select(a => (Guid?)a.Id).SingleOrDefaultAsync()
                    ?? await catalog.RegisterAssetAsync(new(Id($"DEMO-I{item:000}"), tag, $"SYNTHETIC-SERIAL-{number:0000}", "Synthetic Devices", names[item - 1] + $" {number:0000}", Id($"DEMO-B{warehouse:00}-{bin:00}"), number % 5 == 0 ? AssetCondition.Fair : AssetCondition.Good)));
            }
        });
    }
}
