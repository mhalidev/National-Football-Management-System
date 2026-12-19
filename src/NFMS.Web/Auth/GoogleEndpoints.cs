using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using NFMS.Infrastructure.Identity;

namespace NFMS.Web.Auth;

public static class GoogleEndpoints
{
    public static IEndpointRouteBuilder MapGoogleEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/auth/google", (SignInManager<ApplicationUser> signIn, IConfiguration cfg) =>
        {
            if (string.IsNullOrWhiteSpace(cfg["Authentication:Google:ClientId"]))
                return Results.Redirect("/login?error=nogoogleconfig");

            var props = signIn.ConfigureExternalAuthenticationProperties("Google", "/auth/google-callback");
            return Results.Challenge(props, new[] { "Google" });
        });

        app.MapGet("/auth/google-callback", async (
            HttpContext ctx,
            SignInManager<ApplicationUser> signIn,
            UserManager<ApplicationUser> users) =>
        {
            var info = await signIn.GetExternalLoginInfoAsync();
            await ctx.SignOutAsync(IdentityConstants.ExternalScheme);
            if (info is null) return Results.Redirect("/login?error=google");

            var email = info.Principal.FindFirst(ClaimTypes.Email)?.Value;
            var verified = string.Equals(info.Principal.FindFirst("email_verified")?.Value, "true",
                StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(email) || !verified) return Results.Redirect("/login?error=google");

            // Google only signs people in to accounts that already exist (registered, or added by their club).
            var user = await users.FindByEmailAsync(email);
            if (user is null || !user.IsActive) return Results.Redirect("/login?error=nogoogle");
            if (await users.IsLockedOutAsync(user)) return Results.Redirect("/login?error=1");

            if (!user.EmailConfirmed)   // Google has verified this mailbox
            {
                user.EmailConfirmed = true;
                await users.UpdateAsync(user);
            }

            await signIn.SignInAsync(user, isPersistent: false);
            return Results.Redirect("/");
        });

        return app;
    }
}
