using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using NIAWMS.Application.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Import;
namespace NIAWMS.Web.Tests;
public sealed class OperationalModeTests
{
    [Theory][InlineData("Operations:MaintenanceMode")][InlineData("Operations:ReadOnly")]
    public async Task OperationalModeRejectsHttpMutationsBeforeIdentityOrSql(string setting)
    {
        await using var f=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{setting,"true"}})));
        using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/health/live")).StatusCode);
        if(setting=="Operations:MaintenanceMode")Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.GetAsync("/reports")).StatusCode);
    }
    [Theory][InlineData(false,false,false)][InlineData(true,false,false)][InlineData(true,true,true)]
    public void ImportApplyCannotBypassDisabledMaintenanceOrReadOnlyGate(bool enabled,bool maintenance,bool readOnly)
    {
        IImportPolicy policy=new ImportPolicy(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Imports:Enabled",enabled.ToString()},{"Operations:MaintenanceMode",maintenance.ToString()},{"Operations:ReadOnly",readOnly.ToString()}}).Build());
        Assert.Equal("ImportMaintenanceModeRequired",Assert.Throws<RuleException>(policy.RequireApply).Code);
    }
}
