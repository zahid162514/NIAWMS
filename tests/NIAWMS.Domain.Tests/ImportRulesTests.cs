using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class ImportRulesTests
{
    [Fact]public void BatchCompletionHasBoundedCountsAndCannotBeRepeated()
    {
        var now=DateTimeOffset.UtcNow;var batch=new ImportBatch("pilot",ImportType.Assets,new('A',64),new('B',64),Guid.NewGuid(),2,now);
        Assert.Equal("PILOT",batch.SourceSystem);Assert.Throws<RuleException>(()=>batch.Complete(Guid.NewGuid(),3,now));batch.Complete(Guid.NewGuid(),1,now);Assert.Equal(1,batch.AcceptedRows);Assert.Equal(1,batch.ReplayedRows);Assert.Throws<RuleException>(()=>batch.Complete(Guid.NewGuid(),1,now));
    }
    [Theory][InlineData(ImportType.Assets,"Movement",null)][InlineData(ImportType.Assets,"Asset",1)][InlineData(ImportType.OpeningStock,"Movement",null)][InlineData(ImportType.OpeningStock,"Asset",1)]
    public void ProvenanceCannotMixAssetAndQuantityResults(ImportType type,string kind,int? balance)
    {Assert.Throws<RuleException>(()=>new ImportRow(Guid.NewGuid(),"PILOT",type,"ONE",new('A',64),Guid.NewGuid(),kind,balance,Guid.NewGuid(),DateTimeOffset.UtcNow));}
}
