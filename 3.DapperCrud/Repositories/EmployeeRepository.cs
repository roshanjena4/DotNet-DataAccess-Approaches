using System.Data;
using Dapper;
using DapperCrud.Api.Data;
using DapperCrud.Api.Dtos;
using DapperCrud.Api.Entities;

namespace DapperCrud.Api.Repositories;

public interface IEmployeeRepository
{
    Task<(IReadOnlyList<EmployeeDto> Items, int Total)> SearchAsync(EmployeeQuery query, CancellationToken ct);
    Task<EmployeeDto?> GetAsync(int id, CancellationToken ct);
    Task<bool> ExistsAsync(int id, CancellationToken ct);
    Task<bool> HasReportsAsync(int managerId, CancellationToken ct);
    Task<int> CreateAsync(Employee employee, CancellationToken ct);
    Task<bool> UpdateAsync(Employee employee, byte[] rowVersion, CancellationToken ct);
    Task<bool> ChangeSalaryAsync(int id, decimal newSalary, byte[] rowVersion, string changedBy, CancellationToken ct);
    Task<bool> SoftDeleteAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct);
    Task<IReadOnlyList<RankedEmployeeDto>> GetTopEarnersPerDepartmentAsync(int top, CancellationToken ct);
}

public sealed class EmployeeRepository(IDbConnectionFactory factory) : IEmployeeRepository
{
    private const string SelectDto = """
        SELECT  e.Id, e.FirstName, e.LastName, e.Email, e.Salary, e.HireDate,
                e.DepartmentId, d.Name AS DepartmentName,
                e.ManagerId, m.FirstName + N' ' + m.LastName AS ManagerName,
                e.RowVersion
        FROM    dbo.Employees e
        JOIN    dbo.Departments d ON d.Id = e.DepartmentId
        LEFT JOIN dbo.Employees m ON m.Id = e.ManagerId AND m.IsDeleted = 0
        """;

    public async Task<(IReadOnlyList<EmployeeDto> Items, int Total)> SearchAsync(EmployeeQuery query, CancellationToken ct)
    {
        // Dynamic SQL done safely: only fixed text is concatenated, every VALUE is a parameter.
        var where = "WHERE e.IsDeleted = 0";
        var parameters = new DynamicParameters();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (e.FirstName LIKE @search OR e.LastName LIKE @search OR e.Email LIKE @search)";
            parameters.Add("search", $"%{EscapeLike(query.Search.Trim())}%");
        }
        if (query.DepartmentId is not null)
        {
            where += " AND e.DepartmentId = @departmentId";
            parameters.Add("departmentId", query.DepartmentId);
        }
        if (query.MinSalary is not null)
        {
            where += " AND e.Salary >= @minSalary";
            parameters.Add("minSalary", query.MinSalary);
        }
        if (query.MaxSalary is not null)
        {
            where += " AND e.Salary <= @maxSalary";
            parameters.Add("maxSalary", query.MaxSalary);
        }

        // A column name cannot be a parameter, so user input is mapped through a whitelist.
        var direction = query.SortDescending ? "DESC" : "ASC";
        var orderBy = query.SortBy?.ToLowerInvariant() switch
        {
            "name" => $"e.FirstName {direction}, e.LastName {direction}, e.Id",
            "salary" => $"e.Salary {direction}, e.Id",
            "hiredate" => $"e.HireDate {direction}, e.Id",
            _ => $"e.Id {direction}"
        };
        parameters.Add("skip", (query.Page - 1) * query.PageSize);
        parameters.Add("take", query.PageSize);

        // QueryMultiple: two result sets in a single round trip.
        var sql = $"""
            SELECT COUNT(*) FROM dbo.Employees e {where};

            {SelectDto}
            {where}
            ORDER BY {orderBy}
            OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;
            """;

