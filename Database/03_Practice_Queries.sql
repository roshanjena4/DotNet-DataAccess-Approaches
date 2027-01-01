/* =====================================================================
   SQL PRACTICE QUERIES - run one block at a time in SSMS.
   It only reads the sample tables. Anything modified is a #temp table.
   Explanations: 4.Notes/07-SQL-Queries.md
   ===================================================================== */
USE EmployeeDb_DbFirst;
GO
-- Q1. Second highest salary (three ways)
SELECT MAX(Salary) AS SecondHighest FROM dbo.Employees
WHERE IsDeleted = 0 AND Salary < (SELECT MAX(Salary) FROM dbo.Employees WHERE IsDeleted = 0);

SELECT DISTINCT Salary FROM dbo.Employees WHERE IsDeleted = 0
ORDER BY Salary DESC OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY;

WITH R AS (SELECT Salary, DENSE_RANK() OVER (ORDER BY Salary DESC) AS rk FROM dbo.Employees WHERE IsDeleted = 0)
SELECT DISTINCT Salary FROM R WHERE rk = 2;
GO
-- Q2. Nth highest salary (change @N)
DECLARE @N INT = 3;
WITH R AS (SELECT FirstName, Salary, DENSE_RANK() OVER (ORDER BY Salary DESC) AS rk FROM dbo.Employees WHERE IsDeleted = 0)
SELECT FirstName, Salary FROM R WHERE rk = @N;
GO
-- Q3. ROW_NUMBER vs RANK vs DENSE_RANK (look at the two rows with 180000)
SELECT FirstName, Salary,
       ROW_NUMBER() OVER (ORDER BY Salary DESC) AS RowNum,
       RANK()       OVER (ORDER BY Salary DESC) AS Rnk,
       DENSE_RANK() OVER (ORDER BY Salary DESC) AS DenseRnk
FROM dbo.Employees WHERE IsDeleted = 0 ORDER BY Salary DESC;
GO
-- Q4. Highest paid employee of each department (keeps ties)
WITH R AS
(
    SELECT d.Name AS Department, e.FirstName, e.Salary,
           DENSE_RANK() OVER (PARTITION BY e.DepartmentId ORDER BY e.Salary DESC) AS rk
    FROM dbo.Employees e JOIN dbo.Departments d ON d.Id = e.DepartmentId
    WHERE e.IsDeleted = 0
)
SELECT Department, FirstName, Salary FROM R WHERE rk = 1;
GO
-- Q5. Employees who earn more than their manager (self join)
SELECT e.FirstName AS Employee, e.Salary, m.FirstName AS Manager, m.Salary AS ManagerSalary
FROM dbo.Employees e JOIN dbo.Employees m ON m.Id = e.ManagerId
WHERE e.IsDeleted = 0 AND e.Salary > m.Salary;
GO
-- Q6. Departments without employees (two ways)
SELECT d.Name FROM dbo.Departments d
LEFT JOIN dbo.Employees e ON e.DepartmentId = d.Id AND e.IsDeleted = 0
WHERE e.Id IS NULL;

SELECT d.Name FROM dbo.Departments d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.DepartmentId = d.Id AND e.IsDeleted = 0);
GO
-- Q7. Employees above the average salary of their own department
WITH A AS
(
    SELECT FirstName, DepartmentId, Salary, AVG(Salary) OVER (PARTITION BY DepartmentId) AS DeptAvg
    FROM dbo.Employees WHERE IsDeleted = 0
)
SELECT FirstName, DepartmentId, Salary, CAST(DeptAvg AS DECIMAL(18,2)) AS DeptAvg FROM A WHERE Salary > DeptAvg;
GO
-- Q8. Departments with more than two employees (WHERE filters rows, HAVING filters groups)
SELECT d.Name, COUNT(*) AS Employees
FROM dbo.Employees e JOIN dbo.Departments d ON d.Id = e.DepartmentId
WHERE e.IsDeleted = 0
GROUP BY d.Name HAVING COUNT(*) > 2;
GO
-- Q9. Find duplicates, then delete them and keep the first row
CREATE TABLE #People (Id INT IDENTITY PRIMARY KEY, Email NVARCHAR(100));
INSERT #People (Email) VALUES (N'a@x.com'), (N'b@x.com'), (N'a@x.com'), (N'a@x.com');

SELECT Email, COUNT(*) AS Times FROM #People GROUP BY Email HAVING COUNT(*) > 1;

