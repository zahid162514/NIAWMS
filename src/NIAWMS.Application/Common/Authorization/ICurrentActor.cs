namespace NIAWMS.Application.Common.Authorization;

public interface ICurrentActor { Task<ActorContext> RequireAsync(CancellationToken cancellationToken = default); }
