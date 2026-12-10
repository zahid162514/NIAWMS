using NIAWMS.Application.Organization;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Tests;

public sealed class IdentityPresentationTests
{
    private static WebApplicationFactory<Program> Factory(IdentityUiFixture fixture)=>new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.ConfigureServices(s=>
    {
        s.RemoveAll<IAccountService>();s.AddSingleton<IAccountService>(fixture);
        s.RemoveAll<IAdministrationService>();s.AddSingleton<IAdministrationService>(fixture);
        s.AddAuthentication(o=>{o.DefaultAuthenticateScheme="IdentityUiFixture";o.DefaultChallengeScheme="IdentityUiFixture";o.DefaultForbidScheme="IdentityUiFixture";})
            .AddScheme<AuthenticationSchemeOptions,IdentityUiHandler>("IdentityUiFixture",_=>{});
    }));
    private static HttpClient Client(WebApplicationFactory<Program> factory)=>factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Token(string html)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static async Task<HttpResponseMessage> Post(HttpClient client,string path,string tokenPage,params (string Key,string Value)[] fields)
    {
        // U14 directories no longer render every mutation form. Fetch the matching editor.
        if(tokenPage=="/Admin/Accounts")
        {
            var selected=fields.FirstOrDefault(x=>x.Key=="UserId").Value;
            var mode=path switch {"/Admin/ChangeAccess"=>"access","/Admin/IssueReset"=>"password","/Admin/ResetMfa"=>"mfa",_=>"create"};
            tokenPage+="?mode="+mode+(selected is null?"":"&selected="+selected);
        }
        if(tokenPage=="/Admin/Organization")
        {
            var selected=fields.FirstOrDefault(x=>x.Key=="Id").Value;
            tokenPage+="?section="+(path.EndsWith("SaveEmployee")?"employees":"departments")+(selected is null?"&mode=create":"&mode=edit&selected="+selected);
        }
        var token=Token(await client.GetStringAsync(tokenPage));
        Assert.NotEmpty(token);
        return await client.PostAsync(path,new FormUrlEncodedContent(fields.Select(x=>new KeyValuePair<string,string>(x.Key,x.Value)).Append(new("__RequestVerificationToken",token))));
    }

    [Fact]public async Task OnlyVersionedPublicFontIsCachedWhileAccountHtmlRemainsPrivate()
    {
        await using var factory=Factory(new());using var client=Client(factory);
        var html=await client.GetAsync("/Account/Login");
        Assert.True(html.Headers.CacheControl!.NoStore);
        var font=await client.GetAsync("/fonts/inter/InterVariable.v4.1.woff2");
        Assert.Equal(HttpStatusCode.OK,font.StatusCode);Assert.Equal("font/woff2",font.Content.Headers.ContentType!.MediaType);
        Assert.True(font.Headers.CacheControl!.Public);Assert.False(font.Headers.CacheControl.NoStore);
        Assert.Contains("immutable",font.Headers.CacheControl.ToString());
        Assert.Equal("693B77D4F32EE9B8BFC995589B5FAD5E99ADF2832738661F5402F9978429A8E3",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await font.Content.ReadAsByteArrayAsync())));
    }
    [Theory]
    [InlineData("/Account/Login", true)]
    [InlineData("/Admin/Accounts", false)]
    public async Task SharedHeadKeepsVersionedResourceOrderAndScope(string path, bool auth)
    {
        await using var factory = Factory(new());
        using var client = Client(factory);
        var html = await client.GetStringAsync(path);
        var head = Regex.Match(html, "<head>([\\s\\S]*?)</head>").Groups[1].Value;
        Assert.NotEmpty(head);
        var resources = Regex.Matches(head, "(?:href|src)=\"(/(?:css|js)/[^\"?]+)\\?v=[^\"]+\"")
            .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        string[] expected = auth
            ? ["/css/core/foundation.css", "/css/components/identity.css", "/css/layouts/auth.css", "/css/components/feedback.css", "/js/features/auth.js", "/js/core/form-state.js", "/js/core/site.js"]
            : ["/css/core/foundation.css", "/css/layouts/pages.css", "/css/components/identity.css", "/css/features/stock.css", "/css/components/directory.css", "/css/components/entity-picker.css", "/css/features/administration.css", "/css/features/reporting.css", "/css/layouts/mobile.css", "/css/components/feedback.css", "/js/core/form-state.js", "/js/layouts/workspace-navigation.js", "/js/components/entity-picker.js", "/js/layouts/mobile-workspace.js", "/js/core/site.js"];
        Assert.Equal(expected, resources);
        Assert.Single(Regex.Matches(head, "<title>").Cast<Match>());
        Assert.Single(Regex.Matches(head, "InterVariable.v4.1.woff2").Cast<Match>());
        Assert.All(Regex.Matches(head, "<script[^>]*>").Cast<Match>(), m => Assert.Contains("defer", m.Value));
    }

    [Theory]
    [InlineData("/Account/Login")][InlineData("/Account/Mfa")][InlineData("/Account/ResetPassword")]
    [InlineData("/Account/ChangePassword")][InlineData("/Account/Reauthenticate")][InlineData("/Account/SetupMfa")]
    [InlineData("/Admin/Accounts")][InlineData("/Admin/Organization")][InlineData("/Admin/Audit")][InlineData("/")]
    public async Task ExistingScreensRenderWithoutSqlThroughTestOnlyAdapters(string path)
    {
        await using var factory=Factory(new());using var client=Client(factory);
        var response=await client.GetAsync(path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();Assert.Contains("Skip to content",html);
        Assert.Contains("identity.css",html);Assert.Contains("no-store",response.Headers.CacheControl!.ToString());
        Assert.DoesNotContain("legacy-page",html);
    }

    [Theory][InlineData("/Account/Login")][InlineData("/Account/Mfa")][InlineData("/Account/ResetPassword")]
    public async Task FailedAuthenticationNeverRepopulatesSensitiveInput(string path)
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        const string marker="synthetic-private-input-marker";
        var response=await Post(client,path,path,("UserName","demo"),("Password",marker),("Token",marker),("NewPassword",marker),("Code","123456"),("RecoveryCode",marker),("ReturnUrl","https://untrusted.invalid"));
        var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.DoesNotContain(marker,html);Assert.DoesNotContain("untrusted.invalid",html);
        Assert.Contains("validation-summary",html);Assert.Contains("auth-shell",html);
    }

    [Fact] public async Task LoginFailureIsGenericAndSuccessfulReturnStaysLocal()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var denied=await Post(client,"/Account/Login","/Account/Login",("UserName","demo"),("Password","synthetic-private-input-marker"));
        Assert.Contains("Sign-in failed.",await denied.Content.ReadAsStringAsync());
        fixture.SignIn=new(true,false);
        var accepted=await Post(client,"/Account/Login","/Account/Login",("UserName","demo"),("Password","synthetic-private-input-marker"),("ReturnUrl","https://untrusted.invalid"));
        Assert.Equal(HttpStatusCode.Redirect,accepted.StatusCode);Assert.Equal("/",accepted.Headers.Location!.OriginalString);
        fixture.SignIn=new(false,true);
        var mfa=await Post(client,"/Account/Login","/Account/Login",("UserName","demo"),("Password","synthetic-private-input-marker"),("ReturnUrl","/Admin/Accounts"));
        Assert.Equal(HttpStatusCode.Redirect,mfa.StatusCode);Assert.StartsWith("/Account/Mfa",mfa.Headers.Location!.OriginalString);
    }

    [Fact] public async Task MfaMethodsSubmitIndependentlyAndKeepReturnUrlLocal()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var html=await client.GetStringAsync("/Account/Mfa?returnUrl=/Assets");
        Assert.Contains("data-auth-method=\"authenticator\"",html);
        Assert.Contains("data-auth-method=\"recovery\"",html);
        Assert.Contains("id=\"AuthenticatorReturnUrl\"",html);Assert.Contains("id=\"RecoveryReturnUrl\"",html);
        fixture.MfaAccepted=true;
        var recovery=await Post(client,"/Account/Mfa","/Account/Mfa",("RecoveryCode","SYNTHETIC-RECOVERY"),("ReturnUrl","/Assets"));
        Assert.Equal(HttpStatusCode.Redirect,recovery.StatusCode);Assert.Equal("/Assets",recovery.Headers.Location!.OriginalString);
        Assert.Equal("",fixture.LastMfaCode);Assert.Equal("SYNTHETIC-RECOVERY",fixture.LastRecoveryCode);
        var authenticator=await Post(client,"/Account/Mfa","/Account/Mfa",("Code","123456"),("ReturnUrl","https://untrusted.invalid"));
        Assert.Equal(HttpStatusCode.Redirect,authenticator.StatusCode);Assert.Equal("/",authenticator.Headers.Location!.OriginalString);
        Assert.Equal("123456",fixture.LastMfaCode);Assert.Null(fixture.LastRecoveryCode);
    }
    [Fact] public async Task FailedRecoveryKeepsRecoveryModeWithoutEchoingCode()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Account/Mfa","/Account/Mfa",("RecoveryCode","SYNTHETIC-RECOVERY"));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.DoesNotContain("SYNTHETIC-RECOVERY",html);Assert.Contains("Verification failed.",html);
        Assert.Matches("<details[^>]*data-recovery-method[^>]*open",html);
    }
    [Fact] public void EnrollmentQrUsesOnlyLocalNumericSvgGeometry()
    {
        var qr=NIAWMS.Web.Features.Identity.AuthenticatorQr.Create("otpauth://totp/NIAWMS:demo?secret=JBSWY3DPEHPK3PXP&issuer=NIAWMS&digits=6");
        Assert.NotNull(qr);Assert.True(qr!.Size>20);Assert.Matches("^M[0-9]+ [0-9]+h1v1h-1z",qr.Path);
        Assert.DoesNotContain("otpauth",qr.Path);Assert.Null(NIAWMS.Web.Features.Identity.AuthenticatorQr.Create("https://example.invalid"));
    }
    [Fact] public async Task RecoveryCodeScreenRequiresLocalAcknowledgmentAndRemainsPrivate()
    {
        var fixture=new IdentityUiFixture{EnrollmentAccepted=true};await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Account/SetupMfa","/Account/SetupMfa",("code","123456"));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("Save your recovery codes",html);Assert.Contains("id=\"SavedCodes\"",html);Assert.Contains("required",html);
        Assert.True(response.Headers.CacheControl!.NoStore);Assert.Contains("Reveal recovery codes",html);
    }

    [Fact] public async Task AccountDirectoryAndSelectedEditorSeparateSensitiveForms()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var list=await client.GetStringAsync("/Admin/Accounts?search=demo&state=active");
        Assert.Contains("demo.admin",list);Assert.DoesNotContain("action=\"/Admin/ResetMfa\"",list);Assert.DoesNotContain("name=\"InitialPassword\"",list);
        var filtered=await client.GetStringAsync("/Admin/Accounts?search=not-present");Assert.Contains("No matching accounts",filtered);
        var editor=await client.GetStringAsync("/Admin/Accounts?mode=mfa&selected="+fixture.Account.Id);
        Assert.Contains("name=\"identityVerified\"",editor);Assert.DoesNotContain("name=\"Roles\"",editor);Assert.Equal(0,fixture.Writes);
    }
    [Fact] public async Task OrganizationDirectorySeparatesEmployeeAndDepartmentEditors()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var list=await client.GetStringAsync("/Admin/Organization?section=employees");
        Assert.Contains("Synthetic employee",list);Assert.DoesNotContain("name=\"DepartmentId\"",list);
        var editor=await client.GetStringAsync("/Admin/Organization?section=employees&mode=edit&selected="+fixture.Employee.Id);
        Assert.Contains("name=\"DepartmentId\"",editor);Assert.DoesNotContain("name=\"UserId\"",editor);Assert.Equal(0,fixture.Writes);
    }

    [Fact] public async Task InvalidCreatePreservesNonSecretDraftAndNeverCallsService()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Admin/CreateAccount","/Admin/Accounts",("UserName","draft.operator"),("InitialPassword","short-secret"),("Roles","Employee"));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        Assert.Equal(0,fixture.Writes);Assert.Contains("draft.operator",html);Assert.DoesNotContain("short-secret",html);
        Assert.Contains("Check the information",html);
    }

    [Fact] public async Task PasswordChangeFailureClearsBothPasswordFields()
    {
        await using var factory=Factory(new());using var client=Client(factory);
        const string marker="synthetic-private-input-marker";
        var response=await Post(client,"/Account/ChangePassword","/Account/ChangePassword",("CurrentPassword",marker),("NewPassword",marker));
        var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.DoesNotContain(marker,html);Assert.Contains("Choose a different password",html);
    }

    [Fact] public async Task AdministratorMutationStillRequiresAntiforgery()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await client.PostAsync("/Admin/SaveDepartment",new FormUrlEncodedContent(new Dictionary<string,string>{{"Code","DEMO"},{"Name","Synthetic"}}));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Equal(0,fixture.Writes);
    }

    [Theory][InlineData("SaveDepartment")][InlineData("SaveEmployee")]
    public async Task OrganizationCheckboxCanSubmitFalse(string action)
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var section=action=="SaveEmployee"?"employees":"departments";
        var page=await client.GetStringAsync("/Admin/Organization?mode=create&section="+section);Assert.Contains("name=\"IsActive\" type=\"hidden\" value=\"false\"",page);
        var response=await Post(client,"/Admin/"+action,"/Admin/Organization",("Code","DEMO"),("Name","Synthetic record"),("DepartmentId",fixture.Department.Id.ToString()),("IsActive","false"));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.False(fixture.SavedActive);
    }

    [Fact] public async Task EmployeeAccountLinkAlwaysComesFromCurrentServerRecord()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Admin/SaveEmployee","/Admin/Organization",("Id",fixture.Employee.Id.ToString()),("Code","DEMO"),("Name","Synthetic record"),("DepartmentId",fixture.Department.Id.ToString()),("UserId",Guid.NewGuid().ToString()),("IsActive","true"));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Equal(fixture.Employee.UserId,fixture.SavedUser);
        response=await Post(client,"/Admin/SaveEmployee","/Admin/Organization",("Code","NEW"),("Name","New synthetic employee"),("DepartmentId",fixture.Department.Id.ToString()),("UserId",Guid.NewGuid().ToString()),("IsActive","true"));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Null(fixture.SavedUser);
    }

    [Theory][InlineData("LastAdministrator",HttpStatusCode.BadRequest,"Keep at least one active system administrator")]
    [InlineData("Conflict",HttpStatusCode.Conflict,"record changed")]
    [InlineData("Forbidden",HttpStatusCode.Forbidden,"cannot perform")]
    public async Task AccessFailuresKeepTheirSecurityStatus(string code,HttpStatusCode status,string message)
    {
        var fixture=new IdentityUiFixture{Failure=code};await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Admin/ChangeAccess","/Admin/Accounts",("UserId",fixture.Account.Id.ToString()),("IsActive","false"),("Roles",Roles.Administrator),("Reason","Synthetic access review"));
        Assert.Equal(status,response.StatusCode);Assert.Contains(message,await response.Content.ReadAsStringAsync(),StringComparison.OrdinalIgnoreCase);
    }

    [Fact] public async Task MfaResetRequiresExplicitVerificationAndDoesNotRecheckItAfterFailure()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Admin/ResetMfa","/Admin/Accounts",("UserId",fixture.Account.Id.ToString()),("Reason","Synthetic recovery"));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Equal(0,fixture.Writes);
        Assert.Contains("Complete independent identity verification",await response.Content.ReadAsStringAsync());
    }

    [Fact] public async Task InvalidAuthenticatorCodeReturnsEnrollmentWithFriendlyError()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Account/SetupMfa","/Account/SetupMfa",("code","000000"));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("That code could not be verified",html);Assert.DoesNotContain("value=\"000000\"",html);
        Assert.Contains("Reveal private setup key",html);
    }
    [Fact]public async Task MfaSetupGetDoesNotStartEnrollmentAndStartRequiresCsrfPost()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var html=await client.GetStringAsync("/Account/SetupMfa");Assert.Equal(0,fixture.EnrollmentStarts);Assert.DoesNotContain("SYNTHETIC-NOT-A-REAL-KEY",html);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await client.GetAsync("/Account/BeginMfa")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync("/Account/BeginMfa",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);Assert.Equal(0,fixture.EnrollmentStarts);
        var response=await Post(client,"/Account/BeginMfa","/Account/SetupMfa");Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal(1,fixture.EnrollmentStarts);Assert.Contains("Reveal private setup key",await response.Content.ReadAsStringAsync());
    }

    [Fact] public async Task ResetTokenDisclosureIsNoStoreAndBehindExplicitReveal()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var response=await Post(client,"/Admin/IssueReset","/Admin/Accounts",("UserId",fixture.Account.Id.ToString()),("Reason","Synthetic private handoff"));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("<details><summary>Reveal private reset token</summary>",html);
        Assert.Contains("no-store",response.Headers.CacheControl!.ToString());Assert.DoesNotContain("role=\"status\"",html);
    }

    [Theory][InlineData("SystemAdministrator",false,true)][InlineData("Employee",true,false)]
    public async Task HomeShowsOnlyRoleAppropriateShortcuts(string role,bool inventory,bool administration)
    {
        await using var factory=Factory(new());using var client=Client(factory);client.DefaultRequestHeaders.Add("X-Fixture-Role",role);
        var html=await client.GetStringAsync("/");
        Assert.Equal(inventory,html.Contains("Find equipment"));Assert.Equal(administration,html.Contains("Manage accounts, roles and credential recovery."));
        Assert.DoesNotContain("Orders",html);
    }

    [Theory][InlineData(true,false,false,"Change password")][InlineData(false,true,false,"Set up MFA")][InlineData(false,false,true,"Sign in again")]
    public async Task HomeSecurityGateHidesTaskShortcuts(bool password,bool enroll,bool challenge,string action)
    {
        var fixture=new IdentityUiFixture{State=new(password,enroll,challenge,"demo")};await using var factory=Factory(fixture);using var client=Client(factory);
        var html=await client.GetStringAsync("/");Assert.Contains(action,html);Assert.DoesNotContain("shortcut-grid",html);
        var protectedPage=await client.GetAsync("/Admin/Accounts");Assert.Equal(HttpStatusCode.Redirect,protectedPage.StatusCode);
    }

    [Fact] public async Task AuditPaginationIsClampedAndRecordsAreReadOnly()
    {
        var fixture=new IdentityUiFixture();await using var factory=Factory(fixture);using var client=Client(factory);
        var html=await client.GetStringAsync("/Admin/Audit?page=-7");
        Assert.Equal(1,fixture.Page);Assert.Contains("Page 1",html);Assert.Contains("Account created",html);
        Assert.Contains("Total event count is not available",html);Assert.Contains("Print current page",html);Assert.Contains("Full details",html);
        Assert.DoesNotContain("action=\"/Admin/Save",html);
    }
}

