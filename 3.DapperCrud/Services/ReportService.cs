using DapperCrud.Api.Dtos;
using DapperCrud.Api.Repositories;

namespace DapperCrud.Api.Services;

public sealed class ReportService(IEmployeeRepository employees, IDepartmentRepository departments) : IReportService
{
    public Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct) =>
        employees.GetNthHighestSalaryAsync(n, ct);

    public Task<IReadOnlyList<RankedEmployeeDto>> GetTopEarnersPerDepartmentAsync(int top, CancellationToken ct) =>
        employees.GetTopEarnersPerDepartmentAsync(top, ct);

    public Task<IReadOnlyList<DepartmentSummaryDto>> GetDepartmentSummaryAsync(CancellationToken ct) =>
        departments.GetSummaryAsync(ct);
}
