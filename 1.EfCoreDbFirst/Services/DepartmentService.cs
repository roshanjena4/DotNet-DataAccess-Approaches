using EfCoreDbFirst.Api.Common;
using EfCoreDbFirst.Api.Data;
using EfCoreDbFirst.Api.Dtos;
using EfCoreDbFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreDbFirst.Api.Services;

public sealed class DepartmentService(AppDbContext db) : IDepartmentService
{
    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct) =>
        await db.Departments.AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto { Id = d.Id, Name = d.Name, Location = d.Location })
            .ToListAsync(ct);

    // A projection loads the department and its employees in ONE query: no Include needed and no N+1 problem.
    public async Task<DepartmentDetailDto> GetAsync(int id, CancellationToken ct) =>
        await db.Departments.AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new DepartmentDetailDto
            {
                Id = d.Id,
                Name = d.Name,
                Location = d.Location,
                Employees = d.Employees
                    .OrderByDescending(e => e.Salary).ThenBy(e => e.Id)
                    .Select(e => new DepartmentEmployeeDto
                    {
                        EmployeeId = e.Id,
                        FullName = e.FirstName + " " + e.LastName,
                        Salary = e.Salary
                    }).ToList()
            })
            .FirstOrDefaultAsync(ct)
        ?? throw NotFound(id);

    public async Task<DepartmentDto> CreateAsync(SaveDepartmentRequest request, CancellationToken ct)
    {
        var department = new Department { Name = request.Name.Trim(), Location = request.Location.Trim() };
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct); // duplicate name -> UNIQUE violation -> 409 in GlobalExceptionHandler
        return new DepartmentDto { Id = department.Id, Name = department.Name, Location = department.Location };
    }

    public async Task UpdateAsync(int id, SaveDepartmentRequest request, CancellationToken ct)
    {
        var department = await FindAsync(id, ct);
        department.Name = request.Name.Trim();
        department.Location = request.Location.Trim();
        await db.SaveChangesAsync(ct); // updates only the columns that really changed
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var department = await FindAsync(id, ct);

        // Soft-deleted employees still hold the foreign key, so the query filter must be ignored here.
        if (await db.Employees.IgnoreQueryFilters().AnyAsync(e => e.DepartmentId == id, ct))
            throw new ConflictException("This department has current or former employees and cannot be deleted.");

        db.Departments.Remove(department);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalaryRaiseResult> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct)
    {
        if (decimal.Round(percent, 2) != percent)
            throw new BusinessRuleException("Percent can have at most 2 decimal places.");
        if (!await db.Departments.AnyAsync(d => d.Id == id, ct)) throw NotFound(id);

        // ExecuteUpdate and ExecuteSql run immediately, outside SaveChanges, so they need an EXPLICIT transaction.
        // With EnableRetryOnFailure the whole transaction must run inside the execution strategy.
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // FormattableString: every {value} becomes a SQL parameter, so this is safe from SQL injection.
            // UPDLOCK + HOLDLOCK: nobody can change these salaries between the two statements.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.SalaryHistories (EmployeeId, OldSalary, NewSalary, ChangedBy)
                SELECT Id, Salary, Salary + ROUND(Salary * {percent} / 100, 2), {changedBy}
                FROM   dbo.Employees WITH (UPDLOCK, HOLDLOCK)
                WHERE  DepartmentId = {id} AND IsDeleted = 0
                """, ct);

            var updated = await db.Employees
                .Where(e => e.DepartmentId == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Salary, e => e.Salary + Math.Round(e.Salary * percent / 100, 2))
                    .SetProperty(e => e.UpdatedAt, DateTime.UtcNow), ct);

            await transaction.CommitAsync(ct); // leaving without a commit rolls back automatically
            return new SalaryRaiseResult(updated);
        });
    }

    private async Task<Department> FindAsync(int id, CancellationToken ct) =>
        await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw NotFound(id);

    private static NotFoundException NotFound(int id) => new($"Department {id} was not found.");
}
