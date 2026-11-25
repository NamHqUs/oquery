# Q14 - Detect circular references in an employee hierarchy

**Section:** Recursive CTE · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Find employees whose manager chain loops back on itself. Return the employee and the manager ID that closes the loop.

## Rules and assumptions

- Cycles include self-references (employee 6 manages themselves).
- A recursive CTE on cyclic data never stops by itself and hits `MAXRECURSION` (100 by default). The query must stop expanding a path once it sees a repeated node.

## Concept

Walk up each employee's manager chain and keep the visited nodes in a delimited path string (`>3>4>5>`). Do not extend a path when the next manager is already in it. Any employee whose next manager is already in the path closes a cycle.

## Example

| EmployeeId | RepeatedManagerId |
|-----------:|------------------:|
| 3          | 3                 |
| 4          | 4                 |
| 5          | 5                 |
| 6          | 6                 |

Employees 1, 2, and 7 have no cycle and do not appear.

## Reference solution

```sql
USE Practice;
WITH Walk AS (
    -- Start a walk from every employee
    SELECT EmployeeId AS StartId,
           EmployeeId AS NodeId,
           CAST(CONCAT(N'>', EmployeeId, N'>') AS nvarchar(4000)) AS VisitedPath
    FROM dbo.Employees
    UNION ALL
    -- Step to the manager only if that manager was not visited yet
    SELECT w.StartId,
           e.ManagerId,
           CAST(CONCAT(w.VisitedPath, e.ManagerId, N'>') AS nvarchar(4000))
    FROM Walk w
    JOIN dbo.Employees e ON e.EmployeeId = w.NodeId
    WHERE e.ManagerId IS NOT NULL
      AND CHARINDEX(CONCAT(N'>', e.ManagerId, N'>'), w.VisitedPath) = 0
)
SELECT DISTINCT w.StartId AS EmployeeId,
                e.ManagerId AS RepeatedManagerId
FROM Walk w
JOIN dbo.Employees e ON e.EmployeeId = w.NodeId
WHERE e.ManagerId IS NOT NULL
  AND CHARINDEX(CONCAT(N'>', e.ManagerId, N'>'), w.VisitedPath) > 0
ORDER BY EmployeeId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Employees`, then compare with the example above.
