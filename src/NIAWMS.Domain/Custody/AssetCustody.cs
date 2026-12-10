using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.EquipmentOperations;
public sealed class AssetCustody
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid CheckoutId {get;private set;}
    public Guid AssetId {get;private set;}
    public Guid EmployeeId {get;private set;}
    public Guid DepartmentIdAtIssue {get;private set;}
    public DateTimeOffset OpenedAtUtc {get;private set;}
    public DateTimeOffset? ClosedAtUtc {get;private set;}
    public byte[] RowVersion {get;set;}=[];
    private AssetCustody(){}
    public AssetCustody(Checkout checkout)
    {CheckoutId=checkout.Id;AssetId=checkout.AssetId;EmployeeId=checkout.EmployeeId;DepartmentIdAtIssue=checkout.DepartmentIdAtIssue;OpenedAtUtc=checkout.IssuedAtUtc;}
    public void Close(byte[] version,DateTimeOffset now)
    {
        CatalogRules.RequireVersion(RowVersion,version);
        if(ClosedAtUtc is not null)throw new RuleException("CustodyAlreadyReturned");
        if(now<OpenedAtUtc)throw new RuleException("InvalidReturn");
        ClosedAtUtc=now;
    }
}
