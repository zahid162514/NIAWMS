using NIAWMS.Infrastructure;
using NIAWMS.Web;
using NIAWMS.Web.Operations;
using NIAWMS.Web.Security;

var importMode = args.Contains("--pilot-import");
var builder = WebApplication.CreateBuilder(importMode ? [] : args);
builder.Services.AddNiawms(builder.Configuration);
builder.Services.AddNiawmsPresentation();
if (importMode)
{
    OperatorCommands.AddImportSession(builder);
}
ProductionStartup.AddSecurity(builder);
var app = builder.Build();

if (importMode)
{
    await OperatorCommands.RunImportAsync(app, args);
    return;
}

if (args.Contains("--migrate") || args.Contains("--bootstrap-admin") || args.Contains("--recover-admin"))
{
    await OperatorCommands.RunAdminAsync(app, args);
    return;
}

ProductionStartup.ConfigurePipeline(app);
await app.RunAsync();
public partial class Program;
