# Q13 - Total subordinates per manager

**Section:** Recursive CTE · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For every employee, return the total number of subordinates at all levels below them. Employees with no reports show 0.

## Rules and assumptions

- Count every descendant, not only direct reports.
- The data is a tree with no cycles.

## Concept

Make every employee a root of its own subtree. Recurse down from each root, collect all nodes, and subtract 1 for the root itself. A `LEFT JOIN` keeps employees with no reports.

## Example

| EmployeeId | TotalSubordinates |
|-----------:|------------------:|
| 1          | 9                 |
| 2          | 4                 |
| 3          | 3                 |
| 4          | 2                 |
| 5          | 0                 |
| 6          | 0                 |
| 7          | 0                 |
| 8          | 2                 |
| 9          | 1                 |
| 10         | 0                 |

## Reference solution

```sql
USE Practice;
WITH Subtree AS (
    -- Each employee is the root of its own subtree (includes itself)
    SELECT EmployeeId AS RootId, EmployeeId AS NodeId
        FROM dbo.Employees    UNION ALL
    SELECT s.RootId, e.EmployeeId
    FROM Subtree s
    JOIN dbo.Employees e ON e.ManagerId = s.NodeId
)
SELECT e.EmployeeId,
       COUNT(s.NodeId) - 1 AS TotalSubordinates
FROM dbo.Employees e
LEFT JOIN Subtree s ON s.RootId = e.EmployeeId
GROUP BY e.EmployeeId
ORDER BY e.EmployeeId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Employees`, then compare with the example above.
