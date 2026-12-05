using System.Security.Claims;
using NFMS.Domain.Common;

namespace NFMS.Application.Common;

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal user) =>
        user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public static Guid? GetCountryId(this ClaimsPrincipal user) =>
        ParseGuid(user.FindFirst(AppClaims.CountryId)?.Value);

    public static Guid? GetTeamId(this ClaimsPrincipal user) =>
        ParseGuid(user.FindFirst(AppClaims.TeamId)?.Value);

    public static string? GetCoachSpecialty(this ClaimsPrincipal user) =>
        user.FindFirst(AppClaims.CoachSpecialty)?.Value;

    public static string? GetWorkerScope(this ClaimsPrincipal user) =>
        user.FindFirst(AppClaims.WorkerScope)?.Value;

    private static Guid? ParseGuid(string? value) =>
        Guid.TryParse(value, out var id) ? id : null;
}
