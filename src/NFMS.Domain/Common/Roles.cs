namespace NFMS.Domain.Common;

public static class Roles
{
    public const string CountryAdmin = "CountryAdmin";
    public const string TeamOwner = "TeamOwner";
    public const string HeadCoach = "HeadCoach";
    public const string SpecialistCoach = "SpecialistCoach";
    public const string Player = "Player";
    public const string MatchDataWorker = "MatchDataWorker";

    public static readonly string[] All =
        { CountryAdmin, TeamOwner, HeadCoach, SpecialistCoach, Player, MatchDataWorker };
}
