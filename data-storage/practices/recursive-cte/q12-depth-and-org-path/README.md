# Q12 - Depth and full organizational path per employee

**Section:** Recursive CTE · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For every employee, return the depth in the hierarchy (the CEO is depth 0) and the full path from the top manager to the employee.

## Rules and assumptions

- The top manager has `ManagerId IS NULL` and depth 0.
- The path uses names separated by ` > `.

## Concept

Start from the root and carry the path string down each recursion. Each row extends its manager's path by one name. Use `nvarchar(4000)` for the path and check the length on deep hierarchies.

## Example

| EmployeeId | FullName   | Depth | OrgPath                                          |
|-----------:|------------|------:|--------------------------------------------------|
| 1          | Ava Chen   | 0     | Ava Chen                                         |
| 2          | Ben Ortiz  | 1     | Ava Chen > Ben Ortiz                             |
| 4          | Dev Patel  | 2     | Ava Chen > Ben Ortiz > Dev Patel                 |
| 5          | Ella Kim   | 3     | Ava Chen > Ben Ortiz > Dev Patel > Ella Kim      |
| 8          | Hugo Lee   | 4     | Ava Chen > Ben Ortiz > Dev Patel > Ella Kim > Hugo Lee |

## Reference solution

```sql
USE Practice;
WITH Org AS (
    SELECT EmployeeId, FullName, 0 AS Depth,
           CAST(FullName AS nvarchar(4000)) AS OrgPath
               FROM dbo.Employees    WHERE ManagerId IS NULL
    UNION ALL
    SELECT e.EmployeeId, e.FullName, o.Depth + 1,
           CAST(CONCAT(o.OrgPath, N' > ', e.FullName) AS nvarchar(4000))
    FROM dbo.Employees e
    JOIN Org o ON e.ManagerId = o.EmployeeId
)
SELECT EmployeeId, FullName, Depth, OrgPath
FROM Org
ORDER BY OrgPath;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Employees`, then compare with the example above.
