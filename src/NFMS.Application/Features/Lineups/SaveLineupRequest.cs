namespace NFMS.Application.Features.Lineups;

public record SlotAssignment(int Slot, Guid PlayerId);

public record SaveLineupRequest(
    Guid MatchId,
    string Formation,
    IReadOnlyList<SlotAssignment> Starters,
    IReadOnlyList<Guid> Bench,
    bool Lock);

public record LineupResult(bool Succeeded, string? Error)
{
    public static LineupResult Ok() => new(true, null);
    public static LineupResult Fail(string error) => new(false, error);
}

public static class FormationRules
{
    public static readonly string[] All = { "4-4-2", "4-3-3", "3-5-2", "4-2-3-1", "5-3-2" };

    // Slot 0 is the goalkeeper. The rest follow the formation, back line first.
    public static int[] Rows(string formation) =>
        new[] { 1 }.Concat(formation.Split('-').Select(int.Parse)).ToArray();
}
