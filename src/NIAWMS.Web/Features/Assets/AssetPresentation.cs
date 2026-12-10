using Microsoft.AspNetCore.Mvc.Rendering;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Web.Features.Assets;

public sealed record StatusText(string Label, string Tone);

public static class AssetPresentation
{
    public static StatusText Service(ServiceStatus status) => status switch
    {
        ServiceStatus.InService => new("In service", "success"),
        ServiceStatus.Unavailable => new("Unavailable", "warning"),
        ServiceStatus.UnderMaintenance => new("Under maintenance", "warning"),
        ServiceStatus.Lost => new("Lost", "danger"),
        ServiceStatus.Retired => new("Retired", "neutral"),
        _ => new("Unknown state", "neutral")
    };

    public static string Event(string action) => action switch
    {
        "AssetRegistered" => "Asset registered",
        "AssetDetailsEdited" => "Details updated",
        "AssetArchived" => "Asset archived",
        "AssetCheckedOut" => "Equipment handed over",
        "AssetReturned" => "Physical return inspected",
        _ => "Asset activity recorded"
    };

    public static string? Invalid(this IHtmlHelper html, string field) =>
        html.ViewData.ModelState.TryGetValue(field, out var value) && value.Errors.Count > 0 ? "true" : null;

    // Only the asset list can be a browse return target. Never accept arbitrary local or external redirects.
    public static string ListReturn(string? value) => value is { Length: <= 2048 }
        && (value == "/assets" || value.StartsWith("/assets?", StringComparison.Ordinal))
        && !value.Any(char.IsControl) ? value : "/assets";

    public static string Error(string code) => code switch
    {
        "Conflict" => "This record changed. Reload it and review your changes before saving again.",
        "DuplicateTag" => "This asset tag already exists. Choose a different tag.",
        "DuplicateCode" => "This code already exists. Choose a different code.",
        "Forbidden" => "Your account cannot perform this action.",
        "NotFound" => "The record could not be found or is no longer available to you.",
        "InvalidReportFilter" => "Choose a supported report, filter and sort. Search is limited to 100 characters.",
        "InvalidReportDates" => "Choose a date range of 1 to 366 days, from 2000 through 2099. The end date is exclusive.",
        "ActiveItemRequired" => "Select an active catalog item.",
        "ActiveLocationRequired" => "Select an active location in the pilot warehouse.",
        "SerializedItemRequired" => "Select a serialized equipment item.",
        "InvalidCode" => "Use a tag containing only letters, numbers, hyphens or underscores (up to 64 characters).",
        "InvalidAssetRegistration" => "Choose serialized equipment and a valid initial condition.",
        "AssetArchived" => "This asset is archived and cannot be edited.",
        "AssetCannotBeArchived" => "Only an active asset in service can be archived. Resolve service holds first.",
        "AssetHasOpenOperations" => "This asset has open custody or a fault. Record its physical return and resolve service work before archiving.",
        _ => "Check the information and the record's current state, then try again."
    };
}
