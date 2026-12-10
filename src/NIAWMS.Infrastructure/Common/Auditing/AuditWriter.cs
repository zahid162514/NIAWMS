using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Common.Auditing;

public sealed class AuditWriter(NiawmsDbContext db, IClock clock, IHttpContextAccessor http) : IAuditWriter
{
    public void Stage(Guid actorId, string action, string entityType, Guid entityId, string? reason = null) => db.AuditEvents.Add(new AuditEvent
    {
        ActorId = actorId, AtUtc = clock.UtcNow, Action = action, EntityType = entityType, EntityId = entityId,
        Reason = reason, CorrelationId = http.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N")
    });
}

