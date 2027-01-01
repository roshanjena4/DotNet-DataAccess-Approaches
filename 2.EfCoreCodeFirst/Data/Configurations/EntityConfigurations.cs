using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EfCoreCodeFirst.Api.Data.Configurations;

// Fluent API keeps database details out of the entities. Priority: Fluent API > Data Annotations > conventions.

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.Property(d => d.Name).HasMaxLength(100);
        builder.Property(d => d.Location).HasMaxLength(100);
        builder.HasIndex(d => d.Name).IsUnique();
        builder.HasData(SeedData.Departments);
    }
}

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_Employees_Salary", "[Salary] > 0"));

        builder.Property(e => e.FirstName).HasMaxLength(50);
        builder.Property(e => e.LastName).HasMaxLength(50);
        builder.Property(e => e.Email).HasMaxLength(256);
        builder.Property(e => e.RowVersion).IsRowVersion();

        // Filtered unique index: a soft-deleted employee's email can be used again.
        builder.HasIndex(e => e.Email).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(e => new { e.DepartmentId, e.Salary }).IsDescending(false, true);

        // Restrict: deleting a department must never silently delete its employees.
        builder.HasOne(e => e.Department).WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId).OnDelete(DeleteBehavior.Restrict);

        // SQL Server does not allow a cascade on a self-referencing foreign key.
        builder.HasOne(e => e.Manager).WithMany(e => e.DirectReports)
            .HasForeignKey(e => e.ManagerId).OnDelete(DeleteBehavior.Restrict);

        // Global query filter: "WHERE IsDeleted = 0" on every LINQ query.
        builder.HasQueryFilter(e => !e.IsDeleted);

        builder.HasData(SeedData.Employees);
    }
}

public class SalaryHistoryConfiguration : IEntityTypeConfiguration<SalaryHistory>
{
    public void Configure(EntityTypeBuilder<SalaryHistory> builder)
    {
        builder.Property(h => h.ChangedBy).HasMaxLength(256);
        builder.Property(h => h.ChangedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasOne(h => h.Employee).WithMany(e => e.SalaryHistories)
            .HasForeignKey(h => h.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(h => !h.Employee.IsDeleted);
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_Users_Role", "[Role] IN (N'Admin', N'User')"));
        builder.Property(u => u.Email).HasMaxLength(256);
        builder.Property(u => u.PasswordHash).HasMaxLength(500);
        builder.Property(u => u.Role).HasMaxLength(20);
        builder.HasIndex(u => u.Email).IsUnique();
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength(); // CHAR(64)
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasOne(t => t.User).WithMany(u => u.RefreshTokens)
            .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
