using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NFMS.Application.Abstractions;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;

namespace NFMS.Web.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
            [FromForm] string email,
            [FromForm] string password,
            SignInManager<ApplicationUser> signInManager,
            IOtpService otp) =>
        {
            var user = await signInManager.UserManager.FindByEmailAsync((email ?? "").Trim());
            if (user is null || !user.IsActive) return Results.Redirect("/login?error=1");

            var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
            if (!result.Succeeded) return Results.Redirect("/login?error=1");

            // Correct password but the email was never verified: send a code instead of signing in.
            if (!user.EmailConfirmed)
            {
                await otp.SendAsync(user.Id, user.Email!, user.FullName, OtpPurpose.VerifyEmail);
                return Results.Redirect($"/verify-email?email={Uri.EscapeDataString(user.Email!)}&sent=1");
            }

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
