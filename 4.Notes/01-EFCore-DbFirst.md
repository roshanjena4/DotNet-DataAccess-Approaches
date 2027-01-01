# 1. EF Core Database First

**Idea in one line:** the database already exists, and EF Core generates the C# classes from it.

```text
 SQL script --> SQL Server tables --> dotnet ef dbcontext scaffold --> Entities + DbContext --> Services --> API
   step 1            step 1                     step 4                      step 4             step 6    step 7
```

## Build order: what we made first, and why

```text
 1. Domain        Employee + Department
 2. SQL script    tables, constraints, view, procedure      <- "database first"
 3. Scaffold      Entities/ and Data/AppDbContext.cs        (generated)
 4. Dtos/         what the API receives and returns
 5. Common/       exceptions, paging, global error handler
 6. Auth/         JWT tokens, login logic, IAuthRepository
 7. Services/     Interfaces.cs only: what the API can do
 8. Controllers/  use those interfaces, so they need no data code yet
 9. Program.cs    registers everything
10. Partial class Data/AppDbContext.Custom.cs (soft-delete filter)
11. Real code     AuthRepository, then the service classes
```
Only login has a repository here. The other services use `DbContext` directly.

## Step by step: what we did

### Step 1. Create the database
Script: [01_DbFirst_Schema.sql](../Database/01_DbFirst_Schema.sql). It creates five tables, indexes, a view, a stored procedure and sample data. Points worth noticing:

- **Constraints protect the data** even if the application has a bug: `UNIQUE`, `CHECK (Salary > 0)`, `FOREIGN KEY`.
- **SQL Server does not index foreign keys by itself**, so we added those indexes.
- `UX_Employees_Email_Active` is a **filtered** unique index (`WHERE IsDeleted = 0`), so a deleted employee's email can be reused.

### Step 2. Create the project and add packages
```powershell
dotnet new web -n EfCoreDbFirst.Api -o 1.EfCoreDbFirst -f net10.0
dotnet add package Microsoft.EntityFrameworkCore.SqlServer     # the provider: LINQ -> T-SQL
dotnet add package Microsoft.EntityFrameworkCore.Design        # needed by the dotnet ef commands
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package Swashbuckle.AspNetCore                      # Swagger page
dotnet tool install dotnet-ef                                  # after: dotnet new tool-manifest
```

### Step 3. Add the connection string
See [appsettings.json](../1.EfCoreDbFirst/appsettings.json). The string copied from SSMS was changed in two places:

| SSMS value | In the API | Why |
|---|---|---|
| `Pooling=False` | removed (default is True) | Opening a physical connection is slow. A web API must reuse connections. |
| `Command Timeout=0` | removed (default is 30 s) | 0 means wait forever. One blocked query could hang requests. |

`TrustServerCertificate=True` is acceptable on your own machine only. In production install a trusted certificate.

### Step 4. Scaffold (reverse engineer)
Run inside `1.EfCoreDbFirst`:
```powershell
dotnet ef dbcontext scaffold "Name=ConnectionStrings:Default" Microsoft.EntityFrameworkCore.SqlServer `
  --output-dir Entities --context-dir Data --context AppDbContext --no-onconfiguring --force
