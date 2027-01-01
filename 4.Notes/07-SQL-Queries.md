# 7. SQL queries

Run them from [03_Practice_Queries.sql](../Database/03_Practice_Queries.sql), one block at a time in SSMS. It only reads the sample tables; changes happen in `#temp` tables.

## The order SQL really runs in
```text
 written:  SELECT  FROM  WHERE  GROUP BY  HAVING  ORDER BY
 executed: FROM/JOIN -> WHERE -> GROUP BY -> HAVING -> SELECT -> DISTINCT -> ORDER BY -> OFFSET/FETCH
```
This explains two common questions: you cannot use a `SELECT` alias in `WHERE`, and you can use it in `ORDER BY`. For a window function in a condition you need a CTE.

## Which ranking function?
Real result from our data:

| FirstName | Salary | ROW_NUMBER | RANK | DENSE_RANK |
|---|---|---|---|---|
| Asha | 250000 | 1 | 1 | 1 |
| Priya | 190000 | 2 | 2 | 2 |
| Vikram | 180000 | 3 | 3 | 3 |
| Neha | 180000 | 4 | 3 | 3 |
| Dev | 130000 | 5 | **5** | **4** |

"Nth highest salary" means the Nth **distinct** value, so use **DENSE_RANK**. To delete duplicates use **ROW_NUMBER**, which is unique inside each group.

## The queries

| # | Question | Key idea | Answer with our data |
|---|---|---|---|
| Q1 | Second highest salary | `MAX` below `MAX`, `OFFSET`, `DENSE_RANK` | 190000 |
| Q2 | Nth highest salary | `DENSE_RANK() = @N` | N = 3: Vikram, Neha |
| Q3 | The ranking functions | see above | |
| Q4 | Highest paid per department | `PARTITION BY` | Asha, Sneha, Neha, Dev |
| Q5 | Earns more than the manager | self join | Priya |
| Q6 | Departments with no employees | `LEFT JOIN ... IS NULL` or `NOT EXISTS` | Research |
| Q7 | Above the department average | `AVG() OVER (PARTITION BY)` | 6 employees |
| Q8 | Departments with more than 2 employees | `HAVING` | Engineering, Sales |
| Q9 | Find and delete duplicates | `ROW_NUMBER` in a CTE, then `DELETE` | |
| Q10 | Organisation chart | recursive CTE | 3 levels |
| Q11 | Running total, previous row | `SUM() OVER`, `LAG` | |
| Q12 | Names in one row | `STRING_AGG` | |
| Q13 | Rows to columns | `CASE` in `SUM`, or `PIVOT` | 4 / 5 / 3 |
| Q14 | Consecutive days | gaps and islands | streaks of 3, 2, 1 |
| Q15 | Swap M and F | `UPDATE` with `CASE` | |
| Q16 | `NOT IN` with NULL | use `NOT EXISTS` | `NOT IN` returns nothing! |
| Q17 | Hired in 2022 | sargable date range | Arjun, Isha |
| Q18 | Insert or update safely | `UPDLOCK, SERIALIZABLE` | |

## The five to know by heart

```sql
-- 1. Nth highest salary
WITH R AS (SELECT FirstName, Salary, DENSE_RANK() OVER (ORDER BY Salary DESC) AS rk FROM dbo.Employees)
SELECT FirstName, Salary FROM R WHERE rk = @N;

-- 2. Top earner per department
WITH R AS (SELECT FirstName, DepartmentId, Salary,
                  DENSE_RANK() OVER (PARTITION BY DepartmentId ORDER BY Salary DESC) AS rk FROM dbo.Employees)
SELECT * FROM R WHERE rk = 1;

-- 3. Delete duplicates, keep the oldest
WITH D AS (SELECT ROW_NUMBER() OVER (PARTITION BY Email ORDER BY Id) AS rn FROM #People)
DELETE FROM D WHERE rn > 1;

-- 4. Earns more than the manager
SELECT e.FirstName FROM dbo.Employees e JOIN dbo.Employees m ON m.Id = e.ManagerId WHERE e.Salary > m.Salary;

-- 5. Parents without children
SELECT d.Name FROM dbo.Departments d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.DepartmentId = d.Id);
```
These are shortened. With our tables also add `IsDeleted = 0`.

## Two tricks explained
**Why does `NOT IN` return nothing?** Asha's `ManagerId` is NULL. `Id <> NULL` is *unknown*, never true, so every row is rejected.

**How do gaps and islands work?** Subtract the row number from the date. Consecutive days give the same result:
```text
 Jan 1 - 1 = Dec 31 \
 Jan 2 - 2 = Dec 31  > one streak
 Jan 3 - 3 = Dec 31 /
 Jan 6 - 4 = Jan 2    a new streak
```

## Quick theory

| Question | Answer |
|---|---|
| WHERE vs HAVING | filters rows before grouping vs groups after it |
| UNION vs UNION ALL | removes duplicates (slower) vs keeps all |
| DELETE vs TRUNCATE vs DROP | rows with WHERE, keeps identity / all rows, resets identity, not allowed when an FK references the table / the whole table |
| Can TRUNCATE be rolled back? | In SQL Server yes, inside a transaction |
| CTE vs temp table vs table variable | a named query, not stored / stored in tempdb with statistics / small sets, no column statistics |
| Primary key vs unique key | one per table, no NULL / many, one NULL allowed in SQL Server |
| Procedure vs function | can change data, called by EXEC / returns a value, usable in SELECT, cannot change tables |
| COUNT(*) vs COUNT(col) | all rows vs non-NULL values |
| LEFT JOIN: condition in ON or WHERE? | on the right table use ON, because WHERE removes the NULL rows and makes it an INNER JOIN |
| What is NOLOCK? | reads uncommitted data, so results may be wrong. Not a performance fix. |
| How do you tune a slow query? | actual execution plan -> scans and key lookups -> index or rewrite -> compare `SET STATISTICS IO ON` |
