using EfCoreCodeFirst.Api.Data;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Repositories;

public interface IEmployeeRepository : IRepository<Employee>
{
    Task<(IReadOnlyList<EmployeeDto> Items, int Total)> SearchAsync(EmployeeQuery query, CancellationToken ct);
    Task<EmployeeDto?> GetDtoAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct);
    void AddSalaryHistory(SalaryHistory history);

    /// <summary>Makes the next save succeed only if the row still has the version that the client saw.</summary>
    void ExpectRowVersion(Employee employee, byte[] rowVersion);
}

public sealed class EmployeeRepository(AppDbContext db) : Repository<Employee>(db), IEmployeeRepository
{
    public async Task<(IReadOnlyList<EmployeeDto> Items, int Total)> SearchAsync(EmployeeQuery query, CancellationToken ct)
    {
        // Nothing runs yet: IQueryable only builds an expression tree (deferred execution).
        var filtered = Db.Employees.AsNoTracking().ApplyFilters(query);

        var total = await filtered.CountAsync(ct);
        var items = await filtered
            .ApplySort(query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(EmployeeQueries.ToDto)
            .ToListAsync(ct);
        return (items, total);
    }

    public Task<EmployeeDto?> GetDtoAsync(int id, CancellationToken ct) =>
        Db.Employees.AsNoTracking().Where(e => e.Id == id).Select(EmployeeQueries.ToDto).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<SalaryHistoryDto>> GetSalaryHistoryAsync(int id, CancellationToken ct) =>
        await Db.SalaryHistories.AsNoTracking()
            .Where(h => h.EmployeeId == id)
            .OrderByDescending(h => h.Id)
            .Select(h => new SalaryHistoryDto
            {
                OldSalary = h.OldSalary,
                NewSalary = h.NewSalary,
                ChangedBy = h.ChangedBy,
                ChangedAtUtc = h.ChangedAt
            })
            .ToListAsync(ct);

    public void AddSalaryHistory(SalaryHistory history) => Db.SalaryHistories.Add(history);

    // EF generates: UPDATE ... WHERE Id = @id AND RowVersion = @original
    public void ExpectRowVersion(Employee employee, byte[] rowVersion) =>
        Db.Entry(employee).Property(e => e.RowVersion).OriginalValue = rowVersion;
}