```

| Option | Meaning |
|---|---|
| `Name=ConnectionStrings:Default` | read it from appsettings.json, so the string is never written into C# |
| `--output-dir`, `--context-dir` | where the files go |
| `--no-onconfiguring` | do not generate connection code inside the DbContext |
| `--force` | overwrite the old generated files |

What was generated:

| Database | C# |
|---|---|
| table `Employees` | class `Employee` and `DbSet<Employee> Employees` |
| `NULL` column | nullable type (`int?`) |
| foreign key | navigation properties (`employee.Department`) |
| `ROWVERSION` | concurrency token |
| view `vw_DepartmentSummary` | **keyless** entity (`HasNoKey().ToView(...)`), read only |
| stored procedure | **nothing**: call it yourself (step 6) |

### Step 5. Add your own configuration in a partial class
> **Golden rule:** never edit generated files. The next scaffold deletes your changes.

`AppDbContext` is `partial`, so our code lives in [AppDbContext.Custom.cs](../1.EfCoreDbFirst/Data/AppDbContext.Custom.cs). It adds the soft-delete filter `HasQueryFilter(e => !e.IsDeleted)`.

#### Remember: generated code and partial classes

**Do I write `OnModelCreating` myself?** No, not in DB First. Scaffold reads the database and writes it: keys, relationships, lengths, indexes and defaults. (In Code First you write this configuration yourself.)

**Where is everything?**

| File | Who writes it | Edit it? |
|---|---|---|
| `Entities/Employee.cs`, `Department.cs`, `User.cs`... | scaffold | No |
| `Data/AppDbContext.cs` | scaffold | No |
| `Data/AppDbContext.Custom.cs` | you | Yes |

**How do the two DbContext files work together?** The compiler joins them into one class:
```text
 AppDbContext.cs (generated)               AppDbContext.Custom.cs (yours)
 OnModelCreating(...)                      partial void OnModelCreatingPartial(...)
 {                                         {
    ... generated configuration ...           HasQueryFilter(e => !e.IsDeleted)
    OnModelCreatingPartial(modelBuilder); --> runs last, so it can override
 }                                         }
```

**Rules for the partial class**
1. Put it in the same project, with the **same namespace** and **same class name**. The `Data` folder is the natural place.
2. Use a **different file name**, so `--force` never overwrites it.

**Entities are generated as `partial` too**, so you can extend them the same way, for example in a new file `Entities/Employee.Custom.cs`:
```csharp
namespace EfCoreDbFirst.Api.Entities;

public partial class Employee
{
    // No setter, so EF does not map it to a column. Do not use it in Where/OrderBy: it cannot become SQL.
    public string FullName => $"{FirstName} {LastName}";
}
```

### Step 6. Write the services
[EmployeeService.cs](../1.EfCoreDbFirst/Services/EmployeeService.cs) uses `DbContext` directly. [ReportService.cs](../1.EfCoreDbFirst/Services/ReportService.cs) shows three ways to read: stored procedure, LINQ and view.

```csharp
db.Database.SqlQuery<RankedEmployeeDto>($"EXEC dbo.usp_GetNthHighestSalary @N = {n}")
```
This looks like string joining but is **not**: the parameter is a `FormattableString`, and `{n}` becomes a SQL parameter. `SqlQueryRaw` with a concatenated string *would* be open to SQL injection.

### Step 7. Connect everything in Program.cs
[Program.cs](../1.EfCoreDbFirst/Program.cs) registers the DbContext, services, JWT and the middleware pipeline.

## When the database changes

```text
 DBA runs ALTER TABLE --> run the same scaffold command with --force --> fix compiler errors --> test
```
The compiler errors help you: they show every place that used the old column.

## Follow one request: PUT /api/employees/4

```text
1. JWT checked, role Admin checked
2. [ApiController] validates the body            -> 400 when invalid
3. SELECT the employee (TRACKED)                 -> 404 when missing
4. Change properties                             -> state becomes Modified
5. OriginalValue of RowVersion = the client's value
6. SaveChanges: UPDATE ... WHERE Id = 4 AND RowVersion = 0x...
7. 1 row updated -> 200        0 rows -> DbUpdateConcurrencyException -> 409
```

**Why RowVersion?** Two admins open the same employee. Both save. Without it the second silently overwrites the first ("lost update"). With it the second gets 409 and must reload.

## Common mistakes

| Mistake | Result |
|---|---|
| Editing generated entities | changes lost at the next scaffold |
| Running migrations on a DB First database | two owners of one schema |
| Table without a primary key | EF makes it keyless, so you cannot insert or update |
| Returning entities from controllers | JSON cycles and leaked columns. Return DTOs. |
