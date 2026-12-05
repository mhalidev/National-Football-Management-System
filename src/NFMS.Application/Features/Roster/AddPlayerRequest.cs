using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Roster;

public record AddPlayerRequest(
    string FullName,
    string Email,
    string Password,
    int ShirtNumber,
    PlayerPosition Position,
    DateOnly DateOfBirth);

public record RosterResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static RosterResult Ok() => new(true, Array.Empty<string>());
    public static RosterResult Fail(params string[] errors) => new(false, errors);
}
