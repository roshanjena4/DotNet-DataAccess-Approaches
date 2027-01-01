using EfCoreCodeFirst.Api.Entities;

namespace EfCoreCodeFirst.Api.Data;

/// <summary>
/// Used by HasData, so it becomes part of the migration. Values must be constant:
/// DateTime.Now or Guid.NewGuid() would make EF Core think that the model changes on every build.
/// </summary>
public static class SeedData
{
    private static readonly DateTime Created = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static readonly Department[] Departments =
    [
        new() { Id = 1, Name = "Engineering", Location = "Ahmedabad" },
        new() { Id = 2, Name = "Human Resources", Location = "Mumbai" },
        new() { Id = 3, Name = "Finance", Location = "Delhi" },
        new() { Id = 4, Name = "Sales", Location = "Bengaluru" },
        new() { Id = 5, Name = "Research", Location = "Pune" } // no employees
    ];

    // Ties and a hierarchy on purpose, so that the report queries have interesting results.
    public static readonly Employee[] Employees =
    [
        Create(1, "Asha", "Mehta", 250000, new(2015, 4, 1), 1, null),
        Create(2, "Vikram", "Rao", 180000, new(2016, 6, 15), 1, 1),
        Create(3, "Neha", "Sharma", 180000, new(2017, 1, 10), 3, 1),
        Create(4, "Karan", "Patel", 120000, new(2019, 3, 20), 1, 2),
        Create(5, "Priya", "Nair", 190000, new(2018, 7, 1), 1, 2),
        Create(6, "Rohit", "Gupta", 90000, new(2021, 9, 5), 1, 2),
        Create(7, "Sneha", "Iyer", 95000, new(2018, 11, 12), 2, 1),
        Create(8, "Arjun", "Singh", 60000, new(2022, 2, 28), 2, 7),
        Create(9, "Meera", "Joshi", 110000, new(2020, 5, 18), 3, 3),
        Create(10, "Dev", "Kapoor", 130000, new(2017, 8, 23), 4, 1),
        Create(11, "Isha", "Verma", 75000, new(2022, 10, 10), 4, 10),
        Create(12, "Manish", "Kumar", 75000, new(2023, 1, 16), 4, 10)
    ];

    private static Employee Create(int id, string first, string last, decimal salary, DateOnly hired, int departmentId, int? managerId) => new()
    {
        Id = id, FirstName = first, LastName = last,
        Email = $"{first}.{last}@example.com".ToLowerInvariant(),
        Salary = salary, HireDate = hired, DepartmentId = departmentId, ManagerId = managerId, CreatedAt = Created
    };
}
