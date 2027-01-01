using System.Linq.Expressions;
using EfCoreCodeFirst.Api.Data;
using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreCodeFirst.Api.Repositories;

public interface IRepository<T> where T : class, IEntity
{
    Task<T?> FindAsync(int id, CancellationToken ct);
    Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct);
    void Add(T entity);
    void Remove(T entity);
}

/// <summary>Generic CRUD. It never calls SaveChanges: committing is the job of the unit of work.</summary>
public class Repository<T>(AppDbContext db) : IRepository<T> where T : class, IEntity
{
    protected AppDbContext Db { get; } = db;

    // Tracked, because callers load an entity in order to change it.
    public Task<T?> FindAsync(int id, CancellationToken ct) => Db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);

    // Expression<Func<>> becomes SQL. A plain Func<> would load the whole table into memory!
    public Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct) => Db.Set<T>().AnyAsync(predicate, ct);

    public void Add(T entity) => Db.Set<T>().Add(entity);
    public void Remove(T entity) => Db.Set<T>().Remove(entity);
}
