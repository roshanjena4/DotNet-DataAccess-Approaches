/* =====================================================================
   DAPPER: we own the schema in plain SQL. Same design as the DB First database.
   Safe to re-run: every object is created only when it is missing.
   ===================================================================== */
IF DB_ID(N'EmployeeDb_Dapper') IS NULL
    CREATE DATABASE EmployeeDb_Dapper;
GO
USE EmployeeDb_Dapper;
GO
-- Needed for filtered indexes (SSMS sets these by default, other tools may not).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ---------- Tables ---------- */
IF OBJECT_ID(N'dbo.Departments') IS NULL
CREATE TABLE dbo.Departments
(
    Id       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
    Name     NVARCHAR(100) NOT NULL CONSTRAINT UQ_Departments_Name UNIQUE,
    Location NVARCHAR(100) NOT NULL
);
GO
IF OBJECT_ID(N'dbo.Employees') IS NULL
CREATE TABLE dbo.Employees
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employees PRIMARY KEY,
    FirstName    NVARCHAR(50)  NOT NULL,
    LastName     NVARCHAR(50)  NOT NULL,
    Email        NVARCHAR(256) NOT NULL,
    Salary       DECIMAL(18,2) NOT NULL CONSTRAINT CK_Employees_Salary CHECK (Salary > 0),
    HireDate     DATE          NOT NULL,
    DepartmentId INT           NOT NULL CONSTRAINT FK_Employees_Departments REFERENCES dbo.Departments(Id),
    ManagerId    INT           NULL     CONSTRAINT FK_Employees_Manager     REFERENCES dbo.Employees(Id),
    IsDeleted    BIT           NOT NULL CONSTRAINT DF_Employees_IsDeleted DEFAULT (0),
    CreatedAt    DATETIME2(3)  NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(3)  NULL,
    RowVersion   ROWVERSION    NOT NULL   -- changes on every UPDATE: optimistic concurrency
);
GO
IF OBJECT_ID(N'dbo.SalaryHistories') IS NULL
CREATE TABLE dbo.SalaryHistories
(
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalaryHistories PRIMARY KEY,
    EmployeeId INT           NOT NULL CONSTRAINT FK_SalaryHistories_Employees REFERENCES dbo.Employees(Id),
    OldSalary  DECIMAL(18,2) NOT NULL,
    NewSalary  DECIMAL(18,2) NOT NULL,
    ChangedBy  NVARCHAR(256) NOT NULL,
    ChangedAt  DATETIME2(3)  NOT NULL CONSTRAINT DF_SalaryHistories_ChangedAt DEFAULT (SYSUTCDATETIME())
);
GO
IF OBJECT_ID(N'dbo.Users') IS NULL
CREATE TABLE dbo.Users
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Email        NVARCHAR(256) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,   -- salted PBKDF2 hash, never the password
    Role         NVARCHAR(20)  NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'User')),
    CreatedAt    DATETIME2(3)  NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
IF OBJECT_ID(N'dbo.RefreshTokens') IS NULL
CREATE TABLE dbo.RefreshTokens
(
    Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY,
    UserId    INT          NOT NULL CONSTRAINT FK_RefreshTokens_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    TokenHash CHAR(64)     NOT NULL CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE,  -- SHA-256, hex
    ExpiresAt DATETIME2(3) NOT NULL,
    CreatedAt DATETIME2(3) NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT (SYSUTCDATETIME()),
    RevokedAt DATETIME2(3) NULL
);
GO

/* ---------- Indexes ----------
   SQL Server does NOT index foreign keys automatically: easy to forget. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Employees_Email_Active')
    -- Filtered: a soft-deleted employee's email can be used again.
    CREATE UNIQUE INDEX UX_Employees_Email_Active ON dbo.Employees(Email) WHERE IsDeleted = 0;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_DepartmentId_Salary')
    CREATE INDEX IX_Employees_DepartmentId_Salary ON dbo.Employees(DepartmentId, Salary DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_ManagerId')
    CREATE INDEX IX_Employees_ManagerId ON dbo.Employees(ManagerId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SalaryHistories_EmployeeId')
    CREATE INDEX IX_SalaryHistories_EmployeeId ON dbo.SalaryHistories(EmployeeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RefreshTokens_UserId')
    CREATE INDEX IX_RefreshTokens_UserId ON dbo.RefreshTokens(UserId);
GO

/* ---------- View and stored procedure ---------- */
CREATE OR ALTER VIEW dbo.vw_DepartmentSummary
AS
SELECT  d.Id   AS DepartmentId,
        d.Name AS DepartmentName,
        COUNT(e.Id)                                      AS EmployeeCount,  -- COUNT(col) ignores NULL, so empty departments give 0
        CAST(COALESCE(SUM(e.Salary), 0) AS DECIMAL(18,2)) AS TotalSalary,
        CAST(COALESCE(AVG(e.Salary), 0) AS DECIMAL(18,2)) AS AverageSalary,
        CAST(COALESCE(MAX(e.Salary), 0) AS DECIMAL(18,2)) AS HighestSalary
