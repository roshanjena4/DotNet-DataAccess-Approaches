using DapperCrud.Api.Common;
using DapperCrud.Api.Dtos;
using DapperCrud.Api.Entities;
using DapperCrud.Api.Repositories;

namespace DapperCrud.Api.Services;

/// <summary>Business rules only. All SQL lives in the repositories.</summary>
public sealed class EmployeeService(IEmployeeRepository employees, IDepartmentRepository departments) : IEmployeeService
{
    public async Task<PagedResult<EmployeeDto>> SearchAsync(EmployeeQuery query, CancellationToken ct)
    {
        var (items, total) = await employees.SearchAsync(query, ct);
        return new PagedResult<EmployeeDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<EmployeeDto> GetAsync(int id, CancellationToken ct) =>
        await employees.GetAsync(id, ct) ?? throw NotFound(id);

    public async Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct)
    {
        await ValidateReferencesAsync(null, request.DepartmentId, request.ManagerId, ct);
        var id = await employees.CreateAsync(new Employee
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim(),
            Salary = request.Salary,
            HireDate = request.HireDate!.Value,
            DepartmentId = request.DepartmentId,
            ManagerId = request.ManagerId
        }, ct);
        return await GetAsync(id, ct);
    }

    public async Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        await ValidateReferencesAsync(id, request.DepartmentId, request.ManagerId, ct);

        var updated = await employees.UpdateAsync(new Employee
        {
            Id = id,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim(),
            HireDate = request.HireDate!.Value,
            DepartmentId = request.DepartmentId,
            ManagerId = request.ManagerId
        }, request.RowVersion, ct);

        if (!updated) throw Stale();
        return await GetAsync(id, ct);
    }

    public async Task<EmployeeDto> ChangeSalaryAsync(int id, ChangeSalaryRequest request, string changedBy, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        if (!await employees.ChangeSalaryAsync(id, request.NewSalary, request.RowVersion, changedBy, ct))
            throw Stale();
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        if (await employees.HasReportsAsync(id, ct))
            throw new ConflictException("This employee manages other employees. Reassign them first.");
        if (!await employees.SoftDeleteAsync(id, ct)) throw NotFound(id);
    }

    public async Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        return await employees.GetSalaryHistoryAsync(id, ct);
    }

    private async Task EnsureExistsAsync(int id, CancellationToken ct)
    {
        if (!await employees.ExistsAsync(id, ct)) throw NotFound(id);
    }

    private async Task ValidateReferencesAsync(int? employeeId, int departmentId, int? managerId, CancellationToken ct)
    {
        if (!await departments.ExistsAsync(departmentId, ct))
            throw new BusinessRuleException($"Department {departmentId} does not exist.");
        if (managerId is null) return;
        if (managerId == employeeId)
            throw new BusinessRuleException("An employee cannot be their own manager.");
        if (!await employees.ExistsAsync(managerId.Value, ct))
            throw new BusinessRuleException($"Manager {managerId} does not exist.");
    }

    private static NotFoundException NotFound(int id) => new($"Employee {id} was not found.");
    private static ConflictException Stale() => new("This employee was changed by someone else. Reload and try again.");
}
