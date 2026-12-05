namespace NFMS.Application.Abstractions;

public interface IAuditService
{
    Task LogAsync(
        string action,
        string entityType,
        Guid entityId,
        object? details = null,
        Guid? countryId = null,
        Guid? teamId = null,
        CancellationToken ct = default);
}