        await using var connection = await factory.OpenAsync(ct);
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));
        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<EmployeeDto>()).AsList();
        return (items, total);
    }

    public async Task<EmployeeDto?> GetAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<EmployeeDto>(new CommandDefinition(
            $"{SelectDto} WHERE e.Id = @id AND e.IsDeleted = 0", new { id }, cancellationToken: ct));
    }

    public Task<bool> ExistsAsync(int id, CancellationToken ct) =>
        CheckAsync("SELECT 1 FROM dbo.Employees WHERE Id = @id AND IsDeleted = 0", id, ct);

    public Task<bool> HasReportsAsync(int managerId, CancellationToken ct) =>
        CheckAsync("SELECT 1 FROM dbo.Employees WHERE ManagerId = @id AND IsDeleted = 0", managerId, ct);

    public async Task<int> CreateAsync(Employee employee, CancellationToken ct)
    {
        // OUTPUT INSERTED.Id returns the new identity from the same statement.
        const string sql = """
            INSERT INTO dbo.Employees (FirstName, LastName, Email, Salary, HireDate, DepartmentId, ManagerId)
            OUTPUT INSERTED.Id
            VALUES (@FirstName, @LastName, @Email, @Salary, @HireDate, @DepartmentId, @ManagerId);
            """;
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, employee, cancellationToken: ct));
    }

    public async Task<bool> UpdateAsync(Employee employee, byte[] rowVersion, CancellationToken ct)
    {
        // Optimistic concurrency by hand: if the row version changed meanwhile, 0 rows are affected.
        const string sql = """
            UPDATE dbo.Employees
            SET    FirstName = @FirstName, LastName = @LastName, Email = @Email, HireDate = @HireDate,
                   DepartmentId = @DepartmentId, ManagerId = @ManagerId, UpdatedAt = SYSUTCDATETIME()
            WHERE  Id = @Id AND IsDeleted = 0 AND RowVersion = @rowVersion;
            """;
        var parameters = new DynamicParameters(employee);
        parameters.Add("rowVersion", rowVersion, DbType.Binary, size: 8);

        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: ct)) == 1;
    }

    public async Task<bool> ChangeSalaryAsync(int id, decimal newSalary, byte[] rowVersion, string changedBy, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // OUTPUT deleted.Salary returns the OLD value; NULL means that no row matched.
        var oldSalary = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            UPDATE dbo.Employees
            SET    Salary = @newSalary, UpdatedAt = SYSUTCDATETIME()
            OUTPUT deleted.Salary
            WHERE  Id = @id AND IsDeleted = 0 AND RowVersion = @rowVersion;
            """, new { id, newSalary, rowVersion }, transaction, cancellationToken: ct));
        if (oldSalary is null) return false; // disposing an uncommitted transaction rolls it back

        // Every command must receive the transaction, otherwise SqlClient throws.
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.SalaryHistories (EmployeeId, OldSalary, NewSalary, ChangedBy)
            VALUES (@id, @oldSalary, @newSalary, @changedBy);
            """, new { id, oldSalary, newSalary, changedBy }, transaction, cancellationToken: ct));

        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.Employees SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id AND IsDeleted = 0",
            new { id }, cancellationToken: ct)) == 1;
    }

    public async Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return (await connection.QueryAsync<SalaryHistoryDto>(new CommandDefinition("""
            SELECT OldSalary, NewSalary, ChangedBy, ChangedAt AS ChangedAtUtc
            FROM   dbo.SalaryHistories WHERE EmployeeId = @id ORDER BY Id DESC
            """, new { id }, cancellationToken: ct))).AsList();
    }

    // Calling a stored procedure: the name as text, and CommandType.StoredProcedure.
    public async Task<IReadOnlyList<RankedEmployeeDto>> GetNthHighestSalaryAsync(int n, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return (await connection.QueryAsync<RankedEmployeeDto>(new CommandDefinition(
            "dbo.usp_GetNthHighestSalary", new { N = n },
            commandType: CommandType.StoredProcedure, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<RankedEmployeeDto>> GetTopEarnersPerDepartmentAsync(int top, CancellationToken ct)
    {
        const string sql = """
            WITH Ranked AS
            (
                SELECT  e.Id AS EmployeeId, e.FirstName + N' ' + e.LastName AS FullName,
                        d.Name AS DepartmentName, e.Salary,
                        CAST(DENSE_RANK() OVER (PARTITION BY e.DepartmentId ORDER BY e.Salary DESC) AS INT) AS SalaryRank
                FROM    dbo.Employees e
                JOIN    dbo.Departments d ON d.Id = e.DepartmentId
                WHERE   e.IsDeleted = 0
            )
            SELECT EmployeeId, FullName, DepartmentName, Salary, SalaryRank
            FROM   Ranked
            WHERE  SalaryRank <= @top
            ORDER BY DepartmentName, SalaryRank, EmployeeId;
            """;
        await using var connection = await factory.OpenAsync(ct);
        return (await connection.QueryAsync<RankedEmployeeDto>(new CommandDefinition(sql, new { top }, cancellationToken: ct))).AsList();
    }

    private async Task<bool> CheckAsync(string query, int id, CancellationToken ct)
    {
        await using var connection = await factory.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            $"SELECT CASE WHEN EXISTS ({query}) THEN 1 ELSE 0 END", new { id }, cancellationToken: ct));
    }

    // % _ and [ are wildcards in LIKE. EF Core escapes them for you; with Dapper it is your job.
    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
