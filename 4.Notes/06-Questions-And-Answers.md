# 6. Questions with short answers

Say the short answer first, then give an example from these projects.

## EF Core
1. **DB First or Code First?** Existing database or DBA-owned schema: DB First. New project: Code First, because migrations version the schema with the code.
2. **What is DbContext?** A session with the database: a unit of work with change tracking. Scoped, short lived, not thread safe.
3. **How does change tracking work?** EF keeps a snapshot of the original values. `SaveChanges` compares and updates only the changed columns.
4. **AsNoTracking?** Skips that snapshot: less memory and faster reads. Use it when you will not save. A projection to a DTO is not tracked anyway.
5. **Eager, lazy, explicit loading?** `Include`; loads on property access (risk of N+1); `Entry(x).Collection(...).LoadAsync()`.
6. **What is N+1, and how do you find it?** One query for the list and one per item. Look at the SQL log for repeated queries. Fix with a projection or `Include`.
7. **First, Single, Find?** `First`: the first row. `Single`: throws if there is more than one. `Find`: by key, checks tracked entities before the database.
8. **How do you handle concurrency?** A `rowversion` column as concurrency token. `DbUpdateConcurrencyException` becomes 409.
9. **Is SaveChanges a transaction?** Yes, one call is atomic. Several calls or `ExecuteUpdate` need an explicit transaction.
10. **ExecuteUpdate vs SaveChanges?** `ExecuteUpdate` sends one set-based UPDATE immediately, without tracking or interceptors.
11. **What is a global query filter?** A condition added to every LINQ query, for soft delete or multi-tenancy. Skip it with `IgnoreQueryFilters()`.
12. **FromSql vs FromSqlRaw?** `FromSql` turns interpolated values into parameters. `FromSqlRaw` is dangerous with concatenated input.
13. **How do you deploy migrations?** A reviewed idempotent script or a bundle, run by the pipeline.
14. **Two developers add migrations at the same time?** The snapshot conflicts. Merge, remove your migration, and add it again on top of theirs.
15. **Do you need a repository over EF Core?** Not always. See the debate in [note 2](02-EFCore-CodeFirst.md).

## Dapper
16. **Why Dapper?** Full SQL control and speed close to ADO.NET. The price: you write and maintain all SQL.
17. **How does it prevent SQL injection?** Only when you use parameters. It cannot protect concatenated strings.
18. **How do you map one-to-many?** Multi-mapping with `splitOn`, or `QueryMultiple`.
19. **How does `IN` work?** `WHERE Id IN @ids` with a list: Dapper expands it to one parameter per value. SQL Server allows at most 2,100 parameters, so use a table-valued parameter for big lists.
20. **Is the connection closed for me?** Dapper closes only what it opened. Use `await using`.

## ASP.NET Core and JWT
21. **Transient, scoped, singleton?** See [note 5.1](05-Senior-DotNet-Notes.md#51-dependency-injection-lifetimes).
22. **Scoped service inside a singleton?** Inject `IServiceScopeFactory` and create a scope.
23. **Middleware vs filter?** Middleware handles every request. Filters run inside MVC and know the action and model.
24. **401 vs 403?** Not authenticated vs not permitted.
25. **Is a JWT encrypted?** No, it is signed. Anyone can read it.
26. **Why refresh tokens?** Short access tokens limit damage, and refresh tokens avoid frequent logins and can be revoked.
27. **Somebody changes the role inside the token?** The signature no longer matches: 401. The smoke test proves that a changed signature is rejected.
28. **HS256 vs RS256?** One shared secret vs a private/public key pair. Prefer RS256 when many services validate.
29. **Role vs policy authorization?** A role is a simple name. A policy is a rule, such as "department = HR and level >= 3".
30. **What does [ApiController] do?** Automatic 400 responses, binding inference, ProblemDetails.
31. **IOptions, IOptionsSnapshot, IOptionsMonitor?** Fixed singleton; recalculated per request; singleton with change notifications.
32. **How do you handle errors globally?** `IExceptionHandler` + ProblemDetails: log everything, hide internals.

## C#
33. **Abstract class vs interface?** Shared state and base code vs a contract that many types can implement.
34. **IEnumerable vs IQueryable?** In memory vs translated to SQL.
35. **Task vs Thread?** A Task is a promise of a result and may use no thread while waiting. A Thread is an OS resource.
36. **== vs Equals for strings?** Both compare content. For most other classes, `==` compares references.
37. **const vs readonly?** Compile time and copied into callers vs set at runtime in the constructor.
38. **What does `yield return` do?** Produces items one at a time, lazily.
39. **How do you make a counter thread safe?** `Interlocked.Increment`, or `lock` for larger blocks. `SemaphoreSlim` for async code.

## Scenario questions
40. **An endpoint is slow. What do you do?** Measure first (logs, traces) -> read the generated SQL -> check the execution plan and indexes -> fix N+1, projection, paging -> only then cache.
41. **Two users buy the last item.** `UPDATE Stock SET Qty = Qty - 1 WHERE Id = @id AND Qty > 0`, then check the affected rows. Or use a rowversion.
42. **The client retries a payment.** Use an idempotency key with a unique index, and return the first result again.
43. **Save an order and publish a message reliably.** Outbox pattern: write both in one transaction, and a worker publishes later.
44. **Import one million rows.** `SqlBulkCopy` into a staging table, then one set-based INSERT or MERGE, in batches.

## Short coding tasks
```csharp
// Second highest (LINQ)
int? second = numbers.Distinct().OrderByDescending(x => x).Skip(1).Select(x => (int?)x).FirstOrDefault();

// Count characters
var counts = text.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());

// Two Sum: O(n)
int[] TwoSum(int[] a, int target)
{
    var seen = new Dictionary<int, int>();
    for (var i = 0; i < a.Length; i++)
    {
        if (seen.TryGetValue(target - a[i], out var j)) return [j, i];
        seen[a[i]] = i;
    }
    return [];
}

// Palindrome: two pointers
bool IsPalindrome(string s)
{
    for (int i = 0, j = s.Length - 1; i < j; i++, j--)
        if (char.ToLowerInvariant(s[i]) != char.ToLowerInvariant(s[j])) return false;
    return true;
}

// Balanced brackets: stack
bool IsBalanced(string s)
{
    var stack = new Stack<char>();
    foreach (var c in s)
    {
        if (c is '(' or '[' or '{') stack.Push(c);
        else if (c is ')' or ']' or '}')
            if (!stack.TryPop(out var open) || (open, c) is not (('(', ')') or ('[', ']') or ('{', '}'))) return false;
    }
    return stack.Count == 0;
}
```

## In a CRUD coding round
Work in this order, and say it aloud: entity and DTO -> DbContext -> GET, POST, PUT, DELETE -> validation -> correct status codes -> paging -> error handling -> auth. A small working API is better than a large unfinished one.
