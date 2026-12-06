using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<NfmsDbContext>(options => options.UseNpgsql(connectionString));

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        }).AddIdentityCookies(o =>
        {
            o.ApplicationCookie?.Configure(c =>
            {
                c.LoginPath = "/login";
                c.AccessDeniedPath = "/access-denied";
                c.Cookie.HttpOnly = true;
                c.SlidingExpiration = true;
                c.ExpireTimeSpan = TimeSpan.FromHours(8);
            });
        });

        services.AddIdentityCore<ApplicationUser>(o =>
        {
            o.User.RequireUniqueEmail = true;
            o.Password.RequiredLength = 8;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        })
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<NfmsDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders();

        services.AddNfmsAuthorization();
        services.AddScoped<NFMS.Application.Abstractions.IOversightService, NFMS.Infrastructure.Services.OversightService>();
        services.AddScoped<NFMS.Application.Abstractions.IReportService, NFMS.Infrastructure.Services.ReportService>();
        services.AddScoped<NFMS.Application.Abstractions.ICoachService, NFMS.Infrastructure.Services.CoachService>();
        services.AddScoped<NFMS.Application.Abstractions.IInvitationService, NFMS.Infrastructure.Services.InvitationService>();
        services.AddScoped<NFMS.Application.Abstractions.IRosterService, NFMS.Infrastructure.Services.RosterService>();
        services.AddScoped<NFMS.Application.Abstractions.ITeamApprovalService, NFMS.Infrastructure.Services.TeamApprovalService>();
        services.AddScoped<NFMS.Application.Abstractions.IDashboardService, NFMS.Infrastructure.Services.DashboardService>();
        services.AddScoped<NFMS.Application.Abstractions.ITeamRegistrationService, NFMS.Infrastructure.Services.TeamRegistrationService>();
        services.AddScoped<NFMS.Application.Abstractions.IAuditService, NFMS.Infrastructure.Services.AuditService>();
        return services;
    }
}











