using EfCoreDbFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreDbFirst.Api.Data;

// AppDbContext.cs is GENERATED and is overwritten by every scaffold.
// Our own configuration lives in this partial class, so re-scaffolding never destroys it.
public partial class AppDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // Global query filter: "WHERE IsDeleted = 0" is added to every LINQ query automatically.
        modelBuilder.Entity<Employee>().HasQueryFilter(e => !e.IsDeleted);
        modelBuilder.Entity<SalaryHistory>().HasQueryFilter(h => !h.Employee.IsDeleted);
    }
}
