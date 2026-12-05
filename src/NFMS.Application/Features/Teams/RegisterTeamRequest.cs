namespace NFMS.Application.Features.Teams;

public record RegisterTeamRequest(
    Guid CountryId,
    string TeamName,
    string? City,
    string? HomeVenue,
    string OwnerFullName,
    string OwnerEmail,
    string Password);

public record RegisterTeamResult(bool Succeeded, Guid? TeamId, IReadOnlyList<string> Errors);
