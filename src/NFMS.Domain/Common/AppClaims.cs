namespace NFMS.Domain.Common;

public static class AppClaims
{
    public const string CountryId = "nfms:country_id";
    public const string TeamId = "nfms:team_id";
    public const string CoachSpecialty = "nfms:coach_specialty";
    public const string WorkerScope = "nfms:worker_scope";
}

public static class Policies
{
    public const string CountryAdmin = "CountryAdminOnly";
    public const string TeamOwner = "TeamOwnerOnly";
    public const string HeadCoach = "HeadCoachOnly";
    public const string SpecialistCoach = "SpecialistCoachOnly";
    public const string AnyCoach = "AnyCoach";
    public const string Player = "PlayerOnly";
    public const string MatchDataWorker = "MatchDataWorkerOnly";
    public const string TeamMember = "TeamMember";

    public static readonly string[] All =
    {
        CountryAdmin, TeamOwner, HeadCoach, SpecialistCoach,
        AnyCoach, Player, MatchDataWorker, TeamMember
    };
}