// Fixtures are restricted to this test assembly; the production composition remains SQL/Identity.
public sealed class IdentityUiHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role=Request.Headers["X-Fixture-Role"].FirstOrDefault()??Roles.Administrator;
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier,"40000000-0000-0000-0000-000000000001"),new Claim(ClaimTypes.Name,"demo"),new Claim(ClaimTypes.Role,role)],Scheme.Name)),Scheme.Name)));
    }
}

public sealed class IdentityUiFixture : IAccountService,IAdministrationService
{
    public DepartmentSummary Department {get;}=new(Guid.Parse("10000000-0000-0000-0000-000000000001"),"DEMO","Synthetic department",true);
    public EmployeeSummary Employee {get;}=new(Guid.Parse("20000000-0000-0000-0000-000000000001"),"DEMO-01","Synthetic employee",Guid.Parse("10000000-0000-0000-0000-000000000001"),Guid.Parse("30000000-0000-0000-0000-000000000001"),true);
    public AccountSummary Account {get;}=new(Guid.Parse("30000000-0000-0000-0000-000000000001"),"demo.admin",true,false,true,[Roles.Administrator]);
    public SessionState State {get;set;}=new(false,false,false,"demo");
    public SignInOutcome SignIn {get;set;}=new(false,false);
    public string? Failure {get;set;} public int Writes {get;private set;} public bool SavedActive {get;private set;}=true;
    public Guid? SavedUser {get;private set;} public int Page {get;private set;}
    private Task Write(){Writes++;if(Failure is {} failure)throw new RuleException(failure);return Task.CompletedTask;}
    public Task<SignInOutcome> LoginAsync(string userName,string password)=>Task.FromResult(SignIn);
    public bool MfaAccepted {get;set;} public string? LastMfaCode {get;private set;} public string? LastRecoveryCode {get;private set;}
    public Task<bool> VerifyMfaAsync(string code,string? recoveryCode=null){LastMfaCode=code;LastRecoveryCode=recoveryCode;return Task.FromResult(MfaAccepted);}
    public Task LogoutAsync()=>Task.CompletedTask;
    public Task<SessionState> StateAsync()=>Task.FromResult(State);
    public Task ChangePasswordAsync(string currentPassword,string newPassword)=>throw new RuleException("PasswordMustChange");
    public Task ResetPasswordAsync(string userName,string token,string newPassword)=>throw new RuleException("InvalidReset");
    public int EnrollmentStarts {get;private set;}
    public Task<MfaSetup> BeginMfaAsync(){EnrollmentStarts++;return Task.FromResult(new MfaSetup("SYNTHETIC-NOT-A-REAL-KEY",""));}
    public bool EnrollmentAccepted {get;set;}
    public Task<string[]> ConfirmMfaAsync(string code)=>EnrollmentAccepted?Task.FromResult(new[]{"SYNTHETIC-RECOVERY"}):throw new RuleException("InvalidMfaCode");
    public Task<IReadOnlyList<AccountSummary>> AccountsAsync()=>Task.FromResult<IReadOnlyList<AccountSummary>>([Account]);
    public async Task<Guid> CreateAccountAsync(string userName,string initialPassword,string[] roles,Guid? employeeId){await Write();return Guid.NewGuid();}
    public Task ChangeAccessAsync(Guid userId,bool isActive,string[] roles,string reason)=>Write();
    public async Task<string> IssueResetAsync(Guid userId,string reason){await Write();return "SYNTHETIC-NOT-A-REAL-TOKEN";}
    public Task ResetMfaAsync(Guid userId,string reason,bool identityVerified)=>Write();
    public Task<OrganizationSnapshot> OrganizationAsync()=>Task.FromResult(new OrganizationSnapshot([Department],[Employee]));
    public Task SaveDepartmentAsync(Guid? id,string code,string name,bool isActive){SavedActive=isActive;return Write();}
    public Task SaveEmployeeAsync(Guid? id,string code,string name,Guid departmentId,Guid? userId,bool isActive){SavedActive=isActive;SavedUser=userId;return Write();}
    public Task<IReadOnlyList<AuditSummary>> AuditAsync(int page){Page=page;return Task.FromResult<IReadOnlyList<AuditSummary>>([new(DateTimeOffset.UtcNow,Account.Id,"AccountCreated","Account",Account.Id,"Synthetic review")]);}
}
