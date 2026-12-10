using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;

public sealed class AssetExperienceTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory() => new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> factory) => factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Token(string html)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static string Link(string html,string contains) => WebUtility.HtmlDecode(Regex.Matches(html,"href=\"([^\"]+)\"").Select(m=>m.Groups[1].Value).First(x=>x.Contains(contains)));
    private static async Task Login(HttpClient client,string role="WarehouseOperator")
    {
        var html=await client.GetStringAsync("/preview");
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",Token(html)}}))).StatusCode);
    }

    [Fact] public async Task BrowseContextSurvivesDetailEditAndSuccessfulSave()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var asset=data.Assets.Values.Single(x=>x.AssetTag=="CAM-001");
        var list=await client.GetStringAsync("/assets?term=CAM&includeArchived=true");
        var detailLink=Link(list,asset.Id.ToString());var detail=await client.GetStringAsync(detailLink);
        var editLink=Link(detail,"/edit?");var query=QueryHelpers.ParseQuery(new Uri(client.BaseAddress!,editLink).Query);var back=query["returnUrl"].ToString();
        Assert.Contains("term=CAM",back);Assert.Contains("includeArchived=True",back,StringComparison.OrdinalIgnoreCase);
        var edit=await client.GetStringAsync(editLink);
        var response=await client.PostAsync($"/assets/{asset.Id}/edit",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(edit)},{"Id",asset.Id.ToString()},{"Version",Convert.ToBase64String(asset.RowVersion)},{"Make","Demo updated"},{"Model","Camera"},{"ReturnUrl",back}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Equal(back,QueryHelpers.ParseQuery(new Uri(client.BaseAddress!,response.Headers.Location!).Query)["returnUrl"].ToString());
    }

    [Theory][InlineData("https://evil.invalid/")][InlineData("//evil.invalid/assets")][InlineData("/Admin/Accounts")]
    public async Task AssetNavigationRejectsUntrustedReturnTargets(string target)
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();
        var html=await client.GetStringAsync($"/assets/{asset.Id}?returnUrl={Uri.EscapeDataString(target)}");
        Assert.DoesNotContain("evil.invalid",html);Assert.DoesNotContain("/Admin/Accounts",html);
        Assert.Contains("href=\"/assets\"",html);
    }

    [Fact] public async Task DuplicateRegistrationKeepsSafeInputAndLinksTheTagError()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var asset=data.Assets.Values.First();var html=await client.GetStringAsync("/assets/new");
        var response=await client.PostAsync("/assets/new",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"ItemId",asset.CatalogItemId.ToString()},{"LocationId",asset.LastStorageLocationId.ToString()},{"Tag",asset.AssetTag},{"Make","Retained make"},{"Model","Retained model"},{"Condition","Good"}}));
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);html=await response.Content.ReadAsStringAsync();
        Assert.Contains("href=\"#Tag\"",html);Assert.Contains("This asset tag already exists",html);Assert.Contains("Retained make",html);
        Assert.Contains("aria-invalid=\"true\"",html);Assert.Equal(2,data.Assets.Count);
    }

    [Fact] public async Task StaleEditRetainsDraftAndRequiresReloadWithoutReplacingVersion()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();var html=await client.GetStringAsync($"/assets/{asset.Id}/edit");
        var oldVersion=Convert.ToBase64String(asset.RowVersion);
        async Task<HttpResponseMessage> Save(string make)=>await client.PostAsync($"/assets/{asset.Id}/edit",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(html)},{"Id",asset.Id.ToString()},{"Version",oldVersion},{"Make",make},{"Model","Fixture model"},{"Tag","FORGED-TAG"}}));
        Assert.Equal(HttpStatusCode.Redirect,(await Save("First save")).StatusCode);
        var stale=await Save("Unsaved second edit");Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);html=await stale.Content.ReadAsStringAsync();
        Assert.Contains("Unsaved second edit",html);Assert.Contains("Reload latest details",html);Assert.Contains("Compare changes",html);Assert.Contains("First save",html);Assert.DoesNotContain("FORGED-TAG",html);
        Assert.Contains(WebUtility.HtmlEncode(oldVersion),html);Assert.Equal("First save",asset.Make);
    }

    [Fact] public async Task RepeatedTagLookupIsReadOnlyAndMissingTagHasRecovery()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var before=data.Assets.Values.ToDictionary(x=>x.Id,x=>Convert.ToBase64String(x.RowVersion));
        for(var i=0;i<2;i++)Assert.Equal(HttpStatusCode.Redirect,(await client.GetAsync("/assets/lookup?tag=CAM-001")).StatusCode);
        var missing=await client.GetAsync("/assets/lookup?tag=NO-SUCH-TAG");Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        Assert.Contains("No asset matches this tag",await missing.Content.ReadAsStringAsync());
        foreach(var asset in data.Assets.Values)Assert.Equal(before[asset.Id],Convert.ToBase64String(asset.RowVersion));
    }

    [Fact] public async Task EmployeeNavigationAndLookupKeepPrivateDetailsOutOfHtml()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client,"Employee");
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();
        var html=await client.GetStringAsync($"/assets/{asset.Id}");
        Assert.DoesNotContain(asset.SerialNumber,html);Assert.DoesNotContain("Last storage location",html);Assert.DoesNotContain("Activity history",html);Assert.DoesNotContain("Archive this asset",html);
        Assert.Contains("/assets/find",html);Assert.DoesNotContain("href=\"/stock",html);Assert.Contains("href=\"/requests",html);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/assets/find")).StatusCode);
    }
    [Fact] public async Task RegistrationReceiptOffersFreshRegistrationWithOnlySafeDefaults()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var asset=data.Assets.Values.First();
        var form=await client.GetStringAsync("/assets/new");
        var response=await client.PostAsync("/assets/new",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(form)},{"ItemId",asset.CatalogItemId.ToString()},{"LocationId",asset.LastStorageLocationId.ToString()},{"Tag","U06-NEW"},{"Make","Unique U06 make"},{"Model","Unique U06 model"},{"Condition","Good"}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        var receipt=await client.GetStringAsync(response.Headers.Location!);
        Assert.Contains("Print QR label",receipt);Assert.Contains("Register another",receipt);
        var repeat=Link(receipt,"/assets/new?");var query=QueryHelpers.ParseQuery(new Uri(client.BaseAddress!,repeat).Query);
        Assert.Equal(asset.CatalogItemId.ToString(),query["itemId"].ToString());Assert.Equal(asset.LastStorageLocationId.ToString(),query["locationId"].ToString());
        var fresh=await client.GetStringAsync(repeat);Assert.DoesNotContain("U06-NEW",fresh);Assert.DoesNotContain("Unique U06 make",fresh);
        Assert.DoesNotContain("Register another",await client.GetStringAsync(response.Headers.Location!));
    }
    [Fact] public async Task ArchiveWithoutReasonReturnsRecordAndDoesNotMutate()
    {
        await using var factory=Factory();using var client=Client(factory);await Login(client);
        var asset=factory.Services.GetRequiredService<SyntheticWorkspace>().Assets.Values.First();
        var path=$"/assets/{asset.Id}";var detail=await client.GetStringAsync(path);
        var response=await client.PostAsync(path+"/archive",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"__RequestVerificationToken",Token(detail)},{"version",Convert.ToBase64String(asset.RowVersion)},{"reason",""}}));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Contains("Asset not archived",await response.Content.ReadAsStringAsync());Assert.True(asset.IsActive);
    }
}
