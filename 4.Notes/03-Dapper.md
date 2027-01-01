# 3. Dapper

**Idea in one line:** you write the SQL, and Dapper fills the parameters and turns rows into objects.

Dapper is a **micro-ORM**: a set of extension methods on `DbConnection`. It has no change tracking, LINQ or migrations.

```text
 SQL text + parameters --> Dapper --> ADO.NET (SqlConnection) --> SQL Server
 C# objects            <-- Dapper <-- rows
```

## Step by step: what we did

1. **Create the database** with [02_Dapper_Schema.sql](../Database/02_Dapper_Schema.sql). Nothing is generated for you.
2. **Add packages:** `Dapper` and `Microsoft.Data.SqlClient` (not the old `System.Data.SqlClient`).
3. **Create a connection factory:** [SqlConnectionFactory.cs](../3.DapperCrud/Data/SqlConnectionFactory.cs). Open late, close early; the pool makes this cheap.
4. **Write plain classes:** [Entities.cs](../3.DapperCrud/Entities/Entities.cs). Columns match properties **by name**. Use `AS` when they differ: `d.Name AS DepartmentName`.
5. **Write repositories:** [EmployeeRepository.cs](../3.DapperCrud/Repositories/EmployeeRepository.cs), [DepartmentRepository.cs](../3.DapperCrud/Repositories/DepartmentRepository.cs).
6. **Write services** with the business rules, and register everything in [Program.cs](../3.DapperCrud/Program.cs).

## The methods you need

| Method | Use it for |
|---|---|
| `QueryAsync<T>` | a list |
| `QuerySingleOrDefaultAsync<T>` | 0 or 1 row, throws when there are more |
| `QueryFirstOrDefaultAsync<T>` | the first row, ignores the rest |
| `ExecuteAsync` | INSERT / UPDATE / DELETE, returns affected rows |
| `ExecuteScalarAsync<T>` | a single value |
| `QueryMultipleAsync` | several result sets in one round trip |

## Six techniques, all used in this project

**1. Parameters, always**
```csharp
// WRONG: SQL injection
$"SELECT * FROM Users WHERE Email = '{email}'"
// RIGHT
connection.QueryAsync<User>("SELECT Id, Email FROM dbo.Users WHERE Email = @email", new { email });
```

**2. Safe dynamic ORDER BY.** A column name cannot be a parameter. Map the user's text to a fixed list (whitelist), as in `SearchAsync`.

**3. Count and page in one round trip** with `QueryMultipleAsync`.

**4. Multi-mapping (one-to-many).** One joined row is split into two objects:
```text
 Id | Name  | Location | EmployeeId | FullName   | Salary
 4  | Sales | Bengaluru| 10         | Dev Kapoor | 130000
 \_____ Department ___/ \___________ Employee ________/
                        ^ splitOn: "EmployeeId"
```
The department repeats on each row, so we keep the first one and add employees to its list.

**5. Transactions.** Pass the `transaction` object to **every** command. Disposing it without a commit rolls back.

**6. Concurrency by hand.** `UPDATE ... WHERE Id = @Id AND RowVersion = @rowVersion`. If 0 rows changed, somebody else was faster: return 409.

## Senior detail: the string type trap
Dapper sends strings as `NVARCHAR`. If the column is `VARCHAR` or `CHAR`, SQL Server must convert the **column**, and depending on the collation an index *seek* can become a *scan*. Fix it with `DbString`, as in [AuthRepository.cs](../3.DapperCrud/Repositories/AuthRepository.cs):
```csharp
new DbString { Value = hash, IsAnsi = true, IsFixedLength = true, Length = 64 }
```

## Dapper compared with EF Core

| | Dapper | EF Core |
|---|---|---|
| Speed | close to raw ADO.NET | a little slower; `AsNoTracking` + projection is often close |
| SQL control | complete | generated (raw SQL is possible) |
| Updates | write each UPDATE | change tracking |
| Renaming a column | search all SQL strings | the compiler helps |
| Soft-delete filter | repeat it in each query | global query filter |
| LIKE escaping | your job | automatic |

In most applications the real bottleneck is a missing index or too many queries, not the ORM. Measure before switching.
