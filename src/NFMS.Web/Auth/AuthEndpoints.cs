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
            var user = await signInManager.UserManager.FindByEmailAsync(email);
            if (user is null || !user.IsActive)
                return Results.Redirect("/login?error=1");

            var result = await signInManager.PasswordSignInAsync(
                user, password, isPersistent: false, lockoutOnFailure: true);

            return result.Succeeded ? Results.Redirect("/me") : Results.Redirect("/login?error=1");
        });

        app.MapPost("/auth/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/login");
        });

        return app;
    }
}
