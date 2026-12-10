using NIAWMS.Application.Common.Authorization;
using System.Security.Principal;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Identity;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Web.Operations;

// Console-only operations. The entry point returns before configuring HTTP or listening.
internal static class OperatorCommands
{
    internal static void AddImportSession(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<NIAWMS.Infrastructure.Import.OperatorSession>();
        builder.Services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<NIAWMS.Infrastructure.Import.OperatorSession>());
        builder.Services.AddScoped<NIAWMS.Application.Import.IOperatorAuthenticator>(s=>s.GetRequiredService<NIAWMS.Infrastructure.Import.OperatorSession>());
    }

    internal static async Task RunImportAsync(WebApplication app, string[] args)
    {
        using var cancellation=new CancellationTokenSource();
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
        await using var scope=app.Services.CreateAsyncScope();
        Environment.ExitCode=await NIAWMS.Web.Operations.PilotImportCommand.RunAsync(args,scope.ServiceProvider,app.Environment.WebRootPath??Path.Combine(app.Environment.ContentRootPath,"wwwroot"),cancellation.Token);
    }

    internal static async Task RunAdminAsync(WebApplication app, string[] args)
    {
        using var scope = app.Services.CreateScope();
        if (args.Contains("--migrate")) await scope.ServiceProvider.GetRequiredService<NiawmsDbContext>().Database.MigrateAsync();
        else
        {
            var bootstrap = scope.ServiceProvider.GetRequiredService<IAdminBootstrap>();
            Console.Write("Administrator username: "); var name=Console.ReadLine() ?? "";
            if (args.Contains("--recover-admin"))
            {
                if (!OperatingSystem.IsWindows() || !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                    throw new InvalidOperationException("Emergency recovery requires an elevated Windows operator console.");
                var recoveryToken=await bootstrap.RecoverAsync(name);
                Console.WriteLine("Single-use 30-minute reset token. Transfer privately; do not paste into logs/chat:");
                Console.WriteLine(recoveryToken);
            }
            else
            {
                Console.Write("Initial password (hidden): "); var password="";
                while (true)
                {
                    var key=Console.ReadKey(true); if (key.Key==ConsoleKey.Enter) break;
                    if (key.Key==ConsoleKey.Backspace) { if (password.Length>0) password=password[..^1]; }
                    else if (!char.IsControl(key.KeyChar)) password+=key.KeyChar;
                }
                Console.WriteLine(); await bootstrap.CreateAsync(name,password);
            }
            Console.WriteLine("Operator command completed. No web listener was started.");
        }
    }
}
