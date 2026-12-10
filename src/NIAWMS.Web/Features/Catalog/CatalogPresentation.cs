using NIAWMS.Web.Features.Assets;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Web.Features.Catalog;

public static class CatalogPresentation
{
    public static string Tracking(TrackingType type) => type == TrackingType.Serialized ? "Serialized equipment" : "Quantity stock";
    public static string UnitName(string unit) => unit switch
    { "EA" => "Each", "M" => "Metre", "KG" => "Kilogram", "L" => "Litre", _ => unit };
    public static string Section(MasterKind kind) => kind switch
    { MasterKind.Category => "categories", MasterKind.Warehouse => "warehouse", MasterKind.Location => "locations", _ => "setup" };
    public static string Kind(MasterKind kind) => kind switch
    { MasterKind.Category => "category", MasterKind.Warehouse => "warehouse", MasterKind.Location => "location", _ => "record" };
    public static string Prefix(MasterKind kind, Guid? id) => $"master-{kind}-{(id is null ? "new" : id.Value.ToString("N"))}-";
    public static string ListReturn(string? value) => value is { Length: <= 2048 }
        && (value == "/catalog" || value.StartsWith("/catalog?", StringComparison.Ordinal))
        && !value.Any(char.IsControl) ? value : "/catalog";

    public static string Error(string code) => code switch
    {
        "InvalidCode" => "Use a code containing only letters, numbers, hyphens or underscores (up to 64 characters).",
        "ActiveCategoryRequired" => "Select an active category before saving.",
        "InvalidTrackingUnit" => "Choose a supported unit. Serialized equipment must use EA (each).",
        "TrackingModelIsLocked" => "This item has existing references. Its tracking type and unit must stay unchanged.",
        "CategoryHasActiveItems" => "This category has active catalog items and must stay active.",
        "WarehouseHasLocations" => "This warehouse has storage locations and must stay active.",
        "LocationHasActiveAssets" => "This location has active asset records and must stay active.",
        "LocationHoldsStock" => "This location holds quantity stock and must stay active. Move or issue its stock before deactivating it.",
        "ActiveWarehouseRequired" => "Select an active warehouse before saving.",
        "PilotWarehouseAlreadyExists" => "The pilot supports one warehouse. Update the existing warehouse instead.",
        "CodeIsImmutable" => "The code cannot change after creation.",
        "WarehouseIsImmutable" => "A location's warehouse cannot change after creation.",
        "NewRecordMustBeActive" => "New records must start active.",
        "InvalidField" => "Enter a name with no more than 160 characters.",
        _ => AssetPresentation.Error(code)
    };

    public static string ErrorField(string code) => code switch
    {
        "DuplicateCode" or "InvalidCode" => "Code",
        "ActiveCategoryRequired" => "CategoryId",
        "InvalidTrackingUnit" => "UnitCode",
        "ActiveWarehouseRequired" => "WarehouseId",
        "InvalidField" => "Name",
        _ => ""
    };
}
