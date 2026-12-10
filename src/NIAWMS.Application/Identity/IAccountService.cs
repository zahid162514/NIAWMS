namespace NIAWMS.Application.Identity;

public interface IAccountService
{
    Task<SignInOutcome> LoginAsync(string userName, string password);
    Task<bool> VerifyMfaAsync(string code, string? recoveryCode = null);
    Task LogoutAsync();
    Task<SessionState> StateAsync();
    Task ChangePasswordAsync(string currentPassword, string newPassword);
    Task ResetPasswordAsync(string userName, string token, string newPassword);
    Task<MfaSetup> BeginMfaAsync();
    Task<string[]> ConfirmMfaAsync(string code);
}

