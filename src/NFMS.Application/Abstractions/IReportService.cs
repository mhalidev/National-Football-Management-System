using NFMS.Application.Features.Reports;

namespace NFMS.Application.Abstractions;

public interface IReportService
{
    Task<ReportResult> SubmitAsync(SubmitReportRequest request, CancellationToken ct = default);
}
