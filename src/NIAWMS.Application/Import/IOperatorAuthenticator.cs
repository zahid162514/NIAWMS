using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Import;
namespace NIAWMS.Application.Import;
public interface IOperatorAuthenticator{Task AuthenticateAsync(string userName,string password,Func<Task<string>> readMfa);}
