using HMS.Data;
using HMS.Models;
using System.Data;

namespace HMS.Services;

public sealed class ReportsService(AppUser? currentUser = null)
{
    private readonly ReportsRepository repository = new();

    public Task<ReportSummary> GetSummaryAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.GetSummaryAsync(startDate, endDate, actor, cancellationToken);
    }

    public Task<DataTable> GetReportDataAsync(
        string reportType,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.GetReportDataAsync(reportType, startDate, endDate, actor, cancellationToken);
    }
}
