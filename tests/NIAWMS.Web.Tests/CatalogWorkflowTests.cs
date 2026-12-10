using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;

public sealed class CatalogWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> factory)=>factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Token(string html)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static async Task LoginRole(HttpClient client,string role)
    {
        var html=await client.GetStringAsync("/preview");
        var response=await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",Token(html)}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
    }
    [Fact] public async Task OperatorRegistersEditsFindsAndArchivesThroughRealMvcRoutes()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var item=data.Items.Values.Single(x=>x.Code=="CAMERA");var location=data.Locations.Values.First();
        var create=await client.GetStringAsync("/assets/new");
        var response=await client.PostAsync("/assets/new",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(create)},{"ItemId",item.Id.ToString()},{"LocationId",location.Id.ToString()},{"Tag"," cam-002 "},{"Make","Demo"},{"Model","Synthetic camera"},{"SerialNumber","SYNTH-NEW-PRIVATE"},{"Condition","Good"}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        var asset=data.Assets.Values.Single(x=>x.AssetTag=="CAM-002");
        var detail=await client.GetStringAsync($"/assets/{asset.Id}");Assert.Contains("SYNTH-NEW-PRIVATE",detail);Assert.Contains("Asset registered",detail);
        var lookup=await client.GetAsync("/assets/lookup?tag=cam-002");Assert.Contains(asset.Id.ToString(),lookup.Headers.Location!.ToString());
        var edit=await client.GetStringAsync($"/assets/{asset.Id}/edit");var version=Convert.ToBase64String(asset.RowVersion);
        var edited=await client.PostAsync($"/assets/{asset.Id}/edit",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(edit)},{"Id",asset.Id.ToString()},{"Version",version},{"Make","Edited"},{"Model","Camera"}}));
        Assert.Equal(HttpStatusCode.Redirect,edited.StatusCode);
        var stale=await client.PostAsync($"/assets/{asset.Id}/edit",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(edit)},{"Id",asset.Id.ToString()},{"Version",version},{"Make","Stale overwrite"},{"Model","Camera"}}));
        Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);Assert.Equal("Edited",asset.Make);
        detail=await client.GetStringAsync($"/assets/{asset.Id}");
        var archived=await client.PostAsync($"/assets/{asset.Id}/archive",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(detail)},{"version",Convert.ToBase64String(asset.RowVersion)},{"reason","Synthetic retirement from pilot"}}));
        Assert.Equal(HttpStatusCode.Redirect,archived.StatusCode);Assert.False(asset.IsActive);
        Assert.Contains("Synthetic retirement from pilot",await client.GetStringAsync($"/assets/{asset.Id}"));
    }
    [Fact] public async Task EmployeeSeesSafeProjectionAndCannotForgeAssetWrite()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"Employee");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var asset=data.Assets.Values.First();
        var html=await client.GetStringAsync($"/assets/{asset.Id}");
        Assert.DoesNotContain(asset.SerialNumber,html);Assert.DoesNotContain("Last storage location",html);Assert.DoesNotContain("Edit details",html);
        var response=await client.PostAsync("/assets/new",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"ItemId",asset.CatalogItemId.ToString()},{"LocationId",asset.LastStorageLocationId.ToString()},{"Tag","FORGED"},{"Make","Demo"},{"Model","Camera"},{"Condition","Good"}}));
        Assert.Equal(HttpStatusCode.Forbidden,response.StatusCode);Assert.DoesNotContain(data.Assets.Values,x=>x.AssetTag=="FORGED");
    }
    [Fact] public async Task QrIsPngAndUsesConfiguredOriginRatherThanHostHeader()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"WarehouseOperator");
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Forwarded-Host","untrusted.invalid");
        var label=await client.GetStringAsync($"/assets/{asset.Id}/label");Assert.Contains($"https://localhost:7343/assets/{asset.Id}",label);
        var response=await client.GetAsync($"/assets/{asset.Id}/qr.png");Assert.Equal("image/png",response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(new byte[]{137,80,78,71,13,10,26,10},(await response.Content.ReadAsByteArrayAsync()).Take(8));
    }
    [Fact] public async Task PreviewCannotEnableRealIdentityOrRegisterDatabaseServices()
    {
        await using var factory=Factory();using var client=Client(factory);
        Assert.Null(factory.Services.GetService<NiawmsDbContext>());
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/Account/Login")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/Admin/Accounts")).StatusCode);
        var noToken=await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role","WarehouseOperator"}}));
        Assert.Equal(HttpStatusCode.BadRequest,noToken.StatusCode);
        var html=await client.GetStringAsync("/preview");
        var badRole=await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role","SystemAdministrator"},{"__RequestVerificationToken",Token(html)}}));
        Assert.Equal(HttpStatusCode.BadRequest,badRole.StatusCode);
    }
    [Fact] public async Task SyntheticChangesAreNotSharedAcrossHostRestarts()
    {
        await using(var first=Factory()){using var client=Client(first);await LoginRole(client,"WarehouseOperator");var data=first.Services.GetRequiredService<SyntheticWorkspace>();data.Assets.Clear();Assert.Empty(data.Assets);}
        await using var second=Factory();using var next=Client(second);await LoginRole(next,"Employee");Assert.Equal(2,second.Services.GetRequiredService<SyntheticWorkspace>().Assets.Count);
    }
    [Fact] public void SqlModelHasSeparateTablesConstraintsAndVersionsWithoutConnecting()
    {
        using var db=new NiawmsDbContext(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
        var sql=db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [Categories]",sql);Assert.Contains("CREATE TABLE [CatalogItems]",sql);
        Assert.Contains("CK_Item_TrackingUnit",sql);Assert.Contains("CREATE UNIQUE INDEX [IX_Assets_AssetTag]",sql);
        Assert.Contains("rowversion",sql);Assert.DoesNotContain("Discriminator",sql);
    }
    [Fact] public async Task CatalogAndMasterScreensRenderForManager()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"WarehouseOperator");
        foreach(var route in new[]{"/catalog","/catalog/new","/locations","/assets","/assets/new"})
        {var response=await client.GetAsync(route);Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("Synthetic preview",await response.Content.ReadAsStringAsync());}
    }

    [Fact] public async Task ManagerCanCreateCategoryLocationAndQuantityCatalogThroughForms()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var warehouse=data.Warehouses.Values.Single();
        var html=await client.GetStringAsync("/locations");
        var created=await client.PostAsync("/locations/save",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"Kind","Category"},{"Code","SPARES"},{"Name","Spare supplies"},{"IsActive","true"}}));
        Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);
        var category=data.Categories.Values.Single(x=>x.Code=="SPARES");
        html=await client.GetStringAsync("/locations");
        created=await client.PostAsync("/locations/save",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"Kind","Location"},{"Code","C"},{"Name","Spare shelf"},{"IsActive","true"},{"WarehouseId",warehouse.Id.ToString()}}));
        Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);Assert.Contains(data.Locations.Values,x=>x.Code=="C");
        html=await client.GetStringAsync("/catalog/new");
        created=await client.PostAsync("/catalog/save",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"Code","ADAPTER"},{"Name","Spare adapter"},{"CategoryId",category.Id.ToString()},{"TrackingType","Quantity"},{"UnitCode","EA"},{"IsActive","true"}}));
        Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);var item=data.Items.Values.Single(x=>x.Code=="ADAPTER");
        html=await client.GetStringAsync($"/catalog/{item.Id}/edit");Assert.Contains("Spare adapter",html);
        var version=Convert.ToBase64String(item.RowVersion);
        var saved=await client.PostAsync("/catalog/save",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"Id",item.Id.ToString()},{"Version",version},{"Code",item.Code},{"Name","Updated adapter"},{"CategoryId",category.Id.ToString()},{"TrackingType","Quantity"},{"UnitCode","EA"},{"IsActive","true"}}));
        Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);Assert.Equal("Updated adapter",item.Name);
    }
    [Fact] public async Task DetailEncodesUntrustedTextAndMissingTagIsValidationFailure()
    {
        await using var factory=Factory();using var client=Client(factory);await LoginRole(client,"WarehouseOperator");
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();
        asset.Edit("<script>synthetic</script>",asset.Make,asset.Model,asset.RowVersion,DateTimeOffset.UtcNow);
        var html=await client.GetStringAsync($"/assets/{asset.Id}");
        Assert.Contains("&lt;script&gt;synthetic&lt;/script&gt;",html);Assert.DoesNotContain("<script>synthetic</script>",html);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/assets/lookup")).StatusCode);
    }
    [Fact] public async Task PreviewRejectsUntrustedHosts()
    {
        await using var factory=Factory();using var client=Client(factory);
        using var request=new HttpRequestMessage(HttpMethod.Get,"/preview");request.Headers.Host="untrusted.invalid";
        Assert.Equal(HttpStatusCode.BadRequest,(await client.SendAsync(request)).StatusCode);
    }
    [Fact] public async Task AnonymousQrDoesNotDiscloseAnImage()
    {
        await using var factory=Factory();using var client=Client(factory);
        var id=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Keys.First();
        var response=await client.GetAsync($"/assets/{id}/qr.png");Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.NotEqual("image/png",response.Content.Headers.ContentType?.MediaType);
    }
}
