using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Data;

/// <summary>CODE FIRST - step 2: the DbContext describes the model. One instance = one unit of work = one request.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<SalaryHistory> SalaryHistories => Set<SalaryHistory>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        // Finds every IEntityTypeConfiguration class in this project.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Model-wide defaults. Without precision, EF warns and large or very precise values can be cut off.
        builder.Properties<decimal>().HavePrecision(18, 2);
        builder.Properties<DateTime>().HavePrecision(3);
    }
}
