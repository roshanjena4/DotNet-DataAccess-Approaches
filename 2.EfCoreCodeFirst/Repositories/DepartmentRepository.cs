using EfCoreCodeFirst.Api.Data;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Repositories;

public interface IDepartmentRepository : IRepository<Department>
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct);
    Task<DepartmentDetailDto?> GetWithEmployeesAsync(int id, CancellationToken ct);
    Task<bool> HasEmployeesAsync(int id, CancellationToken ct);

    /// <summary>Runs two statements immediately. Call it inside IUnitOfWork.ExecuteInTransactionAsync.</summary>
    Task<int> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct);
}

public sealed class DepartmentRepository(AppDbContext db) : Repository<Department>(db), IDepartmentRepository
{
    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct) =>
        await Db.Departments.AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto { Id = d.Id, Name = d.Name, Location = d.Location })
            .ToListAsync(ct);

    // A projection loads the department and its employees in ONE query: no Include needed and no N+1 problem.
    public Task<DepartmentDetailDto?> GetWithEmployeesAsync(int id, CancellationToken ct) =>
        Db.Departments.AsNoTracking()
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
            .FirstOrDefaultAsync(ct);

    // Soft-deleted employees still hold the foreign key, so the query filter must be ignored here.
    public Task<bool> HasEmployeesAsync(int id, CancellationToken ct) =>
        Db.Employees.IgnoreQueryFilters().AnyAsync(e => e.DepartmentId == id, ct);

    public async Task<int> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct)
    {
        // FormattableString: every {value} becomes a SQL parameter, so this is safe from SQL injection.
        // UPDLOCK + HOLDLOCK: nobody can change these salaries between the two statements.
        await Db.Database.ExecuteSqlAsync($"""
            INSERT INTO dbo.SalaryHistories (EmployeeId, OldSalary, NewSalary, ChangedBy)
            SELECT Id, Salary, Salary + ROUND(Salary * {percent} / 100, 2), {changedBy}
            FROM   dbo.Employees WITH (UPDLOCK, HOLDLOCK)
            WHERE  DepartmentId = {id} AND IsDeleted = 0
            """, ct);

        // ExecuteUpdate skips the change tracker and AuditInterceptor, so UpdatedAt is set here by hand.
        return await Db.Employees
            .Where(e => e.DepartmentId == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Salary, e => e.Salary + Math.Round(e.Salary * percent / 100, 2))
                .SetProperty(e => e.UpdatedAt, DateTime.UtcNow), ct);
    }
}
