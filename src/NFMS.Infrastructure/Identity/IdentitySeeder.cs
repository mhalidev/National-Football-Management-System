using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Identity;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<NfmsDbContext>();

        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var iso = config["Seed:CountryIso"] ?? "PAK";
        var countryName = config["Seed:CountryName"] ?? "Pakistan";
        var country = await db.Countries.FirstOrDefaultAsync(c => c.IsoCode == iso);
        if (country is null)
        {
            country = new Country { Name = countryName, IsoCode = iso };
            db.Countries.Add(country);
            await db.SaveChangesAsync();
        }

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email, Email = email, EmailConfirmed = true, FullName = "National Admin"
            };
            var result = await users.CreateAsync(admin, password);
            if (!result.Succeeded)
                throw new InvalidOperationException(
                    "Admin seed failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        if (!await users.IsInRoleAsync(admin, Roles.CountryAdmin))
            await users.AddToRoleAsync(admin, Roles.CountryAdmin);

        var claims = await users.GetClaimsAsync(admin);
        if (!claims.Any(c => c.Type == AppClaims.CountryId))
            await users.AddClaimAsync(admin, new Claim(AppClaims.CountryId, country.Id.ToString()));
    }
}
