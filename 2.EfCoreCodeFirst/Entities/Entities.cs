namespace EfCoreCodeFirst.Api.Entities;

// CODE FIRST - step 1: the C# classes are written first; the database is generated from them.
// "= null!" on navigations means: EF Core fills this, so do not warn about null.

public class Department : IEntity
{
    public int Id { get; set; }              // convention: "Id" becomes the primary key + IDENTITY
    public string Name { get; set; } = "";   // non-nullable reference type becomes NOT NULL
    public string Location { get; set; } = "";

    public ICollection<Employee> Employees { get; set; } = [];
}

public class Employee : IEntity, IAuditable, ISoftDelete
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public decimal Salary { get; set; }
    public DateOnly HireDate { get; set; }

    public int DepartmentId { get; set; }                 // foreign key
    public Department Department { get; set; } = null!;   // reference navigation (many-to-one)

    public int? ManagerId { get; set; }                   // nullable FK: the top manager has none
    public Employee? Manager { get; set; }                // self-reference
    public ICollection<Employee> DirectReports { get; set; } = [];

    public ICollection<SalaryHistory> SalaryHistories { get; set; } = [];

    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];          // optimistic concurrency token
}

public class SalaryHistory
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public decimal OldSalary { get; set; }
    public decimal NewSalary { get; set; }
    public string ChangedBy { get; set; } = "";
    public DateTime ChangedAt { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}

public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
