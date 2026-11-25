# Q11 - Employees under a manager, all levels

**Section:** Recursive CTE · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Given a manager, return every employee below them at any depth. Do not include the manager. Return the level relative to that manager (1 = direct report).

## Rules and assumptions

- The manager is `@ManagerId = 2` (Ben Ortiz) in the reference solution. Change it to test other managers.
- The data is a tree, with no cycles (cycles are handled in Q14).

## Concept

Anchor member: direct reports of the manager. Recursive member: employees whose manager is already in the result. Each recursion adds one level.

## Example

For manager 2 (Ben Ortiz):

| EmployeeId | FullName   | Level |
|-----------:|------------|------:|
| 4          | Dev Patel  | 1     |
| 5          | Ella Kim   | 2     |
| 6          | Finn Walsh | 2     |
| 8          | Hugo Lee   | 3     |

## Reference solution

```sql
USE Practice;
DECLARE @ManagerId int = 2;

WITH Hierarchy AS (
    SELECT EmployeeId, FullName, 1 AS Level
        FROM dbo.Employees    WHERE ManagerId = @ManagerId
    UNION ALL
    SELECT e.EmployeeId, e.FullName, h.Level + 1
    FROM dbo.Employees e
    JOIN Hierarchy h ON e.ManagerId = h.EmployeeId
)
SELECT EmployeeId, FullName, Level
FROM Hierarchy
ORDER BY Level, EmployeeId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Employees`, then compare with the example above.
