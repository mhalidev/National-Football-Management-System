using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using NFMS.Application.Abstractions;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;

namespace NFMS.Infrastructure.Services;

// Creates club members (players, coaches, workers) who must activate their own account by email code.
public class MemberAccountService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly IEmailPolicy _policy;
    private readonly IOtpService _otp;

    public MemberAccountService(UserManager<ApplicationUser> users, IEmailPolicy policy, IOtpService otp)
    { _users = users; _policy = policy; _otp = otp; }

    public async Task<(ApplicationUser? User, string? Error)> CreateAsync(
        string email, string fullName, string role, IEnumerable<Claim> claims, CancellationToken ct)
    {
        var problem = await _policy.ValidateAsync(email, ct);
        if (problem is not null) return (null, problem);
        if (await _users.FindByEmailAsync(email) is not null)
            return (null, "An account with this email already exists.");

        var account = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = false, FullName = fullName };
        var created = await _users.CreateAsync(account, RandomPassword());
        if (!created.Succeeded) return (null, string.Join(" ", created.Errors.Select(e => e.Description)));

        try
        {
            var r = await _users.AddToRoleAsync(account, role);
            if (!r.Succeeded) throw new InvalidOperationException("Could not assign the role.");
            var c = await _users.AddClaimsAsync(account, claims);
            if (!c.Succeeded) throw new InvalidOperationException("Could not add the claims.");
            return (account, null);
        }
        catch
        {
            await _users.DeleteAsync(account);
            throw;
        }
    }

    public Task DeleteAsync(ApplicationUser user) => _users.DeleteAsync(user);

    // "invitation" completes the sentence "You've been added to ...".
    public Task<OtpSendStatus> InviteAsync(ApplicationUser user, string invitation, CancellationToken ct) =>
        _otp.SendAsync(user.Id, user.Email!, user.FullName, OtpPurpose.SetPassword, invitation, ct);

    // Nobody knows this password: the member sets their own through the emailed code.
    private static string RandomPassword() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
}
