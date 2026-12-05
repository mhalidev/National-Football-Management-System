using System.Text.Json;
using NFMS.Application.Abstractions;
using NFMS.Domain.Entities;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;

    public AuditService(NfmsDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public async Task LogAsync(
        string action, string entityType, Guid entityId,
        object? details = null, Guid? countryId = null, Guid? teamId = null,
        string? actorUserId = null, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId ?? _user.UserId ?? "system",
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString(),
            Details = details is null ? null : JsonSerializer.Serialize(details),
            CountryId = countryId ?? _user.CountryId,
            TeamId = teamId ?? _user.TeamId
        });

        await _db.SaveChangesAsync(ct);
    }
}
