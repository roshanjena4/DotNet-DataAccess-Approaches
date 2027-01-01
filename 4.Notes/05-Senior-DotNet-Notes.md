# 5. What a senior .NET developer should know

## 5.1 Dependency injection lifetimes

| Lifetime | Instance | Use for |
|---|---|---|
| Transient | new each time | light, stateless helpers |
| Scoped | one per HTTP request | `DbContext`, services, repositories |
| Singleton | one for the whole app | caches, configuration, `TokenService` (must be thread safe) |

**Captive dependency:** a singleton that receives a scoped service keeps it forever. With a `DbContext` this means shared state between users and threading errors. In background services use `IServiceScopeFactory` and create a scope, like `SeedAdminAsync` does.

## 5.2 Middleware order
```text
 Request  --> ExceptionHandler --> HTTPS --> Routing --> CORS --> Authentication --> Authorization --> Endpoint
 Response <--------------------------------------------------------------------------------------------+
```
Each middleware runs on the way in **and** on the way out. The exception handler is first, so it can catch everything after it. Filters run later, inside MVC, and know about actions and models.

## 5.3 async / await
- `await` **releases the thread** while waiting for I/O. It gives more throughput, not a faster single query.
- `.Result` and `.Wait()` block threads and cause thread-pool starvation (and deadlocks where a synchronization context exists, such as WPF or old ASP.NET).
- `async void` only for UI event handlers: its exceptions cannot be caught by the caller.
- Pass the `CancellationToken` down, so a closed browser stops the SQL query.
- `Task.WhenAll` runs things concurrently, but **never on the same DbContext**, which is not thread safe. Use `IDbContextFactory`.

## 5.4 EF Core performance

| Problem | Solution |
|---|---|
| Tracking rows that are only displayed | `AsNoTracking()` |
| Loading all columns | project with `Select(new Dto...)` |
| **N+1 queries**: 1 query for a list, then 1 per row | projection or `Include` |
| Several collection `Include`s multiply the rows (cartesian explosion) | `AsSplitQuery()` or projection |
| Updating many rows one at a time | `ExecuteUpdateAsync` / `ExecuteDeleteAsync` |
| `ToList()` before `Where` | filter first: `ToList` loads the whole table |
| Slow deep pages with OFFSET | keyset paging: `WHERE Id > @lastId ORDER BY Id` |

```csharp
// N+1: 1 query + one more for each department
foreach (var d in await db.Departments.ToListAsync())
    count = await db.Employees.CountAsync(e => e.DepartmentId == d.Id);

// One query
await db.Departments.Select(d => new { d.Name, Count = d.Employees.Count() }).ToListAsync();
```

**IQueryable vs IEnumerable:** `IQueryable` builds an expression tree that becomes SQL and runs in the database. `IEnumerable` runs in your application's memory.

### Entity states
```text
 new object --Add--> Added --SaveChanges--> Unchanged --edit--> Modified --SaveChanges--> Unchanged
                                                \------Remove--> Deleted  --SaveChanges--> Detached
```

## 5.5 Transactions and isolation

ACID: **A**tomic (all or nothing), **C**onsistent (rules hold), **I**solated, **D**urable (survives a crash).

| Level | Dirty read | Non-repeatable read | Phantom |
|---|---|---|---|
| READ UNCOMMITTED (NOLOCK) | possible | possible | possible |
| READ COMMITTED (SQL Server default) | no | possible | possible |
| REPEATABLE READ | no | no | possible |
| SNAPSHOT | no | no | no (but update conflicts) |
| SERIALIZABLE | no | no | no |

- **Optimistic concurrency** (`RowVersion`): no locks, detect conflicts. Best for web applications.
- **Pessimistic** (`UPDLOCK`): lock first. Used in our salary raise, where two statements must see the same rows.
- **Deadlock:** two transactions wait for each other, and SQL Server kills one (error 1205). Access tables in the same order, keep transactions short, add indexes, retry.

## 5.6 Indexes
- **Clustered:** the table itself, sorted by the key. One per table.
- **Nonclustered:** a separate sorted copy of some columns, with a pointer to the row.
- **Covering:** contains every column the query needs (`INCLUDE`), so no key lookup is needed.
- Order matters: an index on `(DepartmentId, Salary)` helps a search by `DepartmentId`, but not a seek by `Salary` alone.
- **Sargable** conditions can use an index: `HireDate >= '2022-01-01'` yes, `YEAR(HireDate) = 2022` no, `LIKE 'ab%'` yes, `LIKE '%ab%'` no. Our search uses `%term%`, so for big tables consider Full-Text Search.
- Each index makes writes slower. Add them for real queries.

## 5.7 REST status codes

| Code | Meaning | Here |
|---|---|---|
| 200 / 201 / 204 | OK / created + Location / no body | GET / POST / DELETE |
| 400 | invalid input | validation |
| 401 / 403 | not logged in / no permission | JWT |
| 404 | not found | |
| 409 | conflict | duplicate, stale RowVersion |
| 500 | our bug | logged, details hidden |

**Idempotent** = repeating gives the same final state: GET, PUT, DELETE. POST is not.

## 5.8 C# and runtime
- **class** is a reference type, **struct** is a value type. **record** adds value equality and `with`.
- Boxing copies a value type to the heap: avoid it in hot code.
- **GC generations:** 0 (short lived), 1, 2 (long lived), plus the Large Object Heap (85,000 bytes and more).
- The GC does not close files or connections. Use `using` / `await using` with `IDisposable` / `IAsyncDisposable`.
- Use `IHttpClientFactory`. A new `HttpClient` per call exhausts sockets.
- `throw;` keeps the stack trace, `throw ex;` resets it.

## 5.9 SOLID, with examples from this code

| | Principle | Example |
|---|---|---|
| S | one reason to change | `TokenService` only makes tokens |
| O | extend without editing | a new interceptor adds behaviour |
| L | subtypes keep the contract | any `IEmployeeService` works |
| I | small interfaces | `IReportService` is separate |
| D | depend on abstractions | controllers know only interfaces, which is why three projects share them |

## 5.10 Trade-offs in this code that you should be able to discuss
- A "does the email exist?" check before an insert has a **race condition**. The unique index is the real protection, and [GlobalExceptionHandler.cs](../1.EfCoreDbFirst/Common/GlobalExceptionHandler.cs) turns SQL errors 2601 and 2627 into 409.
- Count and page are two statements, so the total can be slightly out of date. That is normally acceptable.
- Soft delete keeps history, but every raw SQL query must remember `IsDeleted = 0`. Personal data may legally require a real delete.
- Shared code is **copied** into each project, so each can be studied alone. In real work, put it in a class library.
- Not included: unit tests, caching, rate limiting, health checks, Docker, CI.

**Exercises:** (1) stop management loops, such as A manages B manages A. (2) Add keyset paging. (3) Unit test `EmployeeService` in project 2 with a fake `IUnitOfWork`. (4) Cache the department list. (5) Add rate limiting to login.
