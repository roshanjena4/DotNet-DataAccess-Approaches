namespace EfCoreCodeFirst.Api.Dtos;

public class RankedEmployeeDto
{
    public int EmployeeId { get; init; }
    public string FullName { get; init; } = "";
    public string DepartmentName { get; init; } = "";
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
