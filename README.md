# Employee Management: one API, built three ways

The same Employee Management API (CRUD + JWT) is built with three data-access styles. Controllers, DTOs, auth and endpoints are identical, so you can compare **only** the data layer.

| Project | Style | URL | Database |
|---|---|---|---|
| [1.EfCoreDbFirst](1.EfCoreDbFirst) | EF Core, database first | http://localhost:5101/swagger | EmployeeDb_DbFirst |
| [2.EfCoreCodeFirst](2.EfCoreCodeFirst) | EF Core, code first + Repository + Unit of Work | http://localhost:5102/swagger | EmployeeDb_CodeFirst |
| [3.DapperCrud](3.DapperCrud) | Dapper, hand-written SQL | http://localhost:5103/swagger | EmployeeDb_Dapper |
| [4.Notes](4.Notes/00-Start-Here.md) | Step-by-step notes, questions and answers | | |

## Run it

Open `EmployeeManagement.sln` in Visual Studio, or in a terminal in this folder:

```powershell
dotnet run --project 1.EfCoreDbFirst      # or 2.EfCoreCodeFirst, or 3.DapperCrud
```

1. Open the Swagger URL and call `POST /api/auth/login` with `admin@example.com` / `Admin@12345`.
2. Copy `accessToken`, click **Authorize**, paste it (without the word Bearer).
3. Call any endpoint. `POST /api/auth/register` creates a normal user, who can read but not write.

## On a new machine

Change `Data Source` in each `appsettings.json`, then create the databases:

```powershell
powershell -ExecutionPolicy Bypass -File Database\Run-SqlScript.ps1 Database\01_DbFirst_Schema.sql -Server "YOUR_SERVER"
powershell -ExecutionPolicy Bypass -File Database\Run-SqlScript.ps1 Database\02_Dapper_Schema.sql -Server "YOUR_SERVER"
dotnet tool restore
cd 2.EfCoreCodeFirst
dotnet ef database update
```

You can also open the `.sql` files in SSMS and press F5.

## Test it

With a project running, in a second terminal:

```powershell
powershell -ExecutionPolicy Bypass -File Tests\smoke-test.ps1 -Port 5101 -Database EmployeeDb_DbFirst
```

The script runs 57 checks and removes the rows it created.

> The JWT key and admin password in `appsettings.Development.json` are for local practice only. Never reuse them or commit real secrets.
