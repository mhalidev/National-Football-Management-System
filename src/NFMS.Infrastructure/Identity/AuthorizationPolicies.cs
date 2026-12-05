using Microsoft.Extensions.DependencyInjection;
using NFMS.Domain.Common;

namespace NFMS.Infrastructure.Identity;

public static class AuthorizationPolicies
{
    public static IServiceCollection AddNfmsAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(o =>
        {
            o.AddPolicy(Policies.CountryAdmin, p => p
                .RequireRole(Roles.CountryAdmin)
                .RequireClaim(AppClaims.CountryId));

            o.AddPolicy(Policies.TeamOwner, p => p
                .RequireRole(Roles.TeamOwner)
                .RequireClaim(AppClaims.TeamId));

            o.AddPolicy(Policies.HeadCoach, p => p
                .RequireRole(Roles.HeadCoach)
                .RequireClaim(AppClaims.TeamId));

            o.AddPolicy(Policies.SpecialistCoach, p => p
                .RequireRole(Roles.SpecialistCoach)
                .RequireClaim(AppClaims.TeamId)
                .RequireClaim(AppClaims.CoachSpecialty));

            o.AddPolicy(Policies.AnyCoach, p => p
                .RequireRole(Roles.HeadCoach, Roles.SpecialistCoach)
                .RequireClaim(AppClaims.TeamId));

            o.AddPolicy(Policies.Player, p => p
                .RequireRole(Roles.Player)
                .RequireClaim(AppClaims.TeamId));

            o.AddPolicy(Policies.MatchDataWorker, p => p
                .RequireRole(Roles.MatchDataWorker)
                .RequireClaim(AppClaims.CountryId)
                .RequireClaim(AppClaims.WorkerScope));

            o.AddPolicy(Policies.TeamMember, p => p
                .RequireRole(Roles.TeamOwner, Roles.HeadCoach, Roles.SpecialistCoach, Roles.Player)
                .RequireClaim(AppClaims.TeamId));
        });

        return services;
    }
}
