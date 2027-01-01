using Dapper;
using DapperCrud.Api.Data;
using DapperCrud.Api.Dtos;

namespace DapperCrud.Api.Repositories;

public interface IDepartmentRepository
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct);
    Task<DepartmentDetailDto?> GetWithEmployeesAsync(int id, CancellationToken ct);
    Task<bool> ExistsAsync(int id, CancellationToken ct);
    Task<bool> HasEmployeesAsync(int id, CancellationToken ct);
    Task<int> CreateAsync(string name, string location, CancellationToken ct);
    Task<bool> UpdateAsync(int id, string name, string location, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
    Task<int> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct);
    Task<IReadOnlyList<DepartmentSummaryDto>> GetSummaryAsync(CancellationToken ct);
}

public sealed class DepartmentRepository(IDbConnectionFactory factory) : IDepartmentRepository
{
    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return (await connection.QueryAsync<DepartmentDto>(new CommandDefinition(
            "SELECT Id, Name, Location FROM dbo.Departments ORDER BY Name", cancellationToken: ct))).AsList();
    }

    /// <summary>MULTI-MAPPING: one joined row is split into two objects, then grouped into one parent.</summary>
    public async Task<DepartmentDetailDto?> GetWithEmployeesAsync(int id, CancellationToken ct)
    {
        const string sql = """
            SELECT  d.Id, d.Name, d.Location,
                    e.Id AS EmployeeId, e.FirstName + N' ' + e.LastName AS FullName, e.Salary
            FROM    dbo.Departments d
            LEFT JOIN dbo.Employees e ON e.DepartmentId = d.Id AND e.IsDeleted = 0
            WHERE   d.Id = @id
            ORDER BY e.Salary DESC, e.Id;
            """;

        DepartmentDetailDto? result = null;
        await using var connection = await factory.OpenAsync(ct);
        await connection.QueryAsync<DepartmentDetailDto, DepartmentEmployeeDto?, DepartmentDetailDto>(
            new CommandDefinition(sql, new { id }, cancellationToken: ct),
            (department, employee) =>
            {
                result ??= department;                               // the parent repeats on every row: keep the first
                if (employee is not null) result.Employees.Add(employee); // NULL when the department is empty
                return result;
            },
            splitOn: "EmployeeId"); // columns from here onwards belong to the second object
        return result;
    }

    public Task<bool> ExistsAsync(int id, CancellationToken ct) =>
        CheckAsync("SELECT 1 FROM dbo.Departments WHERE Id = @id", id, ct);

    // Includes soft-deleted employees, because their rows still hold the foreign key.
    public Task<bool> HasEmployeesAsync(int id, CancellationToken ct) =>
        CheckAsync("SELECT 1 FROM dbo.Employees WHERE DepartmentId = @id", id, ct);

    public async Task<int> CreateAsync(string name, string location, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO dbo.Departments (Name, Location) OUTPUT INSERTED.Id VALUES (@name, @location)",
            new { name, location }, cancellationToken: ct));
    }

    public async Task<bool> UpdateAsync(int id, string name, string location, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.Departments SET Name = @name, Location = @location WHERE Id = @id",
            new { id, name, location }, cancellationToken: ct)) == 1;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.Departments WHERE Id = @id", new { id }, cancellationToken: ct)) == 1;
    }

    public async Task<int> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // UPDLOCK + HOLDLOCK: nobody can change these salaries between the two statements.
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.SalaryHistories (EmployeeId, OldSalary, NewSalary, ChangedBy)
            SELECT Id, Salary, Salary + ROUND(Salary * @percent / 100, 2), @changedBy
            FROM   dbo.Employees WITH (UPDLOCK, HOLDLOCK)
            WHERE  DepartmentId = @id AND IsDeleted = 0;
            """, new { id, percent, changedBy }, transaction, cancellationToken: ct));

        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.Employees
            SET    Salary = Salary + ROUND(Salary * @percent / 100, 2), UpdatedAt = SYSUTCDATETIME()
            WHERE  DepartmentId = @id AND IsDeleted = 0;
            """, new { id, percent }, transaction, cancellationToken: ct));

        await transaction.CommitAsync(ct);
        return updated;
    }

    public async Task<IReadOnlyList<DepartmentSummaryDto>> GetSummaryAsync(CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return (await connection.QueryAsync<DepartmentSummaryDto>(new CommandDefinition("""
            SELECT DepartmentId, DepartmentName, EmployeeCount, TotalSalary, AverageSalary, HighestSalary
            FROM   dbo.vw_DepartmentSummary ORDER BY DepartmentName
            """, cancellationToken: ct))).AsList();
    }

    private async Task<bool> CheckAsync(string query, int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            $"SELECT CASE WHEN EXISTS ({query}) THEN 1 ELSE 0 END", new { id }, cancellationToken: ct));
    }
}
