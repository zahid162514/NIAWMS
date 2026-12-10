namespace NIAWMS.Application.Identity;

public interface IAdminBootstrap { Task<Guid> CreateAsync(string userName, string password); Task<string> RecoverAsync(string userName); }
