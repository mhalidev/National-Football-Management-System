using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NFMS.Application.Abstractions;
using NFMS.Infrastructure;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;
using NFMS.Web.Auth;
using NFMS.Web.Components;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// Structured logging: console + rolling file (14 days)
builder.Host.UseSerilog((ctx, lc) => lc
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/nfms-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14));

// Keep login cookies valid across restarts/containers when a key folder is configured
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
        .SetApplicationName("NFMS");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton<NFMS.Web.Auth.RegistrationTicket>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddInfrastructure(builder.Configuration);

var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret))
{
    builder.Services.AddAuthentication().AddGoogle(o =>
    {
        o.ClientId = googleId;
        o.ClientSecret = googleSecret;
        o.ClaimActions.MapJsonKey("email_verified", "email_verified");
        o.Events.OnRemoteFailure = ctx =>
        {
            ctx.Response.Redirect("/login?error=google");
            ctx.HandleResponse();
            return Task.CompletedTask;
        };
    });
}

builder.Services.AddResponseCompression(o =>
{
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
});

// Rate limiting per client IP. /auth/* is strict, public pages are tighter, /health is exempt.
var perMinute = builder.Configuration.GetValue("RateLimit:PerMinute", 600);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) =>
    {
        ctx.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        var path = ctx.Request.Path;
        if (path.StartsWithSegments("/health") || path.StartsWithSegments("/_blazor") || path.StartsWithSegments("/_framework")) return RateLimitPartition.GetNoLimiter("exempt");

        var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (path.StartsWithSegments("/auth"))
            return RateLimitPartition.GetTokenBucketLimiter($"auth:{ip}", _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = 10, TokensPerPeriod = 10, ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                QueueLimit = 0, AutoReplenishment = true
            });

        var isPublic = path.StartsWithSegments("/results") || path.StartsWithSegments("/fixtures")
                       || path.StartsWithSegments("/match");
        return RateLimitPartition.GetFixedWindowLimiter(isPublic ? $"pub:{ip}" : $"ip:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isPublic ? Math.Max(1, perMinute / 5) : perMinute,
                Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            });
    });
});

builder.Services.AddHostedService<NFMS.Web.KeepAliveService>();

var app = builder.Build();

if (app.Configuration.GetValue("Database:MigrateOnStart", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<NfmsDbContext>().Database.MigrateAsync();
}

app.UseSerilogRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseResponseCompression();

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapAuthEndpoints();
app.MapRegistrationEndpoints();
app.MapGoogleEndpoints();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (ctx, report) =>
    {
        ctx.Response.ContentType = "application/json";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString())
        };
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(body));
    }
}).AllowAnonymous();

await IdentitySeeder.SeedAsync(app.Services, app.Configuration);
await DemoSeeder.SeedAsync(app.Services, app.Configuration);

app.Run();





