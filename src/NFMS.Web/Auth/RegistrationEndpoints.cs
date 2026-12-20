using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Teams;
using NFMS.Infrastructure.Identity;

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
            RegistrationTicket tickets,
            ITeamRegistrationService service,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signIn) =>
        {
            if (ctx.User.Identity?.IsAuthenticated == true)
                return Results.Redirect(Error("Sign out before registering a new club."));

            // The email comes from Google's verified answer, never from the form.
            var ticket = tickets.Read(ctx);
            if (ticket is null)
                return Results.Redirect(Error("Your Google verification expired. Continue with Google again."));

            var password = "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
            var result = await service.RegisterAsync(new RegisterTeamRequest(
                countryId, teamName, city, homeVenue, ownerName, ticket.Email, password));

            if (!result.Succeeded) return Results.Redirect(Error(string.Join(" ", result.Errors)));

            tickets.Clear(ctx);
            var owner = await users.FindByEmailAsync(ticket.Email);
            if (owner is not null) await signIn.SignInAsync(owner, isPersistent: false);
            return Results.Redirect("/");
        }).AllowAnonymous();

        return app;
    }

    private static string Error(string message) => "/register-team?error=" + Uri.EscapeDataString(message);
}
