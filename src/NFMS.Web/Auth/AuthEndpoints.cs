using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NFMS.Infrastructure.Identity;

namespace NFMS.Web.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
            [FromForm] string email,
            [FromForm] string password,
            SignInManager<ApplicationUser> signInManager) =>
        {
            var user = await signInManager.UserManager.FindByEmailAsync((email ?? "").Trim());
            if (user is null || !user.IsActive) return Results.Redirect("/login?error=1");

            var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
            if (!result.Succeeded) return Results.Redirect("/login?error=1");

            // Not verified yet: the only way to verify is Google.
            if (!user.EmailConfirmed) return Results.Redirect("/login?error=verify");

            await signInManager.SignInAsync(user, isPersistent: false);
            return Results.Redirect("/");
        });

        app.MapPost("/auth/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/login");
        });

        return app;
    }
}
