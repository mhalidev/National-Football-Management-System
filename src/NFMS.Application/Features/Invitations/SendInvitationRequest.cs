using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Invitations;

public record SendInvitationRequest(
    Guid ToTeamId,
    DateTime ProposedAtUtc,
    string Venue,
    MatchKind MatchKind);

public record InvitationResult(bool Succeeded, string? Error)
{
    public static InvitationResult Ok() => new(true, null);
    public static InvitationResult Fail(string error) => new(false, error);
}
