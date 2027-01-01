using System.ComponentModel.DataAnnotations;

namespace EfCoreCodeFirst.Api.Dtos;

public class DepartmentDto
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Location { get; init; } = "";
}

/// <summary>One-to-many example: a department with its employees.</summary>
public class DepartmentDetailDto : DepartmentDto
{
    public List<DepartmentEmployeeDto> Employees { get; init; } = [];
}

public class DepartmentEmployeeDto
{
    public int EmployeeId { get; init; }
    public string FullName { get; init; } = "";
    public decimal Salary { get; init; }
}

/// <summary>Used for both create and update.</summary>
public class SaveDepartmentRequest
{
    [Required, StringLength(100)]
    public string Name { get; init; } = "";

    [Required, StringLength(100)]
    public string Location { get; init; } = "";
}

public class SalaryRaiseRequest
{
    [Range(0.01, 100)]
    public decimal Percent { get; init; }
}

public record SalaryRaiseResult(int EmployeesUpdated);
