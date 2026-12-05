namespace NFMS.Application.Abstractions;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string? UserId { get; }
    Guid? CountryId { get; }
    Guid? TeamId { get; }
}
