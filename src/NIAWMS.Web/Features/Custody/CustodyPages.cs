using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Web.Features.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Domain.Catalog;
using NIAWMS.Web.Controllers;
namespace NIAWMS.Web.Features.Custody;
public sealed record CustodiesPage(Page<CustodyRow> Data,CustodySearch Search,bool CanOperate);
public sealed record ApprovedIssuesPage(Page<RequestRow> Data,Guid? AssetId);
public sealed record CheckoutPage(IssuePreparation Data,CheckoutInput Input,string? Tag);
public sealed record ReturnPage(CustodyDetails Data,ReturnInput Input,IReadOnlyList<LocationChoice> Locations,string? Tag);
public sealed record CustodyRetry(string Action,Guid Id,CheckoutInput? Checkout,ReturnInput? Return);
public static class CustodyPresentation
{
    public static string Condition(AssetCondition value)=>value==AssetCondition.MissingComponents?"Missing components":value.ToString();
    public static string Error(string code)=>code switch
    {
        "WrongScannedAsset"=>"The scanned asset does not match this approved request or custody. Scan or enter the correct tag.",
        "RequestNotStarted"=>"The approved use period has not started. Equipment cannot be issued before the required start time.",
        "RequesterInactive"=>"The requester or their linked account/department is inactive. Resolve this before issue.",
        "RequesterDepartmentChanged"=>"The requester moved departments after submission. Cancel this request and obtain a new approval under the current department.",
        "AssetNotEligible"=>"This asset is archived, held out of service or has an unsafe stored condition. It cannot be issued.",
        "AssetHasOpenFault"=>"An unresolved fault blocks issue. Authorized maintenance clearance is required.",
        "AssetAlreadyIssued"=>"This asset already has open custody. Record its physical return before another checkout.",
        "CustodyAlreadyReturned"=>"This custody was already returned. Open its saved result; another return is not allowed.",
        "IssueConditionUnsafe"=>"Only good or fair equipment may be issued. Damage or missing components require a fault, not checkout.",
        "PhysicalReceiptRequired"=>"Confirm that you physically received the equipment. A missing asset cannot be returned through a status edit.",
        "MissingComponentsRequired"=>"Describe the missing components before recording this return.",
        "InspectionMismatch"=>"Damage or missing components cannot pass inspection. Select Failed and record the defect.",
        "InvalidReturn"=>"Choose a valid condition, inspection outcome and receiving location.",
        "InvalidField"=>"Enter the required inspection notes using at most 500 characters; missing-component notes also allow 500.",
        "ActiveLocationRequired"=>"Choose an active receiving location in an active warehouse.",
        _=>RequestPresentation.Error(code)
    };
}
