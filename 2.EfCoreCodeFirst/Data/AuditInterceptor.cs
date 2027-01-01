using EfCoreCodeFirst.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EfCoreCodeFirst.Api.Data;

/// <summary>
/// Runs before every SaveChangesAsync: fills audit columns and converts deletes into soft deletes.
/// NOTE: ExecuteUpdate / ExecuteDelete / raw SQL do NOT go through SaveChanges, so they skip this.
/// The application only uses SaveChangesAsync; the synchronous SaveChanges is not intercepted.
/// </summary>
public sealed class AuditInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null) Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Apply(DbContext context)
    {
        var now = DateTime.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries<ISoftDelete>().Where(e => e.State == EntityState.Deleted).ToList())
        {
            entry.State = EntityState.Unchanged;
            entry.Entity.IsDeleted = true;
        }

        foreach (var entry in context.ChangeTracker.Entries<IAuditable>().ToList())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State == EntityState.Modified) entry.Entity.UpdatedAt = now;
        }
    }
}
