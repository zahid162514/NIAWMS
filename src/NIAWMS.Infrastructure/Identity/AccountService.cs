using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Transactions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Identity;

public sealed class AccountService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    IHttpContextAccessor http, IUnitOfWork unit, IAuditWriter audit, ILogger<AccountService> logger) : IAccountService
{
    private async Task<ApplicationUser> UserAsync()
    {
        var user = await users.GetUserAsync(http.HttpContext!.User);
        return user is { IsActive: true } ? user : throw new RuleException("Forbidden");
    }

    public async Task<SignInOutcome> LoginAsync(string userName, string password)
    {
        var user = await users.FindByNameAsync(userName.Trim());
        if (user is null || !user.IsActive)
        {
            // Do password-hash work for unknown/disabled identities too.
            _ = users.PasswordHasher.VerifyHashedPassword(new ApplicationUser(), DummyHash, password);
            logger.LogWarning("Security event: rejected login");
            return new(false, false);
        }
        var result = await signIn.PasswordSignInAsync(user, password, false, true);
        logger.LogInformation("Security event: login outcome {Outcome} for account {AccountId}", result.Succeeded ? "Success" : result.RequiresTwoFactor ? "MfaRequired" : "Denied", user.Id);
        return new(result.Succeeded, result.RequiresTwoFactor);
    }

    private static readonly string DummyHash = new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString("N"));

    public async Task<bool> VerifyMfaAsync(string code, string? recoveryCode = null)
    {
        var pending = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (pending is not { IsActive: true }) return false;
        var result = string.IsNullOrWhiteSpace(recoveryCode)
            ? await signIn.TwoFactorAuthenticatorSignInAsync(code.Replace(" ", "").Replace("-", ""), false, false)
            : await signIn.TwoFactorRecoveryCodeSignInAsync(recoveryCode.Replace(" ", ""));
        logger.LogInformation("Security event: MFA {Outcome} for account {AccountId}", result.Succeeded ? "Success" : "Denied", pending.Id);
        return result.Succeeded;
    }

    public Task LogoutAsync() => signIn.SignOutAsync();

    public async Task<SessionState> StateAsync()
    {
        var user = await UserAsync();
        var roles = await users.GetRolesAsync(user);
        var privileged = roles.Intersect(Roles.Privileged).Any();
        return new(user.MustChangePassword, privileged && !user.TwoFactorEnabled,
            privileged && user.TwoFactorEnabled && http.HttpContext!.User.FindFirstValue("amr") != "mfa", user.UserName!);
    }

    public async Task ChangePasswordAsync(string currentPassword, string newPassword)
    {
        if (currentPassword == newPassword) throw new RuleException("PasswordMustChange");
        var user = await UserAsync();
        await unit.ExecuteAsync(async () =>
        {
            IdentityResultGuard.Require(await users.ChangePasswordAsync(user, currentPassword, newPassword));
            user.MustChangePassword = false;
            user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            audit.Stage(user.Id, "PasswordChanged", "Account", user.Id);
            return true;
        });
        await signIn.SignOutAsync(); // Reauthenticate; never preserve a stale MFA/session claim.
    }

    public async Task ResetPasswordAsync(string userName, string token, string newPassword)
    {
        var user = await users.FindByNameAsync(userName.Trim());
        if (user is not { IsActive: true }) throw new RuleException("InvalidReset");
        await unit.ExecuteAsync(async () =>
        {
            var result = await users.ResetPasswordAsync(user, token, newPassword);
            if (!result.Succeeded) throw new RuleException("InvalidReset");
            user.MustChangePassword = false;
            user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            audit.Stage(user.Id, "PasswordResetCompleted", "Account", user.Id);
            return true;
        });
    }

    public async Task<MfaSetup> BeginMfaAsync()
    {
        var user = await UserAsync();
        if (user.MustChangePassword || user.TwoFactorEnabled) throw new RuleException("InvalidMfaEnrollmentState");
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (key is null)
        {
            await unit.ExecuteAsync(async () =>
            {
                IdentityResultGuard.Require(await users.ResetAuthenticatorKeyAsync(user));
                audit.Stage(user.Id, "MfaEnrollmentStarted", "Account", user.Id);
                return true;
            });
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        return new(key!, $"otpauth://totp/NIAWMS:{Uri.EscapeDataString(user.UserName!)}?secret={key}&issuer=NIAWMS&digits=6");
    }

    public async Task<string[]> ConfirmMfaAsync(string code)
    {
        var user = await UserAsync();
        if (user.MustChangePassword || user.TwoFactorEnabled) throw new RuleException("InvalidMfaEnrollmentState");
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code.Replace(" ", "").Replace("-", "")))
            throw new RuleException("InvalidMfaCode");
        var codes = await unit.ExecuteAsync(async () =>
        {
            IdentityResultGuard.Require(await users.SetTwoFactorEnabledAsync(user, true));
            user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            var generated = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))!.ToArray();
            audit.Stage(user.Id, "MfaEnrolled", "Account", user.Id);
            return generated;
        });
        await signIn.SignOutAsync();
        return codes;
    }
}
