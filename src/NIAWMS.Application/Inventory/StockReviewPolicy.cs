using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;
public static class StockReviewPolicy
{
    public static void Require(ActorContext actor,bool review=false)
    {
        StockPermissions.Require(actor,true);
        if(review&&!actor.Permissions.Contains(StockPermissions.Review))throw new NIAWMS.Domain.Organization.RuleException("Forbidden");
    }
}

