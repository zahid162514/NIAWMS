using System.Globalization;
using NIAWMS.Application.Import;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Web.Operations;
public sealed record PilotImportOptions(string Path,string Source,ImportType Type,DateOnly? Date,bool Apply)
{
    public static PilotImportOptions Parse(string[] args)
    {
        if(args.Length<2||args[0]!="--pilot-import")throw new RuleException("InvalidImportArguments");
        var type=args[1] switch{"assets"=>ImportType.Assets,"opening-stock"=>ImportType.OpeningStock,_=>throw new RuleException("InvalidImportArguments")};
        var values=new Dictionary<string,string>();var apply=false;
        for(var i=2;i<args.Length;i++)
        {
            if(args[i]=="--apply"){if(apply)throw new RuleException("InvalidImportArguments");apply=true;continue;}
            if(args[i] is not ("--file" or "--source" or "--business-date")||i+1>=args.Length||!values.TryAdd(args[i],args[++i]))throw new RuleException("InvalidImportArguments");
        }
        if(!values.TryGetValue("--file",out var path)||!values.TryGetValue("--source",out var source))throw new RuleException("InvalidImportArguments");
        DateOnly? date=null;if(values.TryGetValue("--business-date",out var d))
        {if(!DateOnly.TryParseExact(d,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))throw new RuleException("InvalidBusinessDate");date=parsed;}
        if(type==ImportType.OpeningStock?date is null:date is not null)throw new RuleException("InvalidBusinessDate");
        return new(System.IO.Path.GetFullPath(path),source,type,date,apply);
    }
}
public static class PilotImportCommand
{
    public static async Task<int> RunAsync(string[] args,IServiceProvider services,string webRoot,CancellationToken cancellationToken=default)
    {
        try
        {
            var options=PilotImportOptions.Parse(args);
            if(options.Path.StartsWith(Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new RuleException("ImportOutsideWebRootRequired");
            if(Console.IsInputRedirected)throw new RuleException("OperatorTerminalRequired");
            Console.Write("Operator username: ");var name=Console.ReadLine()??"";
            Console.Write("Password (hidden): ");var password=ReadSecret();
            await services.GetRequiredService<IOperatorAuthenticator>().AuthenticateAsync(name,password,()=>{Console.Write("Authenticator code (hidden): ");return Task.FromResult(ReadSecret());});password="";
            await using var file=new FileStream(options.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length>PilotCsv.MaximumBytes)throw new RuleException("InvalidImportFile");
            var bytes=new byte[PilotCsv.MaximumBytes+1];var count=0;
            while(count<bytes.Length){var read=await file.ReadAsync(bytes.AsMemory(count),cancellationToken);if(read==0)break;count+=read;}
            bytes=bytes[..count];var importer=services.GetRequiredService<IPilotImporter>();
            var dry=await importer.DryRunAsync(bytes,options.Source,options.Type,options.Date);
            foreach(var error in dry.Errors)Console.WriteLine($"Row {error.Row}: {error.Code}");
            if(!dry.Valid)return 2;
            Console.WriteLine($"Validated {dry.Document.Rows.Count} rows. SHA256 {dry.Document.FileHash}. No writes during dry-run.");
            if(options.Apply){var result=await importer.ApplyAsync(bytes,options.Source,options.Type,options.Date,cancellationToken);Console.WriteLine($"Batch {result.BatchId}: {result.NewlyApplied} applied, {result.Replayed} replayed, {result.Rows} total.");}
            Console.WriteLine("No web listener was started.");return 0;
        }
        catch(RuleException error){Console.Error.WriteLine(error.Code);return 2;}
        catch(OperationCanceledException){Console.Error.WriteLine("ImportInterrupted: rerun the same file/source/date after checking durable results.");return 3;}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Data.Common.DbException or Microsoft.EntityFrameworkCore.DbUpdateException or TimeoutException)
        {Console.Error.WriteLine("ImportUnavailableOrOutcomeUnknown: inspect durable provenance before retrying the same source keys. No raw file or connection details are logged.");return 3;}
    }
    private static string ReadSecret()
    {
        var value="";while(true){var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter)break;if(key.Key==ConsoleKey.Backspace){if(value.Length>0)value=value[..^1];}else if(!char.IsControl(key.KeyChar)&&value.Length<512)value+=key.KeyChar;}Console.WriteLine();return value;
    }
}
