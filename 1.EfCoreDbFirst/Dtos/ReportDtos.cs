using Microsoft.EntityFrameworkCore;

namespace EfCoreDbFirst.Api.Dtos;

public class RankedEmployeeDto
{
    public int EmployeeId { get; init; }
    public string FullName { get; init; } = "";
    public string DepartmentName { get; init; } = "";
    // SqlQuery<T> maps this type straight from a result set, so EF needs the decimal precision here.
    [Precision(18, 2)]
    public decimal Salary { get; init; }
    public int SalaryRank { get; init; }
}

public class DepartmentSummaryDto
{
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = "";
    public int EmployeeCount { get; init; }
    public decimal TotalSalary { get; init; }
    public decimal AverageSalary { get; init; }
    public decimal HighestSalary { get; init; }
}
