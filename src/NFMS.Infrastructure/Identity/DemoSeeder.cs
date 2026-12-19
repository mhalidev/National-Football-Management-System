using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Identity;

// Development helper: two approved clubs with owners and 15 players each. Runs only when Seed:Demo is true.
public static class DemoSeeder
{
    private record Club(string Name, string Code, string City, string Venue,
        string OwnerName, string OwnerEmail, (string Name, PlayerPosition Pos)[] Squad);

    private static readonly int[] Shirts = { 1, 12, 2, 3, 4, 5, 6, 8, 10, 14, 16, 7, 9, 11, 17 };

    private static readonly Club[] Clubs =
    {
        new("Lahore Falcons FC", "lahore", "Lahore", "Gaddafi Ground", "Imran Siddiqui", "owner.lahore@nfms.pk", new[]
        {
            ("Bilal Ahmed", PlayerPosition.Goalkeeper), ("Usman Ghani", PlayerPosition.Goalkeeper),
            ("Hamza Malik", PlayerPosition.Defender), ("Salman Butt", PlayerPosition.Defender),
            ("Waqas Rana", PlayerPosition.Defender), ("Adeel Sheikh", PlayerPosition.Defender),
            ("Naveed Iqbal", PlayerPosition.Defender),
            ("Zeeshan Haider", PlayerPosition.Midfielder), ("Faisal Mehmood", PlayerPosition.Midfielder),
            ("Kamran Javed", PlayerPosition.Midfielder), ("Shahid Raza", PlayerPosition.Midfielder),
            ("Tariq Aziz", PlayerPosition.Midfielder),
            ("Asad Chaudhry", PlayerPosition.Forward), ("Rizwan Akhtar", PlayerPosition.Forward),
            ("Junaid Khan", PlayerPosition.Forward)
        }),
        new("Karachi Harbour FC", "karachi", "Karachi", "Port Stadium", "Farhan Qureshi", "owner.karachi@nfms.pk", new[]
        {
            ("Danish Memon", PlayerPosition.Goalkeeper), ("Arslan Baig", PlayerPosition.Goalkeeper),
            ("Moiz Ansari", PlayerPosition.Defender), ("Saad Hussain", PlayerPosition.Defender),
            ("Owais Qazi", PlayerPosition.Defender), ("Rehan Lakhani", PlayerPosition.Defender),
            ("Fahad Soomro", PlayerPosition.Defender),
            ("Shayan Rizvi", PlayerPosition.Midfielder), ("Talha Mirza", PlayerPosition.Midfielder),
            ("Haroon Abbasi", PlayerPosition.Midfielder), ("Yasir Jamil", PlayerPosition.Midfielder),
            ("Noman Farooq", PlayerPosition.Midfielder),
            ("Daniyal Hashmi", PlayerPosition.Forward), ("Adnan Pasha", PlayerPosition.Forward),
            ("Sufyan Khoso", PlayerPosition.Forward)
        })
    };

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        if (!config.GetValue("Seed:Demo", false)) return;
        var password = config["Seed:DemoPassword"] ?? "Ab@123456";

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NfmsDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var iso = config["Seed:CountryIso"] ?? "PAK";
        var country = await db.Countries.FirstOrDefaultAsync(c => c.IsoCode == iso);
        if (country is null) return;

        var adminEmail = config["Seed:AdminEmail"];
        var admin = string.IsNullOrWhiteSpace(adminEmail) ? null : await users.FindByEmailAsync(adminEmail);

        foreach (var club in Clubs)
        {
            var exists = await db.Teams.IgnoreQueryFilters()
                .AnyAsync(t => t.CountryId == country.Id && t.Name == club.Name);
            if (exists) continue;

            var owner = await CreateUserAsync(users, club.OwnerEmail, club.OwnerName, password, Roles.TeamOwner);
            var team = new Team
            {
                CountryId = country.Id, Name = club.Name, City = club.City, HomeVenue = club.Venue,
                OwnerUserId = owner.Id, Status = TeamStatus.Active,
                ReviewedByUserId = admin?.Id, ReviewedAtUtc = DateTime.UtcNow
            };
            db.Teams.Add(team);
            await db.SaveChangesAsync();

            var claims = new[]
            {
                new Claim(AppClaims.CountryId, country.Id.ToString()),
                new Claim(AppClaims.TeamId, team.Id.ToString())
            };
            await users.AddClaimsAsync(owner, claims);

            for (var i = 0; i < club.Squad.Length; i++)
            {
                var (name, pos) = club.Squad[i];
                var account = await CreateUserAsync(users, $"{club.Code}{i + 1:00}@nfms.pk", name, password, Roles.Player);
                await users.AddClaimsAsync(account, claims);

                db.Players.Add(new Player
                {
                    TeamId = team.Id, UserId = account.Id, FullName = name,
                    ShirtNumber = Shirts[i], Position = pos, IsActive = true,
                    DateOfBirth = new DateOnly(1993 + i % 11, 1 + i % 12, 1 + (i * 2) % 28)
                });
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> users, string email, string fullName, string password, string role)
    {
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new InvalidOperationException($"Demo seed failed for {email}: " +
                string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
        return user;
    }
}
