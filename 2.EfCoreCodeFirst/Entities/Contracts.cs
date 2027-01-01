namespace EfCoreCodeFirst.Api.Entities;

public interface IEntity
{
    int Id { get; }
}

/// <summary>AuditInterceptor fills these automatically.</summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    DateTime? UpdatedAt { get; set; }
}

/// <summary>AuditInterceptor turns a delete of these entities into an update.</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
}
