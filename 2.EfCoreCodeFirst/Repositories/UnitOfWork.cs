using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Repositories;

/// <summary>Groups repositories that share one DbContext, so that one save commits all of their changes.</summary>
public interface IUnitOfWork
{
    IEmployeeRepository Employees { get; }
    IDepartmentRepository Departments { get; }
    Task SaveChangesAsync(CancellationToken ct);
    Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct);
}

public sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public IEmployeeRepository Employees { get; } = new EmployeeRepository(db);
    public IDepartmentRepository Departments { get; } = new DepartmentRepository(db);

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException) // 0 rows were affected
        {
            throw new ConflictException("This record was changed by someone else. Reload and try again.");
        }
    }

    // With EnableRetryOnFailure, EF must be able to replay the WHOLE transaction, hence the execution strategy.
    public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await work();
            await transaction.CommitAsync(ct); // an exception before this line rolls everything back
            return result;
        });
}
