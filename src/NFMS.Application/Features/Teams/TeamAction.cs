namespace NFMS.Application.Features.Teams;

public enum TeamAction { Approve, Reject, Suspend, Reinstate, Remove }

public record TeamActionResult(bool Succeeded, string? Error)
{
    public static TeamActionResult Ok() => new(true, null);
    public static TeamActionResult Fail(string error) => new(false, error);
}
