using EfCoreDbFirst.Api.Data;
using EfCoreDbFirst.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EfCoreDbFirst.Api.Services;

/// <summary>Three ways to read from an existing database: stored procedure, LINQ and view.</summary>
public sealed class ReportService(AppDbContext db) : IReportService
{
    // 1. STORED PROCEDURE. {n} becomes a parameter. EXEC cannot be composed, so no Where/OrderBy after it.
    public async Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct) =>
        await db.Database
            .SqlQuery<RankedEmployeeDto>($"EXEC dbo.usp_GetNthHighestSalary @N = {n}")
            .ToListAsync(ct);

    // 2. LINQ. Rank = (number of DISTINCT higher salaries in the same department) + 1, which equals DENSE_RANK.
    public async Task<IReadOnlyList<RankedEmployeeDto>> GetTopEarnersPerDepartmentAsync(int top, CancellationToken ct) =>
        await db.Employees.AsNoTracking()
            .Select(e => new RankedEmployeeDto
            {
                EmployeeId = e.Id,
                FullName = e.FirstName + " " + e.LastName,
                DepartmentName = e.Department.Name,
                Salary = e.Salary,
                SalaryRank = 1 + db.Employees
                    .Where(x => x.DepartmentId == e.DepartmentId && x.Salary > e.Salary)
                    .Select(x => x.Salary).Distinct().Count()
            })
            .Where(r => r.SalaryRank <= top)
            .OrderBy(r => r.DepartmentName).ThenBy(r => r.SalaryRank).ThenBy(r => r.EmployeeId)
            .ToListAsync(ct);

    // 3. VIEW, scaffolded as a keyless (read-only) entity. View columns are generated as nullable, hence "?? 0".
    public async Task<IReadOnlyList<DepartmentSummaryDto>> GetDepartmentSummaryAsync(CancellationToken ct) =>
        await db.VwDepartmentSummaries
            .OrderBy(v => v.DepartmentName)
            .Select(v => new DepartmentSummaryDto
            {
                DepartmentId = v.DepartmentId,
                DepartmentName = v.DepartmentName,
                EmployeeCount = v.EmployeeCount ?? 0,
                TotalSalary = v.TotalSalary ?? 0,
                AverageSalary = v.AverageSalary ?? 0,
                HighestSalary = v.HighestSalary ?? 0
            })
            .ToListAsync(ct);
}
