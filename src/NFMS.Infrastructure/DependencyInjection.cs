using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NFMS.Application.Abstractions;
using NFMS.Infrastructure.BackgroundJobs;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;
using NFMS.Infrastructure.Services;

namespace NFMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        // Cache: Redis when configured, in-memory otherwise.
        var redis = configuration["Redis:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(redis))
            services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "nfms:"; });
        else
            services.AddDistributedMemoryCache();

        services.AddSingleton<PublicCache>();
        services.AddSingleton<PublicCacheInterceptor>();
        services.AddSingleton<INotificationBroadcaster, NotificationBroadcaster>();

        services.AddDbContext<NfmsDbContext>((sp, options) =>
            options.UseNpgsql(connectionString)
                   .AddInterceptors(sp.GetRequiredService<PublicCacheInterceptor>()));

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

        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ITeamRegistrationService, TeamRegistrationService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ITeamApprovalService, TeamApprovalService>();
        services.AddScoped<IRosterService, RosterService>();
        services.AddScoped<IInvitationService, InvitationService>();
        services.AddScoped<ICoachService, CoachService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IOversightService, OversightService>();
        services.AddScoped<ILineupService, LineupService>();
        services.AddScoped<IMatchResultService, MatchResultService>();
        services.AddScoped<IWorkerAdminService, WorkerAdminService>();
        services.AddScoped<IMatchLifecycleService, MatchLifecycleService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IPublicService, PublicService>();

        services.AddHttpClient<BrevoEmailSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<LogEmailSender>();
        services.AddScoped<IMailSender>(sp => string.IsNullOrWhiteSpace(configuration["Email:Brevo:ApiKey"])
            ? sp.GetRequiredService<LogEmailSender>()
            : sp.GetRequiredService<BrevoEmailSender>());
        services.AddSingleton<IEmailPolicy, EmailPolicy>();
        services.AddScoped<IOtpService, OtpService>();
        services.AddScoped<MemberAccountService>();

        var jobsEnabled = configuration.GetValue("Jobs:Enabled", true);
        services.AddSingleton(new NFMS.Infrastructure.BackgroundJobs.WorkerHeartbeat { Enabled = jobsEnabled });
        services.AddHealthChecks()
            .AddCheck<NFMS.Infrastructure.Health.DatabaseHealthCheck>("database")
            .AddCheck<NFMS.Infrastructure.Health.CacheHealthCheck>("cache")
            .AddCheck<NFMS.Infrastructure.Health.WorkerHealthCheck>("background-worker");
        if (jobsEnabled) services.AddHostedService<MatchLifecycleWorker>();
        return services;
    }
}