WITH D AS (SELECT Id, ROW_NUMBER() OVER (PARTITION BY Email ORDER BY Id) AS rn FROM #People)
DELETE FROM D WHERE rn > 1;      -- deleting from the CTE deletes from the table

SELECT * FROM #People;
DROP TABLE #People;
GO
-- Q10. Organisation chart (recursive CTE)
WITH Org AS
(
    SELECT Id, CAST(FirstName AS NVARCHAR(400)) AS Path, 0 AS Depth
    FROM dbo.Employees WHERE ManagerId IS NULL AND IsDeleted = 0          -- anchor
    UNION ALL
    SELECT e.Id, CAST(o.Path + N' > ' + e.FirstName AS NVARCHAR(400)), o.Depth + 1
    FROM dbo.Employees e JOIN Org o ON o.Id = e.ManagerId WHERE e.IsDeleted = 0 -- recursive part
)
SELECT Depth, Path FROM Org ORDER BY Path OPTION (MAXRECURSION 50);
GO
-- Q11. Running total and comparison with the previous hire
SELECT FirstName, HireDate, Salary,
       SUM(Salary) OVER (ORDER BY HireDate, Id ROWS UNBOUNDED PRECEDING) AS RunningTotal,
       Salary - LAG(Salary) OVER (ORDER BY HireDate, Id)                 AS DiffFromPrevious
FROM dbo.Employees WHERE IsDeleted = 0;
GO
-- Q12. Comma separated names per department
SELECT d.Name, STRING_AGG(e.FirstName, N', ') WITHIN GROUP (ORDER BY e.FirstName) AS Employees
FROM dbo.Departments d JOIN dbo.Employees e ON e.DepartmentId = d.Id AND e.IsDeleted = 0
GROUP BY d.Name;
GO
-- Q13. Conditional aggregation (rows to columns), then the same with PIVOT
SELECT SUM(CASE WHEN Salary >= 150000 THEN 1 ELSE 0 END)                   AS High,
       SUM(CASE WHEN Salary >= 90000 AND Salary < 150000 THEN 1 ELSE 0 END) AS Mid,
       SUM(CASE WHEN Salary < 90000 THEN 1 ELSE 0 END)                      AS Low
FROM dbo.Employees WHERE IsDeleted = 0;

SELECT High, Mid, Low
FROM (SELECT CASE WHEN Salary >= 150000 THEN 'High' WHEN Salary >= 90000 THEN 'Mid' ELSE 'Low' END AS Band
      FROM dbo.Employees WHERE IsDeleted = 0) s
PIVOT (COUNT(Band) FOR Band IN (High, Mid, Low)) p;
GO
-- Q14. Gaps and islands: group consecutive login days into streaks
CREATE TABLE #Logins (LoginDate DATE PRIMARY KEY);
INSERT #Logins VALUES ('2024-01-01'), ('2024-01-02'), ('2024-01-03'), ('2024-01-06'), ('2024-01-07'), ('2024-01-10');

WITH G AS (SELECT LoginDate, DATEADD(DAY, -ROW_NUMBER() OVER (ORDER BY LoginDate), LoginDate) AS Grp FROM #Logins)
SELECT MIN(LoginDate) AS StreakStart, MAX(LoginDate) AS StreakEnd, COUNT(*) AS Days
FROM G GROUP BY Grp ORDER BY StreakStart;
DROP TABLE #Logins;
GO
-- Q15. Swap values with a single UPDATE
CREATE TABLE #G (Id INT, Gender CHAR(1));
INSERT #G VALUES (1, 'M'), (2, 'F'), (3, 'M');
UPDATE #G SET Gender = CASE Gender WHEN 'M' THEN 'F' ELSE 'M' END;
SELECT * FROM #G;
DROP TABLE #G;
GO
-- Q16. The NOT IN + NULL trap: the first query returns NOTHING because the list contains a NULL
SELECT FirstName AS NotIn_Wrong FROM dbo.Employees WHERE Id NOT IN (SELECT ManagerId FROM dbo.Employees);

SELECT e.FirstName AS NotExists_Right FROM dbo.Employees e
WHERE e.IsDeleted = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.Employees r WHERE r.ManagerId = e.Id AND r.IsDeleted = 0);
GO
-- Q17. Employees hired in a given year: sargable version (can use an index on HireDate)
SELECT FirstName, HireDate FROM dbo.Employees
WHERE HireDate >= '2022-01-01' AND HireDate < '2023-01-01' AND IsDeleted = 0;   -- not: YEAR(HireDate) = 2022
GO
-- Q18. UPSERT without a race condition
CREATE TABLE #Settings (Name NVARCHAR(50) PRIMARY KEY, Value NVARCHAR(50));
DECLARE @Name NVARCHAR(50) = N'Theme', @Value NVARCHAR(50) = N'Dark';
BEGIN TRANSACTION;
    UPDATE #Settings WITH (UPDLOCK, SERIALIZABLE) SET Value = @Value WHERE Name = @Name;
    IF @@ROWCOUNT = 0 INSERT #Settings VALUES (@Name, @Value);
COMMIT;
SELECT * FROM #Settings;
DROP TABLE #Settings;
GO
