using Microsoft.AspNetCore.Mvc;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Teams;

namespace NFMS.Web.Auth;

public static class RegistrationEndpoints
{
    public static IEndpointRouteBuilder MapRegistrationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/register-team", async (
            HttpContext ctx,
            [FromForm] Guid countryId,
            [FromForm] string teamName,
            [FromForm] string? city,
            [FromForm] string? homeVenue,
            [FromForm] string ownerName,
            [FromForm] string email,
            [FromForm] string password,
            [FromForm] string confirmPassword,
            ITeamRegistrationService service) =>
        {
            if (ctx.User.Identity?.IsAuthenticated == true)
                return Results.Redirect(Error("Sign out before registering a new team."));

            if (password != confirmPassword)
                return Results.Redirect(Error("Passwords do not match."));

            var result = await service.RegisterAsync(new RegisterTeamRequest(
                countryId, teamName, city, homeVenue, ownerName, email, password));

            return result.Succeeded
                ? Results.Redirect($"/verify-email?email={Uri.EscapeDataString(email.Trim())}&sent={(result.Errors.Count == 0 ? 1 : 0)}")
                : Results.Redirect(Error(string.Join(" ", result.Errors)));
        }).AllowAnonymous();

        return app;
    }

    private static string Error(string message) =>
        "/register-team?error=" + Uri.EscapeDataString(message);
}

