# 2. EF Core Code First

**Idea in one line:** write C# classes first, and EF Core creates and updates the database through migrations.

```text
 Entities --> DbContext + Fluent API --> migrations add --> review the file --> database update --> SQL Server
  step 2            step 3                  step 5             step 5              step 6
```

## Step by step: what we did

### Step 1. Project and packages
The same packages as DB First.

### Step 2. Write the entities
[Entities.cs](../2.EfCoreCodeFirst/Entities/Entities.cs). EF Core understands **conventions**:

| You write | EF Core creates |
|---|---|
| `int Id` | primary key with IDENTITY |
| `string Name` | `NOT NULL` (because nullable reference types are enabled) |
| `string? Name` | `NULL` |
| `int DepartmentId` + `Department Department` | foreign key and index |
| `ICollection<Employee> Employees` | the "many" side of the relationship |

### Step 3. Configure what conventions cannot guess
[EntityConfigurations.cs](../2.EfCoreCodeFirst/Data/Configurations/EntityConfigurations.cs) uses the **Fluent API**: lengths, unique indexes, delete behaviour, check constraints, query filters.

Priority: **Fluent API > Data Annotations > conventions**.

Always set string lengths (the default is `nvarchar(max)`, which cannot be an index key) and decimal precision.

| DeleteBehavior | When the parent is deleted |
|---|---|
| Cascade (default for required FK) | children are deleted |
| Restrict / NoAction | error while children exist |
| SetNull | the child's FK becomes NULL |

### Step 4. Register the DbContext
In [Program.cs](../2.EfCoreCodeFirst/Program.cs): `AddDbContext` (scoped lifetime: one per request), `EnableRetryOnFailure`, and the audit interceptor.

### Step 5. Create a migration
```powershell
cd 2.EfCoreCodeFirst
dotnet ef migrations add InitialCreate --output-dir Data/Migrations
```
Three files appear in [Data/Migrations](../2.EfCoreCodeFirst/Data/Migrations):

| File | Purpose |
|---|---|
| `..._InitialCreate.cs` | `Up()` applies the change, `Down()` reverts it |
| `..._InitialCreate.Designer.cs` | the model at that moment |
| `AppDbContextModelSnapshot.cs` | the **current** model. EF compares your classes with it to find the next change. |

**Always read the migration before applying it.** A renamed property can be generated as *drop column + add column*, which loses data. Replace it with `RenameColumn`.

### Step 6. Apply it
```powershell
dotnet ef database update
```
EF records applied migrations in the table `__EFMigrationsHistory`, so each one runs once.

### Step 7. Interceptor: cross-cutting work in one place
[AuditInterceptor.cs](../2.EfCoreCodeFirst/Data/AuditInterceptor.cs) runs before each save. It fills `CreatedAt` / `UpdatedAt` and changes a delete into `IsDeleted = 1`.

### Step 8. Repository + Unit of Work
[Repository.cs](../2.EfCoreCodeFirst/Repositories/Repository.cs), [UnitOfWork.cs](../2.EfCoreCodeFirst/Repositories/UnitOfWork.cs)

```text
 EmployeeService --> IUnitOfWork --+--> Employees   (repository) --+
                                   +--> Departments (repository) --+--> the SAME DbContext --> SaveChanges once
```
- **Repository** hides how data is stored.
- **Unit of Work** commits the changes of all repositories together. That is why repositories never call `SaveChanges`.

> **The common debate:** `DbSet` already is a repository and `DbContext` already is a unit of work. Project 1 uses them directly and is shorter. The extra layer helps when you need to fake data access in unit tests or have complicated reusable queries. Say both sides.

## Your next change, in practice

Example: add a phone number.
```text
1. Employee.cs                public string? Phone { get; set; }
2. EmployeeConfiguration      builder.Property(e => e.Phone).HasMaxLength(20);
3. dotnet ef migrations add AddEmployeePhone --output-dir Data/Migrations
4. Read the new file
5. dotnet ef database update
6. Add Phone to the DTOs and the ToDto projection
```

| Need | Command |
|---|---|
| Undo the last migration (not applied yet) | `dotnet ef migrations remove` |
| Go back in the database | `dotnet ef database update PreviousMigrationName` |
| SQL file for production | `dotnet ef migrations script --idempotent -o deploy.sql` |
| Is a migration missing? (good in CI) | `dotnet ef migrations has-pending-model-changes` |

**Production:** generate a script or a migration bundle, review it, and run it in the deployment pipeline. Calling `Migrate()` when the app starts gives the app's login DDL rights and mixes deployment with startup.

**Never edit or delete a migration that was already applied elsewhere.** Add a new one.

## Transactions: three cases

| Case | What to do | Example |
|---|---|---|
| Several changes, one `SaveChanges` | nothing, it is already one transaction | `ChangeSalaryAsync` |
| `ExecuteUpdate`, raw SQL or several saves | `BeginTransactionAsync` + `CommitAsync` | salary raise |
| The same, with `EnableRetryOnFailure` | wrap it in `CreateExecutionStrategy().ExecuteAsync` | `UnitOfWork.ExecuteInTransactionAsync` |

Without the strategy, the third case throws an `InvalidOperationException`, because EF cannot replay half a transaction.

## Common mistakes

| Mistake | Fix |
|---|---|
| `DateTime.Now` or `Guid.NewGuid()` in `HasData` | use constants, otherwise the model "changes" every time |
| Expecting interceptors to run for `ExecuteUpdate` | they do not run, so set `UpdatedAt` yourself |
| Two cascade paths to one table | SQL Server error 1785: use Restrict |
| `Func<T,bool>` in a repository method | use `Expression<Func<T,bool>>`, or the whole table is loaded |
