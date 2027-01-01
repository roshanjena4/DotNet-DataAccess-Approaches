using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Dtos;

namespace EfCoreCodeFirst.Api.Services;

// Controllers depend on these interfaces only. All three projects share them; the implementation differs.

public interface IEmployeeService
{
    Task<PagedResult<EmployeeDto>> SearchAsync(EmployeeQuery query, CancellationToken ct);
    Task<EmployeeDto> GetAsync(int id, CancellationToken ct);
    Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct);
    Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct);
    Task<EmployeeDto> ChangeSalaryAsync(int id, ChangeSalaryRequest request, string changedBy, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct);
}

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct);
    Task<DepartmentDetailDto> GetAsync(int id, CancellationToken ct);
    Task<DepartmentDto> CreateAsync(SaveDepartmentRequest request, CancellationToken ct);
    Task UpdateAsync(int id, SaveDepartmentRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<SalaryRaiseResult> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct);
}

public interface IReportService
{
    Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct);
    Task<IReadOnlyList<RankedEmployeeDto>> GetTopEarnersPerDepartmentAsync(int top, CancellationToken ct);
    Task<IReadOnlyList<DepartmentSummaryDto>> GetDepartmentSummaryAsync(CancellationToken ct);
}
