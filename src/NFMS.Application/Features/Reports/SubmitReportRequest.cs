using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Reports;

public record SubmitReportRequest(
    Guid PlayerId,
    ReportType Type,
    decimal? Rating,
    int? FitnessScore,
    string? InjuryStatus,
    string Summary);

public record ReportResult(bool Succeeded, string? Error)
{
    public static ReportResult Ok() => new(true, null);
    public static ReportResult Fail(string error) => new(false, error);
}

// One place that defines what each specialty may see and write.
public static class SpecialtyRules
{
    public static IReadOnlyList<ReportType> AllowedTypes(CoachSpecialty s) => s switch
    {
        CoachSpecialty.Fitness     => new[] { ReportType.Fitness },
        CoachSpecialty.Goalkeeping => new[] { ReportType.Performance },
        CoachSpecialty.Tactical    => new[] { ReportType.Performance },
        CoachSpecialty.Medical     => new[] { ReportType.Injury, ReportType.Medical },
        _ => Array.Empty<ReportType>()
    };

    // null means every position is visible.
    public static PlayerPosition? OnlyPosition(CoachSpecialty s) =>
        s == CoachSpecialty.Goalkeeping ? PlayerPosition.Goalkeeper : null;
}
