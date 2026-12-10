using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Import;
public static class PilotCsv
{
    public const int MaximumBytes=2*1024*1024,MaximumRows=1000;
    public static string Hash(params string?[] fields)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fields)));
    public static PilotDocument Parse(byte[] bytes,string source,ImportType type,DateOnly? date)
    {
        source=OrganizationRules.NormalizeCode(source);
        if(!Enum.IsDefined(type)||bytes.Length is 0 or >MaximumBytes)throw new RuleException("InvalidImportFile");
        string text;try{text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}catch(DecoderFallbackException){throw new RuleException("ImportUtf8Required");}
        var records=Records(text);var header=type==ImportType.Assets?new[]{"SourceKey","ItemCode","AssetTag","SerialNumber","Make","Model","LocationCode","Condition"}:new[]{"SourceKey","ItemCode","LocationCode","Quantity","Reference"};
        if(records.Count<2||!records[0].Fields.SequenceEqual(header)||records.Count>MaximumRows+1)throw new RuleException("InvalidImportHeadersOrRows");
        var rows=new List<PilotRow>();var errors=new List<ImportError>();var keys=new HashSet<string>();var tags=new HashSet<string>();
        foreach(var record in records.Skip(1))try
        {
            var f=record.Fields.Select(x=>x.Trim()).ToArray();if(f.Length!=header.Length)throw new RuleException("ImportColumnCount");
            var key=OrganizationRules.NormalizeCode(f[0]);var item=OrganizationRules.NormalizeCode(f[1]);
            if(!keys.Add(key))throw new RuleException("ImportDuplicateSourceKey");
            PilotRow row;
            if(type==ImportType.Assets)
            {
                var tag=OrganizationRules.NormalizeCode(f[2]);var serial=CatalogRules.Text(f[3],160,false);var make=CatalogRules.Text(f[4],160);var model=CatalogRules.Text(f[5],160);var location=OrganizationRules.NormalizeCode(f[6]);
                if(!Enum.TryParse<AssetCondition>(f[7],true,out var condition)||!Enum.IsDefined(condition)||!Enum.GetNames<AssetCondition>().Contains(f[7],StringComparer.OrdinalIgnoreCase))throw new RuleException("InvalidAssetCondition");
                if(!tags.Add(tag))throw new RuleException("ImportDuplicateTag");
                row=new(record.Line,key,Hash(source,type.ToString(),key,item,tag,serial,make,model,location,condition.ToString()),item,location,tag,serial,make,model,condition,null,null);
            }
            else
            {
                var location=OrganizationRules.NormalizeCode(f[2]);
                if(!decimal.TryParse(f[3],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var quantity))throw new RuleException("InvalidQuantity");
                StockQuantity.Require(quantity,"M");var reference=StockMovement.Text(f[4],100);
                row=new(record.Line,key,Hash(source,type.ToString(),key,item,location,quantity.ToString("0.###",CultureInfo.InvariantCulture),reference,date?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),item,location,null,null,null,null,null,quantity,reference);
            }
            rows.Add(row);
        }
        catch(RuleException error){errors.Add(new(record.Line,error.Code));}
        var fileHash=Convert.ToHexString(SHA256.HashData(bytes));
        return new(source,type,fileHash,Hash(source,type.ToString(),fileHash,date?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),date,rows,errors);
    }
    private sealed record Record(int Line,string[] Fields);
    private static List<Record> Records(string text)
    {
        var result=new List<Record>();var fields=new List<string>();var cell=new StringBuilder();var quoted=false;var afterQuote=false;var line=1;var start=1;var length=0;
        void Field(){if(cell.Length>500)throw new RuleException("ImportFieldTooLong");fields.Add(cell.ToString());cell.Clear();afterQuote=false;}
        void Row(){Field();result.Add(new(start,fields.ToArray()));fields.Clear();if(result.Count>MaximumRows+1)throw new RuleException("ImportTooManyRows");length=0;start=line+1;}
        for(var i=0;i<text.Length;i++)
        {
            var c=text[i];if(++length>4096)throw new RuleException("ImportRowTooLong");
            if(c=='\0'||char.IsControl(c)&&c is not ('\r' or '\n' or '\t'))throw new RuleException("InvalidImportCsv");
            if(quoted){if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){cell.Append('"');i++;}else{quoted=false;afterQuote=true;}}else{cell.Append(c);if(c=='\n')line++;}continue;}
            if(c=='"'){if(cell.Length!=0||afterQuote)throw new RuleException("InvalidImportCsv");quoted=true;continue;}
            if(c==','){Field();continue;}
            if(c is '\r' or '\n'){if(c=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;Row();line++;continue;}
            if(afterQuote)throw new RuleException("InvalidImportCsv");cell.Append(c);if(cell.Length>500)throw new RuleException("ImportFieldTooLong");
        }
        if(quoted)throw new RuleException("InvalidImportCsv");if(cell.Length>0||fields.Count>0||afterQuote)Row();return result;
    }
}
