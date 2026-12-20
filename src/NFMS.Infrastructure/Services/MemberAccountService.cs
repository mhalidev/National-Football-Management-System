using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using NFMS.Application.Abstractions;
using NFMS.Infrastructure.Identity;

namespace NFMS.Infrastructure.Services;

// Creates club members (players, coaches, workers). They sign in with Google using this email,
// which activates the account. The password below is random and never known to anyone.
public class MemberAccountService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly IEmailPolicy _policy;

    public MemberAccountService(UserManager<ApplicationUser> users, IEmailPolicy policy)
    { _users = users; _policy = policy; }

    public async Task<(ApplicationUser? User, string? Error)> CreateAsync(
        string email, string fullName, string role, IEnumerable<Claim> claims, CancellationToken ct)
    {
        var problem = await _policy.ValidateAsync(email, ct);
        if (problem is not null) return (null, problem);
        if (await _users.FindByEmailAsync(email) is not null)
            return (null, "An account with this email already exists.");

        var account = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = false, FullName = fullName };
        var created = await _users.CreateAsync(account, "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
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
}
