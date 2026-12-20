using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using NFMS.Application.Abstractions;
using NFMS.Domain.Common;
using NFMS.Infrastructure.Identity;

namespace NFMS.Web.Auth;

public static class GoogleEndpoints
{
    public static IEndpointRouteBuilder MapGoogleEndpoints(this IEndpointRouteBuilder app)
    {
        // intent=register: a new club owner proves their email. intent=login (default): sign in to an existing account.
        app.MapGet("/auth/google", (string? intent, SignInManager<ApplicationUser> signIn, IConfiguration cfg) =>
        {
            if (string.IsNullOrWhiteSpace(cfg["Authentication:Google:ClientId"]))
                return Results.Redirect("/login?error=nogoogleconfig");

            var kind = intent == "register" ? "register" : "login";
            var props = signIn.ConfigureExternalAuthenticationProperties("Google", $"/auth/google-callback?intent={kind}");
            return Results.Challenge(props, new[] { "Google" });
        });

        app.MapGet("/auth/google-callback", async (
            HttpContext ctx,
            string? intent,
            SignInManager<ApplicationUser> signIn,
            UserManager<ApplicationUser> users,
            RegistrationTicket tickets,
            IAuditService audit) =>
        {
            var info = await signIn.GetExternalLoginInfoAsync();
            await ctx.SignOutAsync(IdentityConstants.ExternalScheme);
            if (info is null) return Results.Redirect("/login?error=google");

            var email = info.Principal.FindFirst(ClaimTypes.Email)?.Value?.Trim();
            var verified = string.Equals(info.Principal.FindFirst("email_verified")?.Value, "true",
                StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(email) || !verified) return Results.Redirect("/login?error=google");

            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                if (intent != "register") return Results.Redirect("/login?error=nogoogle");

                var name = info.Principal.FindFirst(ClaimTypes.Name)?.Value;
                tickets.Issue(ctx, email, string.IsNullOrWhiteSpace(name) ? email.Split('@')[0] : name);
                return Results.Redirect("/register-team");
            }

            if (!user.IsActive || await users.IsLockedOutAsync(user)) return Results.Redirect("/login?error=1");

            if (!user.EmailConfirmed)   // first Google sign-in activates an account a club created for this person
            {
                user.EmailConfirmed = true;
                await users.UpdateAsync(user);
                await audit.LogAsync(AuditActions.EmailVerified, "User", Guid.Parse(user.Id),
                    new { method = "google" }, actorUserId: user.Id);
            }

            await signIn.SignInAsync(user, isPersistent: false);
            return Results.Redirect("/");
        });

        return app;
    }
}
