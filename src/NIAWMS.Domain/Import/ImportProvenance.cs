using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Import;
public enum ImportType { Assets=1,OpeningStock=2 }
public sealed class ImportBatch
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public string SourceSystem {get;private set;}="";
    public ImportType RecordType {get;private set;}
    public string FileHash {get;private set;}="";
    public string Digest {get;private set;}="";
    public Guid CreatedBy {get;private set;}
    public DateTimeOffset CreatedUtc {get;private set;}
    public int TotalRows {get;private set;}
    public DateTimeOffset? CompletedUtc {get;private set;}
    public Guid? CompletedBy {get;private set;}
    public int AcceptedRows {get;private set;}
    public int ReplayedRows {get;private set;}
    public byte[] RowVersion {get;set;}=[];
    private ImportBatch(){}
    public ImportBatch(string source,ImportType type,string fileHash,string digest,Guid actor,int rows,DateTimeOffset now)
    {
        SourceSystem=OrganizationRules.NormalizeCode(source);RecordType=type;Hash(fileHash);Hash(digest);
        if(!Enum.IsDefined(type)||actor==Guid.Empty||rows is <1 or >1000)throw new RuleException("InvalidImportBatch");
        FileHash=fileHash;Digest=digest;CreatedBy=actor;TotalRows=rows;CreatedUtc=now;
    }
    public static void Hash(string hash){if(hash.Length!=64||hash.Any(c=>!char.IsAsciiHexDigit(c)||char.IsLower(c)))throw new RuleException("InvalidImportHash");}
    public void Complete(Guid actor,int accepted,DateTimeOffset now)
    {
        if(CompletedUtc is not null)throw new RuleException("ImportBatchCompleted");
        if(actor==Guid.Empty||accepted<0||accepted>TotalRows||now<CreatedUtc)throw new RuleException("InvalidImportBatch");
        AcceptedRows=accepted;ReplayedRows=TotalRows-accepted;CompletedBy=actor;CompletedUtc=now;
    }
}
public sealed class ImportRow
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid BatchId {get;private set;}
    public string SourceSystem {get;private set;}="";
    public ImportType RecordType {get;private set;}
    public string SourceKey {get;private set;}="";
    public string RowHash {get;private set;}="";
    public Guid ResultId {get;private set;}
    public string ResultKind {get;private set;}="";
    public decimal? ResultBalance {get;private set;}
    public Guid OperationReceiptId {get;private set;}
    public DateTimeOffset AtUtc {get;private set;}
    private ImportRow(){}
    public ImportRow(Guid batch,string source,ImportType type,string key,string hash,Guid result,string resultKind,decimal? balance,Guid receipt,DateTimeOffset now)
    {
        if(batch==Guid.Empty||result==Guid.Empty||receipt==Guid.Empty||!Enum.IsDefined(type)
            ||(type==ImportType.Assets?(resultKind!="Asset"||balance is not null):(resultKind!="Movement"||balance is null||balance<0)))throw new RuleException("InvalidImportRow");
        ImportBatch.Hash(hash);SourceSystem=OrganizationRules.NormalizeCode(source);SourceKey=OrganizationRules.NormalizeCode(key);RecordType=type;RowHash=hash;
        BatchId=batch;ResultId=result;ResultKind=resultKind;ResultBalance=balance;OperationReceiptId=receipt;AtUtc=now;
    }
}
