# Start here

## Reading order

| # | Note | You will learn |
|---|---|---|
| 1 | [DB First](01-EFCore-DbFirst.md) | Generate C# from an existing database |
| 2 | [Code First](02-EFCore-CodeFirst.md) | Generate the database from C#, migrations, Repository + Unit of Work |
| 3 | [Dapper](03-Dapper.md) | Write the SQL yourself, safely |
| 4 | [JWT](04-JWT-Authentication.md) | Login, roles, refresh tokens |
| 5 | [Senior .NET notes](05-Senior-DotNet-Notes.md) | What a senior developer is expected to explain |
| 6 | [Questions and answers](06-Questions-And-Answers.md) | Questions with short answers |
| 7 | [SQL queries](07-SQL-Queries.md) | The queries asked most often |

Junior developer: read 1 to 4 with the code open. Quick revision: read 6 and 7.

## The big picture

```text
 Client (Swagger / Angular / React)
    |  HTTP + "Authorization: Bearer <token>"
    v
+--------------------------- ASP.NET Core ----------------------------+
| ExceptionHandler -> Authentication -> Authorization -> Controller   |
|  errors to JSON     who are you?      allowed?         HTTP only    |
|                                                            |        |
|                                                            v        |
|                                                         Service     |
|                                                    business rules   |
|                                                            |        |
|        +---------------------------+-----------------------+        |
|        v                           v                       v        |
|  1. DbContext             2. UnitOfWork             3. Repository   |
|     (DB First)               + Repository              + Dapper     |
|                              + DbContext               (SQL text)   |
+--------|---------------------------|-----------------------|--------+
         v                           v                       v
                            SQL Server (SQLEXPRESS)
```

**One rule:** each layer talks only to the layer below it. A controller never contains SQL, and a repository never knows about HTTP.

## The tables

```text
 Departments                Employees                       SalaryHistories
+------------+ 1        * +----------------------+ 1     * +------------+
| Id     PK  |------------| Id            PK     |---------| Id     PK  |
| Name   UQ  |            | DepartmentId  FK     |         | EmployeeId |
| Location   |            | ManagerId     FK --+ |         | OldSalary  |
+------------+            | Email, Salary...   | |         | NewSalary  |
                          | IsDeleted          | |         | ChangedBy  |
                          | RowVersion         | |         +------------+
                          +--------------------|-+
                                 ^             |
                                 +-------------+  an employee's manager is an employee

 Users 1 ------ * RefreshTokens
```

## Endpoints (the same in all three projects)

| Method | URL | Who | Shows |
|---|---|---|---|
| POST | /api/auth/register, login, refresh, logout | anyone | JWT, hashing, token rotation |
| GET | /api/employees | logged in | search, filter, sort, paging |
| GET | /api/employees/{id} | logged in | joins, 404 |
| POST | /api/employees | Admin | validation, 201 + Location |
| PUT | /api/employees/{id} | Admin | optimistic concurrency, 409 |
| PATCH | /api/employees/{id}/salary | Admin | two tables in one transaction |
| GET | /api/employees/{id}/salary-history | Admin | audit history |
| DELETE | /api/employees/{id} | Admin | soft delete |
| GET, POST, PUT, DELETE | /api/departments | read: logged in, write: Admin | one-to-many, FK rules |
| POST | /api/departments/{id}/salary-raise | Admin | explicit transaction, locking |
| GET | /api/reports/nth-highest-salary?n=2 | logged in | the most asked SQL question |
| GET | /api/reports/top-earners?perDepartment=1 | logged in | top N per group |
| GET | /api/reports/department-summary | logged in | GROUP BY, LEFT JOIN |

*Simplification:* every logged-in user can see salaries here. A real HR system would restrict that.

## Which approach should I choose?

| Question | DB First | Code First | Dapper |
|---|---|---|---|
| Who owns the schema? | The database / DBA | C# code | SQL scripts |
| Best for | Existing or legacy database | New projects | Reports, hot paths, stored procedures |
| Schema changes | Change DB, scaffold again | Add a migration | Write a script (or DbUp, Flyway) |
| Change tracking | Yes | Yes | No |
| You write SQL | Rarely | Rarely | Always |
| Typical mistake | Editing generated files | Editing an applied migration | Joining strings into SQL |

**Good answer:** "They are not enemies. I often use EF Core for writes, because of tracking and transactions, and Dapper for a few heavy read queries."
