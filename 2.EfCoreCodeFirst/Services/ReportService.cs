using EfCoreCodeFirst.Api.Data;
using EfCoreCodeFirst.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Services;

/// <summary>
/// Read-only reports in pure LINQ. They query DbContext directly: pushing every report through
/// a repository adds code without adding value (a small step towards CQRS).
/// </summary>
public sealed class ReportService(AppDbContext db) : IReportService
{
    public async Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct)
    {
        // Distinct salaries, highest first, skip n-1, take one. The cast to decimal? makes "not found" null instead of 0.
        var salary = await db.Employees
            .Select(e => (decimal?)e.Salary)
            .Distinct()
            .OrderByDescending(s => s)
            .Skip(n - 1)
            .FirstOrDefaultAsync(ct);
        if (salary is null) return [];

        return await db.Employees.AsNoTracking()
            .Where(e => e.Salary == salary)
            .OrderBy(e => e.Id)
            .Select(e => new RankedEmployeeDto
            {
                EmployeeId = e.Id,
                FullName = e.FirstName + " " + e.LastName,
                DepartmentName = e.Department.Name,
                Salary = e.Salary,
                SalaryRank = n
            })
            .ToListAsync(ct);
    }

    // Rank = (number of DISTINCT higher salaries in the same department) + 1, which equals DENSE_RANK.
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

    // Starting from Departments keeps the empty ones. Nullable casts: AVG and MAX of no rows are NULL in SQL.
    public async Task<IReadOnlyList<DepartmentSummaryDto>> GetDepartmentSummaryAsync(CancellationToken ct) =>
        await db.Departments.AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentSummaryDto
            {
                DepartmentId = d.Id,
                DepartmentName = d.Name,
                EmployeeCount = d.Employees.Count(),
                TotalSalary = d.Employees.Sum(e => e.Salary),
                AverageSalary = Math.Round(d.Employees.Average(e => (decimal?)e.Salary) ?? 0, 2),
                HighestSalary = d.Employees.Max(e => (decimal?)e.Salary) ?? 0
            })
            .ToListAsync(ct);
}
