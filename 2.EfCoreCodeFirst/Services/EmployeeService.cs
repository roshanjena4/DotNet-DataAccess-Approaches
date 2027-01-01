using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;
using EfCoreCodeFirst.Api.Repositories;

namespace EfCoreCodeFirst.Api.Services;

/// <summary>Business rules. It knows nothing about EF Core, so it can be unit tested with a fake IUnitOfWork.</summary>
public sealed class EmployeeService(IUnitOfWork uow) : IEmployeeService
{
    public async Task<PagedResult<EmployeeDto>> SearchAsync(EmployeeQuery query, CancellationToken ct)
    {
        var (items, total) = await uow.Employees.SearchAsync(query, ct);
        return new PagedResult<EmployeeDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<EmployeeDto> GetAsync(int id, CancellationToken ct) =>
        await uow.Employees.GetDtoAsync(id, ct) ?? throw NotFound(id);

    public async Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct)
    {
        await ValidateReferencesAsync(null, request.DepartmentId, request.ManagerId, ct);

        var employee = new Employee
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim(),
            Salary = request.Salary,
            HireDate = request.HireDate!.Value,
            DepartmentId = request.DepartmentId,
            ManagerId = request.ManagerId
        };
        uow.Employees.Add(employee);
        await uow.SaveChangesAsync(ct); // INSERT; the generated Id is copied back into the entity
        return await GetAsync(employee.Id, ct);
    }

    public async Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        var employee = await FindAsync(id, ct);
        await ValidateReferencesAsync(id, request.DepartmentId, request.ManagerId, ct);

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.Email = request.Email.Trim();
        employee.HireDate = request.HireDate!.Value;
        employee.DepartmentId = request.DepartmentId;
        employee.ManagerId = request.ManagerId;
        employee.UpdatedAt = DateTime.UtcNow; // forces an UPDATE, so the version is checked even if nothing else changed
        uow.Employees.ExpectRowVersion(employee, request.RowVersion);

        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<EmployeeDto> ChangeSalaryAsync(int id, ChangeSalaryRequest request, string changedBy, CancellationToken ct)
    {
        var employee = await FindAsync(id, ct);

        uow.Employees.AddSalaryHistory(new SalaryHistory
        {
            EmployeeId = id,
            OldSalary = employee.Salary,
            NewSalary = request.NewSalary,
            ChangedBy = changedBy
        });
        employee.Salary = request.NewSalary;
        employee.UpdatedAt = DateTime.UtcNow;
        uow.Employees.ExpectRowVersion(employee, request.RowVersion);

        // One SaveChanges = one implicit transaction: the UPDATE and the INSERT succeed or fail together.
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var employee = await FindAsync(id, ct);
        if (await uow.Employees.ExistsAsync(e => e.ManagerId == id, ct))
            throw new ConflictException("This employee manages other employees. Reassign them first.");

        uow.Employees.Remove(employee); // AuditInterceptor turns this into UPDATE ... SET IsDeleted = 1
        await uow.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct)
    {
        if (!await uow.Employees.ExistsAsync(e => e.Id == id, ct)) throw NotFound(id);
        return await uow.Employees.GetSalaryHistoryAsync(id, ct);
    }

    private async Task<Employee> FindAsync(int id, CancellationToken ct) =>
        await uow.Employees.FindAsync(id, ct) ?? throw NotFound(id);

    private async Task ValidateReferencesAsync(int? employeeId, int departmentId, int? managerId, CancellationToken ct)
    {
        if (!await uow.Departments.ExistsAsync(d => d.Id == departmentId, ct))
            throw new BusinessRuleException($"Department {departmentId} does not exist.");
        if (managerId is null) return;
        if (managerId == employeeId)
            throw new BusinessRuleException("An employee cannot be their own manager.");
        if (!await uow.Employees.ExistsAsync(e => e.Id == managerId, ct))
            throw new BusinessRuleException($"Manager {managerId} does not exist.");
    }

    private static NotFoundException NotFound(int id) => new($"Employee {id} was not found.");
}