FROM    dbo.Departments d
LEFT JOIN dbo.Employees e ON e.DepartmentId = d.Id AND e.IsDeleted = 0      -- filter in ON, not WHERE, or the LEFT JOIN becomes INNER
GROUP BY d.Id, d.Name;
GO
CREATE OR ALTER PROCEDURE dbo.usp_GetNthHighestSalary
    @N INT
AS
BEGIN
    SET NOCOUNT ON;
    WITH Ranked AS
    (
        SELECT  e.Id AS EmployeeId,
                e.FirstName + N' ' + e.LastName AS FullName,
                d.Name AS DepartmentName,
                e.Salary,
                CAST(DENSE_RANK() OVER (ORDER BY e.Salary DESC) AS INT) AS SalaryRank
        FROM    dbo.Employees e
        JOIN    dbo.Departments d ON d.Id = e.DepartmentId
        WHERE   e.IsDeleted = 0
    )
    SELECT EmployeeId, FullName, DepartmentName, Salary, SalaryRank
    FROM   Ranked
    WHERE  SalaryRank = @N
    ORDER BY EmployeeId;
END;
GO

/* ---------- Sample data (ties, an empty department and a hierarchy on purpose) ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Departments)
BEGIN
    SET IDENTITY_INSERT dbo.Departments ON;
    INSERT dbo.Departments (Id, Name, Location) VALUES
        (1, N'Engineering', N'Ahmedabad'), (2, N'Human Resources', N'Mumbai'),
        (3, N'Finance', N'Delhi'),         (4, N'Sales', N'Bengaluru'),
        (5, N'Research', N'Pune');         -- no employees
    SET IDENTITY_INSERT dbo.Departments OFF;
END;
IF NOT EXISTS (SELECT 1 FROM dbo.Employees)
BEGIN
    SET IDENTITY_INSERT dbo.Employees ON;
    INSERT dbo.Employees (Id, FirstName, LastName, Email, Salary, HireDate, DepartmentId, ManagerId) VALUES
        (1,  N'Asha',   N'Mehta',  N'asha.mehta@example.com',   250000, '2015-04-01', 1, NULL),
        (2,  N'Vikram', N'Rao',    N'vikram.rao@example.com',   180000, '2016-06-15', 1, 1),
        (3,  N'Neha',   N'Sharma', N'neha.sharma@example.com',  180000, '2017-01-10', 3, 1),
        (4,  N'Karan',  N'Patel',  N'karan.patel@example.com',  120000, '2019-03-20', 1, 2),
        (5,  N'Priya',  N'Nair',   N'priya.nair@example.com',   190000, '2018-07-01', 1, 2),
        (6,  N'Rohit',  N'Gupta',  N'rohit.gupta@example.com',   90000, '2021-09-05', 1, 2),
        (7,  N'Sneha',  N'Iyer',   N'sneha.iyer@example.com',    95000, '2018-11-12', 2, 1),
        (8,  N'Arjun',  N'Singh',  N'arjun.singh@example.com',   60000, '2022-02-28', 2, 7),
        (9,  N'Meera',  N'Joshi',  N'meera.joshi@example.com',  110000, '2020-05-18', 3, 3),
        (10, N'Dev',    N'Kapoor', N'dev.kapoor@example.com',   130000, '2017-08-23', 4, 1),
        (11, N'Isha',   N'Verma',  N'isha.verma@example.com',    75000, '2022-10-10', 4, 10),
        (12, N'Manish', N'Kumar',  N'manish.kumar@example.com',  75000, '2023-01-16', 4, 10);
    SET IDENTITY_INSERT dbo.Employees OFF;
END;
GO
