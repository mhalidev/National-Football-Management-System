using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Oversight;

public record OversightFilter(
    Guid? PlayerId,
    Guid? CoachId,
    ReportType? Type,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int Page,
    int PageSize);

public record OversightReportRow(
    DateTime CreatedAtUtc,
    string Player,
    string Coach,
    string Specialty,
    ReportType Type,
    decimal? Rating,
    int? FitnessScore,
    string? InjuryStatus,
    string Summary);

public record CoachActivityRow(string Coach, string Specialty, int Reports, DateTime? LastReportUtc);
public record PlayerFlagRow(string Player, string? InjuryStatus, DateTime ReportedAtUtc);
public record OptionItem(Guid Id, string Name);

public record OversightPage(
    int Total,
    IReadOnlyList<OversightReportRow> Rows,
    IReadOnlyList<CoachActivityRow> CoachActivity,
    IReadOnlyList<PlayerFlagRow> LatestInjuries,
    IReadOnlyList<OptionItem> Players,
    IReadOnlyList<OptionItem> Coaches);
