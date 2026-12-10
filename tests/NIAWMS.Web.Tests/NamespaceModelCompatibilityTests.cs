using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Web.Tests;

public sealed class NamespaceModelCompatibilityTests
{
    [Fact]
    public void PersistedRequestAndCustodyEntityNamesRemainStable()
    {
        var options = new DbContextOptionsBuilder<NiawmsDbContext>()
            .UseSqlServer("Server=localhost;Database=Niawms_NamespaceModelOnly;Integrated Security=true;Encrypt=true")
            .Options;
        using var db = new NiawmsDbContext(options);
        foreach (var type in new[] { typeof(ApprovalDecision), typeof(EquipmentRequest),
                     typeof(AssetCustody), typeof(Checkout), typeof(ReturnRecord) })
        {
            Assert.Equal("NIAWMS.Domain.EquipmentOperations." + type.Name, db.Model.FindEntityType(type)?.Name);
        }
        // Metadata-only comparison. Does not open a database connection or apply migrations.
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
