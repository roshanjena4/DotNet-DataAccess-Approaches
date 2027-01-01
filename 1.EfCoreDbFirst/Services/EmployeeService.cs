using EfCoreDbFirst.Api.Common;
using EfCoreDbFirst.Api.Data;
using EfCoreDbFirst.Api.Dtos;
using EfCoreDbFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreDbFirst.Api.Services;

// This project uses DbContext directly: DbSet is already a repository and DbContext is already a unit of work.
// Project 2 shows the explicit Repository + Unit of Work version for comparison.
public sealed class EmployeeService(AppDbContext db) : IEmployeeService
{
    public async Task<PagedResult<EmployeeDto>> SearchAsync(EmployeeQuery query, CancellationToken ct)
    {
        // Nothing runs yet: IQueryable only builds an expression tree (deferred execution).
        var filtered = db.Employees.AsNoTracking().ApplyFilters(query);

        var total = await filtered.CountAsync(ct);          // SQL statement 1
        var items = await filtered                          // SQL statement 2
            .ApplySort(query)
            .Skip((query.Page - 1) * query.PageSize)        // OFFSET
            .Take(query.PageSize)                           // FETCH NEXT
            .Select(EmployeeQueries.ToDto)
            .ToListAsync(ct);

        return new PagedResult<EmployeeDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<EmployeeDto> GetAsync(int id, CancellationToken ct) =>
        await db.Employees.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(EmployeeQueries.ToDto)
            .FirstOrDefaultAsync(ct)
        ?? throw NotFound(id);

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
        db.Employees.Add(employee);      // state: Added
        await db.SaveChangesAsync(ct);   // INSERT; the generated Id is copied back into the entity

        return await GetAsync(employee.Id, ct);
    }

    public async Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        var employee = await FindTrackedAsync(id, ct);
        await ValidateReferencesAsync(id, request.DepartmentId, request.ManagerId, ct);

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.Email = request.Email.Trim();
        employee.HireDate = request.HireDate!.Value;
        employee.DepartmentId = request.DepartmentId;
        employee.ManagerId = request.ManagerId;

        await SaveWithConcurrencyCheckAsync(employee, request.RowVersion, ct);
        return await GetAsync(id, ct);
    }

    public async Task<EmployeeDto> ChangeSalaryAsync(int id, ChangeSalaryRequest request, string changedBy, CancellationToken ct)
    {
        var employee = await FindTrackedAsync(id, ct);

        db.SalaryHistories.Add(new SalaryHistory
        {
            EmployeeId = id,
            OldSalary = employee.Salary,
            NewSalary = request.NewSalary,
            ChangedBy = changedBy
        });
        employee.Salary = request.NewSalary;

        // One SaveChanges = one implicit transaction: the UPDATE and the INSERT succeed or fail together.
        await SaveWithConcurrencyCheckAsync(employee, request.RowVersion, ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var employee = await FindTrackedAsync(id, ct);
        if (await db.Employees.AnyAsync(e => e.ManagerId == id, ct))
            throw new ConflictException("This employee manages other employees. Reassign them first.");

        employee.IsDeleted = true; // soft delete: the row and its salary history are kept
        await SaveWithConcurrencyCheckAsync(employee, employee.RowVersion, ct);
    }

    public async Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == id, ct)) throw NotFound(id);

        return await db.SalaryHistories.AsNoTracking()
            .Where(h => h.EmployeeId == id)
            .OrderByDescending(h => h.Id)
            .Select(h => new SalaryHistoryDto
            {
                OldSalary = h.OldSalary,
                NewSalary = h.NewSalary,
                ChangedBy = h.ChangedBy,
                ChangedAtUtc = h.ChangedAt
            })
            .ToListAsync(ct);
    }

    // Tracked on purpose: the change tracker needs the original values to build the UPDATE.
    private async Task<Employee> FindTrackedAsync(int id, CancellationToken ct) =>
        await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound(id);

    private async Task SaveWithConcurrencyCheckAsync(Employee employee, byte[] clientRowVersion, CancellationToken ct)
    {
        employee.UpdatedAt = DateTime.UtcNow;

        // Compare against the version the CLIENT saw, not the one we loaded a moment ago.
        // EF generates: UPDATE ... WHERE Id = @id AND RowVersion = @original
        db.Entry(employee).Property(e => e.RowVersion).OriginalValue = clientRowVersion;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException) // 0 rows were affected
        {
            throw new ConflictException("This employee was changed by someone else. Reload and try again.");
        }
    }

    private async Task ValidateReferencesAsync(int? employeeId, int departmentId, int? managerId, CancellationToken ct)
    {
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId, ct))
            throw new BusinessRuleException($"Department {departmentId} does not exist.");
        if (managerId is null) return;
        if (managerId == employeeId)
            throw new BusinessRuleException("An employee cannot be their own manager.");
        if (!await db.Employees.AnyAsync(e => e.Id == managerId, ct))
            throw new BusinessRuleException($"Manager {managerId} does not exist.");
    }

    private static NotFoundException NotFound(int id) => new($"Employee {id} was not found.");
}
