using System.ComponentModel.DataAnnotations;

namespace EfCoreCodeFirst.Api.Dtos;

// DTOs are the API contract. Entities are never returned directly: that would leak columns
// (IsDeleted, PasswordHash...), cause JSON cycles and allow over-posting.

public class EmployeeDto
{
    public int Id { get; init; }
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public string Email { get; init; } = "";
    public decimal Salary { get; init; }
    public DateOnly HireDate { get; init; }
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = "";
    public int? ManagerId { get; init; }
    public string? ManagerName { get; init; }

    /// <summary>Base64 in JSON. Send it back on update so that we can detect lost updates.</summary>
    public byte[] RowVersion { get; init; } = [];
}

public class CreateEmployeeRequest
{
    [Required, StringLength(50)]
    public string FirstName { get; init; } = "";

    [Required, StringLength(50)]
    public string LastName { get; init; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Range(1, 999_999_999)]
    public decimal Salary { get; init; }

    // Nullable + [Required]: otherwise a missing date would silently become 0001-01-01.
    [Required]
    public DateOnly? HireDate { get; init; }

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; init; }

    public int? ManagerId { get; init; }
}

/// <summary>No Salary here on purpose: salary changes go through PATCH .../salary, which writes history.</summary>
public class UpdateEmployeeRequest
{
    [Required, StringLength(50)]
    public string FirstName { get; init; } = "";

    [Required, StringLength(50)]
    public string LastName { get; init; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Required]
    public DateOnly? HireDate { get; init; }

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; init; }

    public int? ManagerId { get; init; }

    [Required, Length(8, 8)]
    public byte[] RowVersion { get; init; } = [];
}

public class ChangeSalaryRequest
{
    [Range(1, 999_999_999)]
    public decimal NewSalary { get; init; }

    [Required, Length(8, 8)]
    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Query string of GET /api/employees.</summary>
public class EmployeeQuery
{
    [StringLength(100)]
    public string? Search { get; init; }
    public int? DepartmentId { get; init; }
    public decimal? MinSalary { get; init; }
    public decimal? MaxSalary { get; init; }

    /// <summary>name | salary | hireDate | id (default)</summary>
    public string? SortBy { get; init; }
    public bool SortDescending { get; init; }

    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    // The upper limit protects the server from ?pageSize=100000000
    [Range(1, 100)]
    public int PageSize { get; init; } = 10;
}

public class SalaryHistoryDto
{
    public decimal OldSalary { get; init; }
    public decimal NewSalary { get; init; }
    public string ChangedBy { get; init; } = "";
    // SQL Server returns DateTimeKind.Unspecified. Marking it as UTC adds the "Z" in JSON.
    public DateTime ChangedAtUtc { get; init => field = DateTime.SpecifyKind(value, DateTimeKind.Utc); }
}
