using NIAWMS.Application.Catalog;
using NIAWMS.Web.Controllers;

namespace NIAWMS.Web.Features.Catalog;

public sealed record SetupPage(CatalogLookups Lookups, MasterInput? Draft = null, bool Conflict = false)
{
    public bool Matches(MasterInput input) => Draft is not null && Draft.Kind == input.Kind && Draft.Id == input.Id;
}

public sealed record MasterEditor(MasterInput Input, IReadOnlyList<NamedOption> Warehouses, bool HasErrors, bool Conflict, MasterInput? Current = null);
