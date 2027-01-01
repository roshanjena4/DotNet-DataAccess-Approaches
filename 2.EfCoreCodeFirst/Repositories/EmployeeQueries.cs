using System.Linq.Expressions;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;

namespace EfCoreCodeFirst.Api.Repositories;

/// <summary>Reusable query pieces. They work on IQueryable, so everything still runs inside SQL Server.</summary>
public static class EmployeeQueries
{
    // An Expression (not a plain Func) so that EF Core can translate it: only these columns are selected.
    public static readonly Expression<Func<Employee, EmployeeDto>> ToDto = e => new EmployeeDto
    {
        Id = e.Id,
        FirstName = e.FirstName,
        LastName = e.LastName,
        Email = e.Email,
        Salary = e.Salary,
        HireDate = e.HireDate,
        DepartmentId = e.DepartmentId,
        DepartmentName = e.Department.Name,
        ManagerId = e.ManagerId,
        ManagerName = e.Manager == null ? null : e.Manager.FirstName + " " + e.Manager.LastName,
        RowVersion = e.RowVersion
    };

    public static IQueryable<Employee> ApplyFilters(this IQueryable<Employee> source, EmployeeQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            source = source.Where(e => e.FirstName.Contains(term) || e.LastName.Contains(term) || e.Email.Contains(term));
        }
        if (query.DepartmentId is { } departmentId) source = source.Where(e => e.DepartmentId == departmentId);
        if (query.MinSalary is { } min) source = source.Where(e => e.Salary >= min);
        if (query.MaxSalary is { } max) source = source.Where(e => e.Salary <= max);
        return source;
    }

    // ThenBy(Id) is a tie-breaker: without a unique sort key, rows can repeat or vanish between pages.
    public static IQueryable<Employee> ApplySort(this IQueryable<Employee> source, EmployeeQuery query) =>
        (query.SortBy?.ToLowerInvariant(), query.SortDescending) switch
        {
            ("name", false) => source.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id),
            ("name", true) => source.OrderByDescending(e => e.FirstName).ThenByDescending(e => e.LastName).ThenBy(e => e.Id),
            ("salary", false) => source.OrderBy(e => e.Salary).ThenBy(e => e.Id),
            ("salary", true) => source.OrderByDescending(e => e.Salary).ThenBy(e => e.Id),
            ("hiredate", false) => source.OrderBy(e => e.HireDate).ThenBy(e => e.Id),
            ("hiredate", true) => source.OrderByDescending(e => e.HireDate).ThenBy(e => e.Id),
            (_, true) => source.OrderByDescending(e => e.Id),
            _ => source.OrderBy(e => e.Id)
        };
}
