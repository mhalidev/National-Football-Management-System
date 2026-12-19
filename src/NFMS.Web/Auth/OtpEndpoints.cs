using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NFMS.Application.Abstractions;
using NFMS.Domain.Common;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;

namespace NFMS.Web.Auth;

public static class OtpEndpoints
{
    private const string BadCode = "That code is wrong or has expired. Request a new one.";
    private static string Esc(string s) => Uri.EscapeDataString(s ?? "");

    public static IEndpointRouteBuilder MapOtpEndpoints(this IEndpointRouteBuilder app)
    {
        // Request a code. The response is identical whether or not the account exists.
        app.MapPost("/auth/send-code", async (
            [FromForm] string email,
            [FromForm] string kind,
            UserManager<ApplicationUser> users,
            IOtpService otp) =>
        {
            email = (email ?? "").Trim();
            var setPassword = kind == "setpassword";
            var target = (setPassword ? "/activate" : "/verify-email") + $"?email={Esc(email)}&sent=1";

            var user = email.Length == 0 ? null : await users.FindByEmailAsync(email);
            if (user is not null && user.IsActive && (setPassword || !user.EmailConfirmed))
                await otp.SendAsync(user.Id, user.Email!, user.FullName,
                    setPassword ? OtpPurpose.SetPassword : OtpPurpose.VerifyEmail);

            return Results.Redirect(target);
        });

        // Registration: confirm the email with a code, then the person signs in with the password they chose.
        app.MapPost("/auth/verify-otp", async (
            [FromForm] string email,
            [FromForm] string code,
            UserManager<ApplicationUser> users,
            IOtpService otp,
            IAuditService audit) =>
        {
            email = (email ?? "").Trim();
            var back = $"/verify-email?email={Esc(email)}&error=";

            var user = await users.FindByEmailAsync(email);
            if (user is null || !user.IsActive) return Results.Redirect(back + Esc(BadCode));
            if (await otp.VerifyAsync(user.Id, OtpPurpose.VerifyEmail, code) != OtpVerifyStatus.Ok)
                return Results.Redirect(back + Esc(BadCode));

            user.EmailConfirmed = true;
            await users.UpdateAsync(user);
            await audit.LogAsync(AuditActions.EmailVerified, "User", Guid.Parse(user.Id), null, actorUserId: user.Id);

            return Results.Redirect("/login?verified=1");
        });

        // Activation (invited members) and password reset: code plus a new password, then signed in.
        app.MapPost("/auth/set-password", async (
            [FromForm] string email,
            [FromForm] string code,
            [FromForm] string password,
            [FromForm] string confirmPassword,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signIn,
            IOtpService otp,
            IAuditService audit) =>
        {
            email = (email ?? "").Trim();
            string Back(string message) => $"/activate?email={Esc(email)}&error={Esc(message)}";

            if (password != confirmPassword) return Results.Redirect(Back("The passwords do not match."));

            var user = await users.FindByEmailAsync(email);
            if (user is null || !user.IsActive) return Results.Redirect(Back(BadCode));

            // Check the password rules first so a weak password does not use up the code.
            foreach (var validator in users.PasswordValidators)
            {
                var check = await validator.ValidateAsync(users, user, password);
                if (!check.Succeeded)
                    return Results.Redirect(Back(string.Join(" ", check.Errors.Select(e => e.Description))));
            }

            if (await otp.VerifyAsync(user.Id, OtpPurpose.SetPassword, code) != OtpVerifyStatus.Ok)
                return Results.Redirect(Back(BadCode));

            var token = await users.GeneratePasswordResetTokenAsync(user);
            var reset = await users.ResetPasswordAsync(user, token, password);
            if (!reset.Succeeded)
                return Results.Redirect(Back(string.Join(" ", reset.Errors.Select(e => e.Description))));

            user.EmailConfirmed = true;
            await users.UpdateAsync(user);
            await users.ResetAccessFailedCountAsync(user);
            await users.SetLockoutEndDateAsync(user, null);
            await audit.LogAsync(AuditActions.PasswordSet, "User", Guid.Parse(user.Id), null, actorUserId: user.Id);

            await signIn.SignInAsync(user, isPersistent: false);
            return Results.Redirect("/");
        });

        return app;
    }
}
