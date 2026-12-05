using NFMS.Application.Features.Invitations;

namespace NFMS.Application.Abstractions;

public interface IInvitationService
{
    Task<InvitationResult> SendAsync(SendInvitationRequest request, CancellationToken ct = default);
    Task<InvitationResult> RespondAsync(Guid invitationId, bool accept, CancellationToken ct = default);
}
