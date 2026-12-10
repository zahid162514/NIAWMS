using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Domain.Catalog;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;

public sealed class CatalogExperienceTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Token(string html)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static async Task Login(HttpClient client,string role="WarehouseOperator")
    {
        var html=await client.GetStringAsync("/preview");
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",Token(html)}}))).StatusCode);
    }
    private static async Task<HttpResponseMessage> Post(HttpClient client,string route,string html,Dictionary<string,string> fields)
    {fields["__RequestVerificationToken"]=Token(html);return await client.PostAsync(route,new FormUrlEncodedContent(fields));}

    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")]
    public async Task ReadOnlyRolesGetPlainSetupRowsAndCannotForgeEitherSave(string role)
    {
        await using var f=Factory();using var c=Client(f);await Login(c,role);var data=f.Services.GetRequiredService<SyntheticWorkspace>();
        var setup=await c.GetStringAsync("/locations");var list=await c.GetStringAsync("/catalog");
        Assert.DoesNotContain("class=\"master-editor\"",setup);Assert.DoesNotContain("setup-edit-label",setup);Assert.DoesNotContain("/catalog/new",list);Assert.DoesNotContain("/edit?",list);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(c,"/locations/save",setup,new(){{"Kind","Category"},{"Code","FORGED"},{"Name","Forged"},{"IsActive","true"}})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(c,"/catalog/save",list,new(){{"Code","FORGED"},{"Name","Forged"}})).StatusCode);
        Assert.DoesNotContain(data.Categories.Values,x=>x.Code=="FORGED");Assert.DoesNotContain(data.Items.Values,x=>x.Code=="FORGED");
    }

    [Fact] public async Task ReferencedTrackingIsReadOnlyAndForgedChangeIsRejected()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var item=data.Items.Values.Single(x=>x.Code=="CAMERA");
        var html=await c.GetStringAsync($"/catalog/{item.Id}/edit");Assert.Contains("Tracking type and unit are locked",html);Assert.DoesNotContain("<select id=\"TrackingType\"",html);
        var response=await Post(c,"/catalog/save",html,new(){{"Id",item.Id.ToString()},{"Version",Convert.ToBase64String(item.RowVersion)},{"Code",item.Code},{"Name",item.Name},{"CategoryId",item.CategoryId.ToString()},{"TrackingType","Quantity"},{"UnitCode","M"},{"IsActive","true"}});
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Contains("must stay unchanged",await response.Content.ReadAsStringAsync());Assert.Equal(TrackingType.Serialized,item.TrackingType);Assert.Equal("EA",item.UnitCode);
    }

    [Fact] public async Task InvalidTrackingUnitKeepsTheDraftWithoutCreatingAnItem()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var category=data.Categories.Values.First();var html=await c.GetStringAsync("/catalog/new");
        var response=await Post(c,"/catalog/save",html,new(){{"Code","UNIT-FAIL"},{"Name","Keep this draft"},{"CategoryId",category.Id.ToString()},{"TrackingType","Serialized"},{"UnitCode","M"},{"IsActive","true"}});
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);html=await response.Content.ReadAsStringAsync();Assert.Contains("Keep this draft",html);Assert.Contains("href=\"#UnitCode\"",html);Assert.DoesNotContain(data.Items.Values,x=>x.Code=="UNIT-FAIL");
    }

    [Fact] public async Task DuplicateMasterErrorTargetsOnlyTheFailedUniqueForm()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var existing=data.Categories.Values.First();var html=await c.GetStringAsync("/locations");
        var response=await Post(c,"/locations/save",html,new(){{"Kind","Category"},{"Code",existing.Code},{"Name","Retained duplicate draft"},{"IsActive","true"}});
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);html=await response.Content.ReadAsStringAsync();Assert.Contains("Retained duplicate draft",html);Assert.Contains("href=\"#master-Category-new-Code\"",html);
        var ids=Regex.Matches(html,"\\sid=\"([^\"]+)\"").Select(m=>m.Groups[1].Value).ToList();Assert.Equal(ids.Count,ids.Distinct().Count());Assert.Single(Regex.Matches(html,"data-focus-on-load"));
    }

    [Fact] public async Task UnusedCategoryCanBeDeactivatedAndTheFormContainsFalseFallback()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var html=await c.GetStringAsync("/locations");
        Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/locations/save",html,new(){{"Kind","Category"},{"Code","UNUSED"},{"Name","Unused category"},{"IsActive","true"}})).StatusCode);
        var category=data.Categories.Values.Single(x=>x.Code=="UNUSED");html=await c.GetStringAsync("/locations");Assert.Contains("type=\"hidden\" name=\"IsActive\" value=\"false\"",html);
        var response=await Post(c,"/locations/save",html,new(){{"Kind","Category"},{"Id",category.Id.ToString()},{"Version",Convert.ToBase64String(category.RowVersion)},{"Code","FORGED-CODE"},{"Name",category.Name},{"IsActive","false"}});
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.False(category.IsActive);Assert.Equal("UNUSED",category.Code);
    }

    [Theory][InlineData("Category")][InlineData("Location")][InlineData("Warehouse")]
    public async Task ReferencedSetupRecordsCannotBeDeactivated(string kind)
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=data.Assets.Values.First();
        var entity=kind=="Category"?(CatalogMaster)data.Categories[data.Items[asset.CatalogItemId].CategoryId]:kind=="Location"?data.Locations[asset.LastStorageLocationId]:data.Warehouses.Values.Single();
        var oldName=entity.Name;var html=await c.GetStringAsync("/locations");
        var response=await Post(c,"/locations/save",html,new(){{"Kind",kind},{"Id",entity.Id.ToString()},{"Version",Convert.ToBase64String(entity.RowVersion)},{"Code",entity.Code},{"Name","Unsaved blocked draft"},{"IsActive","false"}});
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);html=await response.Content.ReadAsStringAsync();Assert.Contains("must stay active",html);Assert.Contains("Unsaved blocked draft",html);Assert.True(entity.IsActive);Assert.Equal(oldName,entity.Name);
    }

    [Fact] public async Task SetupConflictRetainsVersionAndDraftUntilExplicitReload()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var row=data.Locations.Values.First();var version=Convert.ToBase64String(row.RowVersion);var html=await c.GetStringAsync("/locations");
        Dictionary<string,string> Fields(string name)=>new(){{"Kind","Location"},{"Id",row.Id.ToString()},{"Version",version},{"Code",row.Code},{"Name",name},{"IsActive","true"}};
        Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/locations/save",html,Fields("First update"))).StatusCode);
        var response=await Post(c,"/locations/save",html,Fields("Stale setup draft"));Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);html=await response.Content.ReadAsStringAsync();
        Assert.Contains("Reload latest setup",html);Assert.Contains("Latest saved name",html);Assert.Contains("First update",html);Assert.Contains("Stale setup draft",html);Assert.Contains(WebUtility.HtmlEncode(version),html);Assert.Equal("First update",row.Name);
    }

    [Fact] public async Task CatalogFiltersSurviveSaveAndUnsafeReturnCannotRedirectAway()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var item=data.Items.Values.Single(x=>x.Code=="HDMI");
        var list=await c.GetStringAsync("/catalog?term=HDMI&trackingType=Quantity&includeInactive=true");
        var editUrl=WebUtility.HtmlDecode(Regex.Match(list,"href=\"([^\"]+/edit\\?[^\"]+)\"").Groups[1].Value);Assert.NotEmpty(editUrl);var back=QueryHelpers.ParseQuery(new Uri(c.BaseAddress!,editUrl).Query)["returnUrl"].ToString();
        var html=await c.GetStringAsync(editUrl);
        var response=await Post(c,"/catalog/save",html,new(){{"Id",item.Id.ToString()},{"Version",Convert.ToBase64String(item.RowVersion)},{"Code","FORGED"},{"Name","Updated HDMI"},{"CategoryId",item.CategoryId.ToString()},{"TrackingType","Quantity"},{"UnitCode","EA"},{"IsActive","true"},{"ReturnUrl",back}});
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Equal(back,response.Headers.Location!.ToString());Assert.Equal("HDMI",item.Code);
        html=await c.GetStringAsync("/catalog/new?returnUrl=https://evil.invalid/");Assert.DoesNotContain("evil.invalid",html);Assert.Contains("href=\"/catalog\"",html);
    }

    [Fact] public async Task MissingAntiforgeryCannotChangeSetupOrCatalog()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();
        foreach(var route in new[]{"/locations/save","/catalog/save"})Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync(route,new FormUrlEncodedContent(new Dictionary<string,string>{{"Code","CSRF"},{"Name","Bad"}}))).StatusCode);
        Assert.DoesNotContain(data.Items.Values,x=>x.Code=="CSRF");Assert.DoesNotContain(data.Categories.Values,x=>x.Code=="CSRF");
    }

    [Fact] public async Task CatalogConflictKeepsSubmittedVersionAndRejectsExternalPostReturn()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);var data=f.Services.GetRequiredService<SyntheticWorkspace>();var item=data.Items.Values.Single(x=>x.Code=="HDMI");
        var html=await c.GetStringAsync($"/catalog/{item.Id}/edit");var version=Convert.ToBase64String(item.RowVersion);
        Dictionary<string,string> Fields(string name)=>new(){{"Id",item.Id.ToString()},{"Version",version},{"Code",item.Code},{"Name",name},{"CategoryId",item.CategoryId.ToString()},{"TrackingType","Quantity"},{"UnitCode","EA"},{"IsActive","true"},{"ReturnUrl","https://evil.invalid/"}};
        var first=await Post(c,"/catalog/save",html,Fields("Current saved definition"));Assert.Equal(HttpStatusCode.Redirect,first.StatusCode);Assert.Equal("/catalog",first.Headers.Location!.ToString());
        var stale=await Post(c,"/catalog/save",html,Fields("Unsaved item draft"));Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);html=await stale.Content.ReadAsStringAsync();
        Assert.Contains("Unsaved item draft",html);Assert.Contains("Latest saved name",html);Assert.Contains("Current saved definition",html);Assert.Contains("Reload latest definition",html);Assert.Contains(WebUtility.HtmlEncode(version),html);Assert.DoesNotContain("evil.invalid",html);Assert.Equal("Current saved definition",item.Name);
    }
    [Fact] public async Task TrackingChoicesRenderNativeControlsAndSetupFiltersAreScoped()
    {
        await using var f=Factory();using var c=Client(f);await Login(c);
        var html=await c.GetStringAsync("/catalog/new");
        Assert.Contains("Individual equipment",html);Assert.Contains("Quantity-based supplies",html);
        Assert.Equal(2,Regex.Matches(html,"name=\"TrackingType\"").Count);
        Assert.Contains("data-tracking-unit",html);Assert.Contains("id=\"TrackingType-quantity\"",html);
        html=await c.GetStringAsync("/locations");
        Assert.Contains("Find in loaded records",html);Assert.Contains("The pilot supports one warehouse",html);
        Assert.DoesNotContain("+ Add warehouse",html);
    }
}
