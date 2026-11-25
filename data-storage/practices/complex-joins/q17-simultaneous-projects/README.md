# Q17 - Employees on multiple projects simultaneously

**Section:** Complex Joins · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Find employees who were on two or more different projects at the same time. Return the maximum number of projects active at once for each employee.

## Rules and assumptions

- Count **distinct projects**, not assignment rows. Two overlapping assignments to the same project do not count as "multiple projects" (employee 3).
- `EndDate IS NULL` means still assigned, treated as `9999-12-31`.

## Concept

The number of active assignments only rises on a start date, so the peak concurrency always occurs on some assignment's start date. For each start date, count the distinct projects active on that date, then take the maximum per employee.

## Example

| EmployeeId | MaxSimultaneousProjects |
|-----------:|------------------------:|
| 1          | 2                       |

Employee 1 has 2 active projects from 2024-01-15 to 2024-01-31 and again on 2024-02-10. Employee 2 never overlaps. Employee 3 has overlapping assignments but only one project.

## Reference solution

```sql
USE Practice;
WITH Normalized AS (
    SELECT AssignmentId, EmployeeId, ProjectId, StartDate,
           COALESCE(EndDate, '9999-12-31') AS EndDate
    FROM dbo.Assignments
),
ActiveAtStart AS (
    SELECT a.EmployeeId, a.StartDate AS AtDate,
           COUNT(DISTINCT b.ProjectId) AS ActiveProjects
    FROM Normalized a
    JOIN Normalized b
      ON b.EmployeeId = a.EmployeeId
     AND b.StartDate <= a.StartDate
     AND b.EndDate   >= a.StartDate
    GROUP BY a.EmployeeId, a.StartDate
)
SELECT EmployeeId, MAX(ActiveProjects) AS MaxSimultaneousProjects
FROM ActiveAtStart
GROUP BY EmployeeId
HAVING MAX(ActiveProjects) >= 2;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Assignments`, then compare with the example above.
